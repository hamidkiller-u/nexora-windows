using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Errors;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Core.Vpn;

namespace Nexora.Infrastructure.Vpn;

public sealed class SingBoxEngine(IAppLogger logger, string? isolatedConfigPath = null) : IVpnEngine, IVpnEngineDiagnostics, IAsyncDisposable
{
	private readonly string _configPath = isolatedConfigPath ?? AppPaths.CoreConfigFile;
	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	private readonly List<Process> _processes = new List<Process>();

	private Win32JobObject? _job;

	private volatile bool _stopping;

	private bool _disposed;
    private string? _activeTunAdapterId;
    private (string Host, IPAddress[] Addresses) _lastEndpoint;
    public string? ActiveTunAdapterId => Volatile.Read(ref _activeTunAdapterId);

    private static bool IsNexoraAdapter(NetworkInterface adapter) =>
        string.Equals(adapter.Name, SingBoxConfigBuilder.TunInterfaceName, StringComparison.OrdinalIgnoreCase);

	private string? _lastFatal;
	private VpnError? _lastFailure;
	private Process? _openVpnProcess;
	private int _openVpnManagementPort;
	private string? _openVpnConfigPath;
	private string? _openVpnAuthPath;
	private string? _openVpnManagementAuthPath;
	private string? _openVpnManagementPassword;
	public VpnError? LastFailure => Volatile.Read(ref _lastFailure);

	public bool IsRunning
	{
		get
		{
			lock (_processes)
			{
				foreach (Process process in _processes)
				{
					try
					{
						if (!process.HasExited)
						{
							return true;
						}
					}
					catch (InvalidOperationException)
					{
					}
				}
				return false;
			}
		}
	}

	public event EventHandler<string>? Crashed;

	public async Task StartAsync(VpnServer server, VpnOptions options, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		ArgumentNullException.ThrowIfNull(options, "options");
		ObjectDisposedException.ThrowIf(_disposed, this);
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			await StopCoreAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
			Volatile.Write(ref _lastFailure, null);
			options = options with
			{
				RuleSetPath = Path.Combine(AppPaths.DataDirectory, "blocklist.rules.json")
			};
			VpnCoreKind vpnCoreKind = CoreSelector.SelectFor(server, options);
			string executable = ((vpnCoreKind == VpnCoreKind.Xray) ? AppPaths.XrayExecutable : AppPaths.CoreExecutable);
			if (!File.Exists(executable))
			{
				throw new VpnException(VpnErrorCode.CoreBinaryMissing, $"The {vpnCoreKind} core was not found at {executable}.");
			}
			if (vpnCoreKind == VpnCoreKind.Xray && CoreSelector.RequiresXray(server, out string reason))
			{
				_logger.Log(LogLevel.Information, "Using the Xray core because " + reason + ".");
			}
			if (options.Mode == TunnelMode.Tun && !IsElevated())
			{
				throw new VpnException(VpnErrorCode.ElevationDenied, "TUN mode needs administrator rights, and this process is not elevated.");
			}
			if (options.ExclusiveConnection) await Nexora.Infrastructure.Network.ExclusiveVpnSession.DisconnectOthersAsync(_logger, cancellationToken).ConfigureAwait(false);
            if (options.Mode == TunnelMode.Tun || server.Protocol == VpnProtocol.WireGuard)
                options = options with { LoopbackInterface = NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(adapter => adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)?.Name ?? string.Empty };
            if ((options.Mode == TunnelMode.Tun || options.KillSwitch) &&
                server.Protocol != VpnProtocol.OpenVPN)
            {
                // Exclude the remote transport before installing TUN routes. Xray is
                // another process; relying only on process detection can loop its own
                // encrypted connection back into the SOCKS bridge.
                var addresses = await ResolveTransportAsync(server.Host.Trim('[', ']'), options.Mode == TunnelMode.Tun, cancellationToken).ConfigureAwait(false);
                if (addresses.Length > 0)
                {
                    var chosen = addresses.FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork) ?? addresses[0];
                    options = options with { ResolvedServerAddress = chosen.ToString() };
                    if (options.Mode == TunnelMode.Tun)
                    {
                        options = options with {
                            TunnelRouteExclusions = options.TunnelRouteExclusions.Concat(addresses.Select(ip => ip +
                                (ip.AddressFamily == AddressFamily.InterNetworkV6 ? "/128" : "/32"))).Distinct().ToArray(),
                            TransportInterface = InterfaceFor(chosen)
                        };
                    }
                }
            }
			if (server.Protocol == VpnProtocol.OpenVPN)
			{
				if (options.Mode != TunnelMode.Tun) throw new VpnException(VpnErrorCode.UnsupportedProtocol, "OpenVPN currently connects in whole-system TUN mode; select TUN before connecting.");
				_stopping = false;
				_job = new Win32JobObject();
				await StartOpenVpnAsync(server, options, cancellationToken).ConfigureAwait(false);
				return;
			}
            var requiredPorts = options.Mode == TunnelMode.Tun && vpnCoreKind != VpnCoreKind.Xray
                ? new[] { options.StatsPort }
                : options.Mode == TunnelMode.Tun
                    ? new[] { options.SocksPort, options.HttpPort, options.StatsPort, options.BridgeStatsPort }
                    : new[] { options.SocksPort, options.HttpPort, options.StatsPort };
            if (requiredPorts.Any(port => port is < 1 or > 65535) ||
                requiredPorts.Distinct().Count() != requiredPorts.Length)
                throw new VpnException(VpnErrorCode.LocalPortUnavailable, "The local listeners need distinct ports.");

            foreach (int port in requiredPorts)
            {
                var address = options.Mode == TunnelMode.SystemProxy && options.ShareOnLocalNetwork &&
                    (port == options.HttpPort || port == options.SocksPort)
                    ? System.Net.IPAddress.Any : System.Net.IPAddress.Loopback;
                await WaitForLocalPortAsync(address, port, cancellationToken).ConfigureAwait(false);
            }
			_stopping = false;
			_job = new Win32JobObject();
			VpnServer outboundServer = server;
			if (server.Protocol == VpnProtocol.Dnstt)
			{
				outboundServer = await StartDnsttAsync(server, options, cancellationToken).ConfigureAwait(false);
                // The outer DNSTT client now owns the remote transport; the inner
                // SSH/SOCKS outbound must still dial its local listener.
                options = options with { ResolvedServerAddress = string.Empty, TransportInterface = options.LoopbackInterface };
			}
			if (vpnCoreKind == VpnCoreKind.Xray && options.Mode == TunnelMode.Tun)
			{
				await StartBridgedAsync(outboundServer, options, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
				return;
			}
			string configJson = ((vpnCoreKind == VpnCoreKind.Xray) ? XrayConfigBuilder.Build(outboundServer, options) : SingBoxConfigBuilder.Build(outboundServer, options));
			if (vpnCoreKind == VpnCoreKind.SingBox && options.ContentFilter != ContentFilterCategories.None)
			{
				await WriteRuleSetIfChangedAsync(options, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
			await File.WriteAllTextAsync(_configPath, configJson, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			Process process;
			if (options.Mode == TunnelMode.Tun)
                process = await StartTunAdapterAsync(executable, options, cancellationToken).ConfigureAwait(false);
            else
            {
                process = StartCore(executable, _configPath);
                await WaitForListenerAsync(outboundServer, options, process, cancellationToken).ConfigureAwait(false);
            }
			_logger.Log(LogLevel.Information, $"Tunnel core running as PID {process.Id} for {server}.");
		}
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await StopCoreAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
		catch (VpnException)
		{
			await StopCoreAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
			throw;
		}
		catch (Exception ex2)
		{
			await StopCoreAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
			throw new VpnException(VpnErrorCode.CoreStartFailed, ex2.Message, ex2);
		}
		finally
		{
			_gate.Release();
		}
	}

    private static async Task WaitForLocalPortAsync(IPAddress address, int port, CancellationToken token)
    {
        for (int attempt = 0; ; attempt++)
        {
            var probe = new TcpListener(address, port);
            try
            {
                probe.Server.ExclusiveAddressUse = true;
                probe.Start();
                return;
            }
            catch (SocketException error) when (error.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied)
            {
                if (attempt >= 5)
                    throw new VpnException(VpnErrorCode.LocalPortUnavailable, $"Local port {port} is already in use or unavailable.", error);
            }
            finally { probe.Stop(); }

            // Immediately after closing another Nexora core, Windows can still
            // hold its listeners during the proxy-to-tunnel handoff.
            await Task.Delay(TimeSpan.FromMilliseconds(240), token).ConfigureAwait(false);
        }
    }

    private async Task<IPAddress[]> ResolveTransportAsync(string host, bool required, CancellationToken token)
    {
        if (IPAddress.TryParse(host, out var address)) return new[] { address };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(host, limit.Token).ConfigureAwait(false);
            if (addresses.Length == 0) throw new SocketException((int)SocketError.HostNotFound);
            _lastEndpoint = (host, addresses);
            return addresses;
        }
        catch (Exception exception) when ((exception is SocketException or OperationCanceledException) && !token.IsCancellationRequested)
        {
            if (_lastEndpoint.Host == host && _lastEndpoint.Addresses is { Length: > 0 } previous)
                return previous;
            if (!required) return Array.Empty<IPAddress>();
            throw new VpnException(VpnErrorCode.DnsResolutionFailed,
                "The VPN server address could not be resolved before creating the connection.", exception);
        }
    }

    private static string InterfaceFor(IPAddress remote)
    {
        // Query the route without opening a socket. An active kill switch can
        // reject socket-based route discovery by the UI process.
        var address = new IPEndPoint(remote, 0).Serialize();
        var bytes = new byte[address.Size];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = address[i];
        if (GetBestInterfaceEx(bytes, out uint index) != 0) return string.Empty;
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            var properties = adapter.GetIPProperties();
            int? candidate = remote.AddressFamily == AddressFamily.InterNetwork
                ? properties.GetIPv4Properties()?.Index : properties.GetIPv6Properties()?.Index;
            if (candidate == index) return adapter.Name;
        }
        return string.Empty;
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint GetBestInterfaceEx([In] byte[] destination, out uint index);

	private async Task StartBridgedAsync(VpnServer server, VpnOptions options, CancellationToken cancellationToken)
	{
		string singBox = AppPaths.CoreExecutable;
		if (!File.Exists(singBox))
		{
			throw new VpnException(VpnErrorCode.CoreBinaryMissing, "Whole-system mode needs the sing-box core, which was not found at " + singBox + ".");
		}
		VpnOptions transportOptions = options with
		{
			Mode = TunnelMode.SystemProxy,
			ShareOnLocalNetwork = false,
			ContentFilter = ContentFilterCategories.None,
			RouteIranDirect = false,
			SplitTunnelBypassApps = Array.Empty<string>()
		};
		await File.WriteAllTextAsync(AppPaths.TransportConfigFile, XrayConfigBuilder.Build(server, transportOptions), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		_logger.Log(LogLevel.Information, "Whole-system mode: starting Xray as the transport, with sing-box as the adapter.");
		Process transport = StartCore(AppPaths.XrayExecutable, AppPaths.TransportConfigFile);
		await WaitForListenerAsync(server, transportOptions, transport, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		if (options.ContentFilter != ContentFilterCategories.None)
		{
			await WriteRuleSetIfChangedAsync(options, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		}
		await File.WriteAllTextAsync(_configPath, SingBoxConfigBuilder.BuildTunBridge(server, options), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
        Process adapter = await StartTunAdapterAsync(singBox, options, cancellationToken).ConfigureAwait(false);
		_logger.Log(LogLevel.Information, $"Whole-system tunnel running: Xray PID {transport.Id}, sing-box PID {adapter.Id}.");
	}

    private async Task<Process> StartTunAdapterAsync(string executable, VpnOptions options, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.StartupTimeout + TimeSpan.FromSeconds(15));
        var before = TunAdapterIds(mustBeUp: true);
        Process adapter = StartCore(executable, _configPath);
        bool retried = false;
        try
        {
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();
                if (adapter.HasExited)
                {
                    if (retried || !(Volatile.Read(ref _lastFatal) ?? "").Contains("already exists", StringComparison.OrdinalIgnoreCase))
                        throw new VpnException(VpnErrorCode.CoreStartFailed, DescribeAdapterFailure());
                    retried = true;
                    _logger.Log(LogLevel.Warning, "Waiting for the previous Nexora adapter to release.");
                    while (NetworkInterface.GetAllNetworkInterfaces().Any(IsNexoraAdapter))
                        await Task.Delay(200, timeout.Token).ConfigureAwait(false);
                    before = TunAdapterIds(mustBeUp: true);
                    Interlocked.Exchange(ref _lastFatal, null);
                    adapter = StartCore(executable, _configPath);
                }
                else if (FindNewAdapter(before, IsNexoraAdapter) is { } tunnel)
                {
                    Volatile.Write(ref _activeTunAdapterId, tunnel.Id);
                    return adapter;
                }
                await Task.Delay(200, timeout.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new VpnException(VpnErrorCode.TunAdapterUnavailable, "The network adapter did not appear in time.");
        }
    }

	private string DescribeAdapterFailure()
	{
		string text = Volatile.Read(in _lastFatal) ?? string.Empty;
		if (text.Contains("already exists", StringComparison.OrdinalIgnoreCase))
		{
			return "The network adapter could not be created because one is still in use. This normally means a previous run did not shut down cleanly. Wait a few seconds and try again, or restart Windows if it keeps happening.";
		}
		if (text.Contains("Access is denied", StringComparison.OrdinalIgnoreCase) || text.Contains("permission", StringComparison.OrdinalIgnoreCase))
		{
			return "The network adapter could not be created because Windows refused permission. Whole-system mode has to be run as administrator.";
		}
		if (text.Contains("rule-set", StringComparison.OrdinalIgnoreCase) || text.Contains("parse", StringComparison.OrdinalIgnoreCase) || text.Contains("decode", StringComparison.OrdinalIgnoreCase))
		{
			return "The tunnel program rejected its own settings. Turning the content filter off and reconnecting will say whether the filter list is the cause.";
		}
		return "The network adapter could not be created, and the tunnel program stopped without saying why. Switching to proxy mode will connect without an adapter.";
	}

	private static HashSet<string> TunAdapterIds(bool mustBeUp)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		try
		{
			NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
			foreach (NetworkInterface networkInterface in allNetworkInterfaces)
			{
				if (IsTunAdapter(networkInterface) && (!mustBeUp || networkInterface.OperationalStatus == OperationalStatus.Up))
				{
					hashSet.Add(networkInterface.Id);
				}
			}
		}
		catch (Exception)
		{
		}
		return hashSet;
	}

    private static NetworkInterface? FindNewAdapter(HashSet<string> before, Func<NetworkInterface, bool> matches)
    {
        return NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(adapter =>
            adapter.OperationalStatus == OperationalStatus.Up && !before.Contains(adapter.Id) && matches(adapter));
    }

    private static bool IsAdapterUp(string adapterId) =>
        NetworkInterface.GetAllNetworkInterfaces().Any(adapter =>
            adapter.Id == adapterId && adapter.OperationalStatus == OperationalStatus.Up);

	private static bool IsTunAdapter(NetworkInterface adapter)
	{
		if (!adapter.Description.Contains("sing-tun", StringComparison.OrdinalIgnoreCase) && !adapter.Description.Contains("wintun", StringComparison.OrdinalIgnoreCase) && !adapter.Description.Contains("openvpn", StringComparison.OrdinalIgnoreCase) && !adapter.Description.Contains("ovpn-dco", StringComparison.OrdinalIgnoreCase) && !adapter.Description.Contains("tap-windows", StringComparison.OrdinalIgnoreCase) && !adapter.Name.Contains("sing-box", StringComparison.OrdinalIgnoreCase) && !adapter.Name.Contains("sing-tun", StringComparison.OrdinalIgnoreCase) && !adapter.Name.Contains("Nexora", StringComparison.OrdinalIgnoreCase) && !adapter.Name.Contains("openvpn", StringComparison.OrdinalIgnoreCase))
		{
			return adapter.Description.Contains("Nexora", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private Process StartCore(string executable, string configPath)
	{
		ProcessStartInfo processStartInfo = new ProcessStartInfo
		{
			FileName = executable,
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			WorkingDirectory = AppPaths.DataDirectory
		};
		processStartInfo.ArgumentList.Add("run");
		processStartInfo.ArgumentList.Add("-c");
		processStartInfo.ArgumentList.Add(configPath);
		Process process = new Process
		{
			StartInfo = processStartInfo,
			EnableRaisingEvents = true
		};
		process.OutputDataReceived += OnCoreOutput;
		process.ErrorDataReceived += OnCoreOutput;
		process.Exited += OnProcessExited;
		if (!process.Start())
		{
			throw new VpnException(VpnErrorCode.CoreStartFailed, "The core process refused to start.");
		}
		lock (_processes)
		{
			_processes.Add(process);
		}
		Win32JobObject? job = _job;
		if (job != null && !job.Assign(process.Handle))
		{
			_logger.Log(LogLevel.Warning, "A core could not be placed in a job object, so it may survive an abnormal exit.");
		}
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();
		return process;
	}

	private async Task StartOpenVpnAsync(VpnServer server, VpnOptions options, CancellationToken cancellationToken)
	{
		if (!Nexora.Dependencies.OpenVpnPrerequisite.IsReady)
		{
			bool restart = await Task.Run(() => Nexora.Dependencies.OpenVpnPrerequisite.EnsureInstalled(AppContext.BaseDirectory,
				message => _logger.Log(LogLevel.Information, message)), cancellationToken).ConfigureAwait(false);
			if (restart) throw new VpnException(VpnErrorCode.CoreStartFailed, "Windows needs a restart to finish preparing the OpenVPN driver.");
			cancellationToken.ThrowIfCancellationRequested();
		}
		string executable = AppPaths.OpenVpnExecutable;
		if (!File.Exists(executable)) throw new VpnException(VpnErrorCode.CoreBinaryMissing, "OpenVPN Community is not installed. Install the free OpenVPN Community client, then reconnect.");
		string profile = server.Transport.TryGetValue("profile", out string? savedProfile) && !string.IsNullOrWhiteSpace(savedProfile) ? savedProfile : Nexora.Core.Parsing.ClientConfigExporter.Build(server);
		if (string.IsNullOrWhiteSpace(profile)) throw new VpnException(VpnErrorCode.InvalidConfiguration, "This OpenVPN entry has no usable client profile.");
		int managementPort = FindFreeLocalPort(options);
		string sessionId = Guid.NewGuid().ToString("N");
		string authPath = Path.Combine(AppPaths.DataDirectory, $"openvpn-{sessionId}.auth");
		string managementAuthPath = Path.Combine(AppPaths.DataDirectory, $"openvpn-{sessionId}.management");
		string configPath = Path.Combine(AppPaths.DataDirectory, $"openvpn-{sessionId}.generated.ovpn");
		string managementPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
		if (!OpenVpnProfileParser.TryPrepareRuntimeProfile(profile, server.Credential, authPath, managementAuthPath, managementPassword, managementPort, out string runtimeProfile, out string authContents, out string error)) throw new VpnException(VpnErrorCode.InvalidConfiguration, error);
		// The prerequisite installs TAP explicitly; do not depend on optional DCO availability.
		runtimeProfile += Environment.NewLine + "windows-driver tap-windows6" + Environment.NewLine + "disable-dco" + Environment.NewLine;
		if (authContents.Length > 0)
		{
			_openVpnAuthPath = authPath;
			await File.WriteAllTextAsync(authPath, authContents, cancellationToken).ConfigureAwait(false);
		}
		_openVpnManagementAuthPath = managementAuthPath;
		await File.WriteAllTextAsync(managementAuthPath, managementPassword + Environment.NewLine, cancellationToken).ConfigureAwait(false);
		_openVpnManagementPassword = managementPassword;
		_openVpnConfigPath = configPath;
		await File.WriteAllTextAsync(configPath, runtimeProfile, cancellationToken).ConfigureAwait(false);
		_openVpnManagementPort = managementPort;
		HashSet<string> before = TunAdapterIds(mustBeUp: true);
		ProcessStartInfo startInfo = new ProcessStartInfo { FileName = executable, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = AppPaths.DataDirectory };
		startInfo.ArgumentList.Add("--config");
		startInfo.ArgumentList.Add(configPath);
		Process process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
		var initialized = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tapName = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
		DataReceivedEventHandler ready = (_, args) =>
		{
            if (args.Data is not { } line) return;
            const string currentOpening = "tap-windows6 device [";
            const string legacyOpening = "TAP-WIN32 device [";
            string opening = line.Contains(currentOpening, StringComparison.OrdinalIgnoreCase)
                ? currentOpening : legacyOpening;
            int start = line.IndexOf(opening, StringComparison.OrdinalIgnoreCase);
            if (start >= 0)
            {
                start += opening.Length;
                int end = line.IndexOf("] opened", start, StringComparison.Ordinal);
                if (end > start) tapName.TrySetResult(line[start..end]);
            }
			if (line.Contains("Initialization Sequence Completed", StringComparison.Ordinal)) initialized.TrySetResult(true);
		};
		process.OutputDataReceived += ready;
		process.ErrorDataReceived += ready;
		process.OutputDataReceived += OnCoreOutput;
		process.ErrorDataReceived += OnCoreOutput;
		process.Exited += OnProcessExited;
		if (!process.Start()) throw new VpnException(VpnErrorCode.CoreStartFailed, "The OpenVPN process refused to start.");
		_openVpnProcess = process;
		lock (_processes) _processes.Add(process);
		if (_job is not null && !_job.Assign(process.Handle)) _logger.Log(LogLevel.Warning, "The OpenVPN process could not be placed in the cleanup job.");
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();
		try
		{
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeout.CancelAfter(options.StartupTimeout + TimeSpan.FromSeconds(30));
			while (!initialized.Task.IsCompleted)
			{
				if (process.HasExited) throw new VpnException(VpnErrorCode.CoreStartFailed, DescribeAdapterFailure());
				await Task.Delay(100, timeout.Token).ConfigureAwait(false);
			}
            var taps = NetworkInterface.GetAllNetworkInterfaces().Where(adapter =>
                adapter.Description.Contains("tap-windows", StringComparison.OrdinalIgnoreCase)).ToArray();
            var tap = tapName.Task.IsCompletedSuccessfully
                ? taps.FirstOrDefault(adapter => adapter.Name.Equals(tapName.Task.Result, StringComparison.OrdinalIgnoreCase))
                : taps.Where(adapter => adapter.OperationalStatus == OperationalStatus.Up && !before.Contains(adapter.Id))
                    .Take(2).ToArray() is [var newTap] ? newTap : null;
            if (tap is null)
                throw new VpnException(VpnErrorCode.CoreStartFailed, "Could not identify the OpenVPN session adapter.");
            Volatile.Write(ref _activeTunAdapterId, tap.Id);
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{ throw new VpnException(VpnErrorCode.ConnectionTimeout, "OpenVPN did not complete authentication and tunnel initialization in time."); }
		finally { process.OutputDataReceived -= ready; process.ErrorDataReceived -= ready; }
		_logger.Log(LogLevel.Information, $"OpenVPN client is running as PID {process.Id} for {server}.");
	}

	private async Task<VpnServer> StartDnsttAsync(VpnServer server, VpnOptions options, CancellationToken cancellationToken)
	{
		if (!DnsttTunnelOptions.TryRead(server, out DnsttTunnelOptions? settings, out string error) || settings is null)
		{
			throw new VpnException(VpnErrorCode.InvalidConfiguration, error);
		}
		string executable = AppPaths.DnsttClientExecutable;
		if (!File.Exists(executable))
		{
			throw new VpnException(VpnErrorCode.CoreBinaryMissing, "The DNSTT client was not found. Rebuild the release after running eng/fetch-dnstt.ps1.");
		}

		string? privateKey = null;
		if (settings.Service == "ssh" && settings.KeyFilePath.Length > 0)
		{
			string keyPath = Path.GetFullPath(Environment.ExpandEnvironmentVariables(settings.KeyFilePath));
			if (!File.Exists(keyPath)) throw new VpnException(VpnErrorCode.InvalidConfiguration, "The selected SSH private-key file could not be found.");
			privateKey = await File.ReadAllTextAsync(keyPath, cancellationToken).ConfigureAwait(false);
			if (string.IsNullOrWhiteSpace(privateKey)) throw new VpnException(VpnErrorCode.InvalidConfiguration, "The selected SSH private-key file is empty.");
		}

		int localPort = FindFreeLocalPort(options);
		string publicKeyPath = Path.Combine(AppPaths.DataDirectory, "dnstt-server-public.key");
		await File.WriteAllTextAsync(publicKeyPath, settings.PublicKey + Environment.NewLine, cancellationToken).ConfigureAwait(false);
		ProcessStartInfo startInfo = new ProcessStartInfo
		{
			FileName = executable,
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			WorkingDirectory = AppPaths.DataDirectory
		};
		startInfo.ArgumentList.Add("-doh");
		startInfo.ArgumentList.Add(settings.ResolverUrl);
		startInfo.ArgumentList.Add("-pubkey-file");
		startInfo.ArgumentList.Add(publicKeyPath);
		startInfo.ArgumentList.Add(settings.Domain);
		startInfo.ArgumentList.Add($"127.0.0.1:{localPort}");
		Process process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
		process.OutputDataReceived += OnCoreOutput;
		process.ErrorDataReceived += OnCoreOutput;
		process.Exited += OnProcessExited;
		if (!process.Start()) throw new VpnException(VpnErrorCode.CoreStartFailed, "The DNSTT client refused to start.");
		lock (_processes) _processes.Add(process);
		if (_job is not null && !_job.Assign(process.Handle)) _logger.Log(LogLevel.Warning, "The DNSTT process could not be placed in the cleanup job.");
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();
		await WaitForDnsttListenerAsync(process, localPort, options.StartupTimeout, cancellationToken).ConfigureAwait(false);
		_logger.Log(LogLevel.Information, $"DNSTT client is listening locally on 127.0.0.1:{localPort} for {settings.Domain}.");
		return settings.CreateUpstreamServer(server, localPort, privateKey);
	}

	private static int FindFreeLocalPort(VpnOptions options)
	{
		for (int attempt = 0; attempt < 12; attempt++)
		{
			TcpListener listener = new TcpListener(System.Net.IPAddress.Loopback, 0);
			listener.Start();
			int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
			listener.Stop();
			if (port != options.SocksPort && port != options.HttpPort && port != options.StatsPort && port != options.BridgeStatsPort) return port;
		}
		throw new VpnException(VpnErrorCode.LocalPortUnavailable, "A free local port could not be reserved for the DNSTT stream.");
	}

	private static async Task WaitForDnsttListenerAsync(Process process, int port, TimeSpan timeout, CancellationToken cancellationToken)
	{
		using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeoutSource.CancelAfter(timeout);
		try
		{
			while (!timeoutSource.Token.IsCancellationRequested)
			{
				if (process.HasExited) throw new VpnException(VpnErrorCode.CoreStartFailed, $"The DNSTT client exited with code {process.ExitCode}.");
				if (await IsListeningAsync(port, timeoutSource.Token).ConfigureAwait(false)) return;
				await Task.Delay(150, timeoutSource.Token).ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (OperationCanceledException)
		{
			throw new VpnException(VpnErrorCode.ConnectionTimeout, "DNSTT did not open its local TCP stream before the startup timeout.");
		}
		throw new VpnException(VpnErrorCode.ConnectionTimeout, "DNSTT did not open its local TCP stream before the startup timeout.");
	}

	private async Task WaitForListenerAsync(VpnServer server, VpnOptions options, Process process, CancellationToken cancellationToken)
	{
		int probePort = ((options.Mode != TunnelMode.Tun) ? options.HttpPort : 0);
		using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeoutCts.CancelAfter(options.StartupTimeout);
		try
		{
			while (!timeoutCts.Token.IsCancellationRequested)
			{
				if (process.HasExited)
				{
					if (LastFailure is { } failure) throw new VpnException(failure);
					throw new VpnException(VpnErrorCode.CoreStartFailed, $"The core exited immediately with code {process.ExitCode}, which usually means the configuration for {server} was rejected.");
				}
				if (probePort == 0)
				{
					await Task.Delay(500, timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
					if (!process.HasExited)
					{
						return;
					}
				}
				else
				{
					if (await IsListeningAsync(probePort, timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false))
					{
						return;
					}
					await Task.Delay(150, timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
				}
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (OperationCanceledException)
		{
			throw new VpnException(VpnErrorCode.ConnectionTimeout, $"The core did not start listening on port {probePort} within {options.StartupTimeout.TotalSeconds:F0} seconds.");
		}
		throw new VpnException(VpnErrorCode.ConnectionTimeout, $"The core did not become ready within {options.StartupTimeout.TotalSeconds:F0} seconds.");
	}

	private static async Task<bool> IsListeningAsync(int port, CancellationToken cancellationToken)
	{
		try
		{
			using TcpClient client = new TcpClient();
			await client.ConnectAsync("127.0.0.1", port, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			return client.Connected;
		}
		catch (SocketException)
		{
			return false;
		}
		catch (OperationCanceledException)
		{
			return false;
		}
	}

	public async Task StopAsync(CancellationToken cancellationToken)
	{
		if (_disposed)
		{
			return;
		}
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			await StopCoreAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		}
		finally
		{
			_gate.Release();
		}
	}

	private async Task StopCoreAsync(CancellationToken cancellationToken)
	{
        string? activeAdapterId = Interlocked.Exchange(ref _activeTunAdapterId, null);
		List<Process> list;
		lock (_processes)
		{
			list = _processes.ToList();
			_processes.Clear();
		}
		_stopping = true;
		await RequestOpenVpnShutdownAsync(cancellationToken).ConfigureAwait(false);
		list.Reverse();
		foreach (Process process in list)
		{
			process.OutputDataReceived -= OnCoreOutput;
			process.ErrorDataReceived -= OnCoreOutput;
			process.Exited -= OnProcessExited;
			try
			{
				if (!process.HasExited)
				{
					process.Kill(entireProcessTree: true);
					using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
					timeout.CancelAfter(TimeSpan.FromSeconds(5L));
					await process.WaitForExitAsync(timeout.Token).ConfigureAwait(continueOnCapturedContext: false);
				}
			}
			catch (Exception ex) when ((ex is InvalidOperationException || ex is OperationCanceledException) ? true : false)
			{
			}
			catch (Exception exception)
			{
				_logger.Log(LogLevel.Warning, "Stopping a tunnel core raised an error.", exception);
			}
			finally
			{
				process.Dispose();
			}
		}
		_job?.Dispose();
		_job = null;
		DeleteSessionFile(ref _openVpnAuthPath);
		DeleteSessionFile(ref _openVpnManagementAuthPath);
		DeleteSessionFile(ref _openVpnConfigPath);
		_openVpnManagementPort = 0;
		_openVpnManagementPassword = null;
		_openVpnProcess = null;
        if (activeAdapterId != null)
            await WaitForTunAdapterGoneAsync(activeAdapterId, cancellationToken).ConfigureAwait(false);
	}

	private async Task RequestOpenVpnShutdownAsync(CancellationToken cancellationToken)
	{
		Process? process = _openVpnProcess;
		int port = _openVpnManagementPort;
		if (process is null || port <= 0) return;
		try
		{
			if (!process.HasExited)
			{
				using TcpClient client = new TcpClient();
				using CancellationTokenSource connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
				connectTimeout.CancelAfter(TimeSpan.FromSeconds(2));
				await client.ConnectAsync(System.Net.IPAddress.Loopback, port, connectTimeout.Token).ConfigureAwait(false);
				using NetworkStream stream = client.GetStream();
				using StreamReader reader = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
				using StreamWriter writer = new StreamWriter(stream, Encoding.ASCII, 1024, leaveOpen: true) { AutoFlush = true };
				using CancellationTokenSource protocolTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
				protocolTimeout.CancelAfter(TimeSpan.FromSeconds(3));
				// The management password prompt has no terminating newline. Its reply
				// is the password itself, before the command protocol is available.
				var prompt = new StringBuilder();
				char[] character = new char[1];
				while (prompt.Length < 1024 && !prompt.ToString().Contains("ENTER PASSWORD:", StringComparison.OrdinalIgnoreCase))
				{
					if (await reader.ReadAsync(character.AsMemory(), protocolTimeout.Token).ConfigureAwait(false) == 0) break;
					prompt.Append(character[0]);
				}
				if (!prompt.ToString().Contains("ENTER PASSWORD:", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(_openVpnManagementPassword)) throw new IOException("OpenVPN did not request the expected protected management password.");
				await writer.WriteLineAsync(_openVpnManagementPassword).ConfigureAwait(false);
				bool authenticated = false;
				while (!protocolTimeout.IsCancellationRequested)
				{
					string? line = await reader.ReadLineAsync(protocolTimeout.Token).ConfigureAwait(false);
					if (line is null) break;
					if (line.Contains("SUCCESS: password is correct", StringComparison.OrdinalIgnoreCase)) { authenticated = true; break; }
					if (line.Contains("ERROR", StringComparison.OrdinalIgnoreCase)) break;
				}
				if (!authenticated) throw new IOException("OpenVPN refused its per-session management password.");
				await writer.WriteLineAsync("signal SIGTERM").ConfigureAwait(false);
				using CancellationTokenSource exitTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
				exitTimeout.CancelAfter(TimeSpan.FromSeconds(4));
				await process.WaitForExitAsync(exitTimeout.Token).ConfigureAwait(false);
			}
		}
		catch (Exception exception) when (exception is SocketException or OperationCanceledException or InvalidOperationException or IOException)
		{
			_logger.Log(LogLevel.Debug, "OpenVPN management shutdown did not complete; process cleanup will continue.", exception);
		}
	}

	private void DeleteSessionFile(ref string? path)
	{
		string? current = path;
		path = null;
		if (string.IsNullOrWhiteSpace(current)) return;
		try
		{
			File.Delete(current);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Log(LogLevel.Debug, "A temporary OpenVPN session file could not be removed.", exception);
		}
	}

	private async Task WaitForTunAdapterGoneAsync(string adapterId, CancellationToken cancellationToken)
	{
		if (!IsAdapterUp(adapterId))
		{
			return;
		}
		DateTimeOffset deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(3L);
		while (DateTimeOffset.UtcNow < deadline)
		{
			try
			{
				await Task.Delay(250, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException)
			{
				return;
			}
			if (!IsAdapterUp(adapterId))
			{
				return;
			}
		}
		_logger.Log(LogLevel.Debug, "The virtual network adapter is still present after the core stopped; the next start will wait for it if it has to.");
	}

	private void OnProcessExited(object? sender, EventArgs e)
	{
		if (_stopping || _disposed)
		{
			return;
		}
		string e2 = "The tunnel core exited unexpectedly.";
		if (sender is Process process)
		{
			try
			{
				e2 = $"The tunnel core exited unexpectedly with code {process.ExitCode}.";
			}
			catch (InvalidOperationException)
			{
			}
		}
		Crashed?.Invoke(this, e2);
	}

	private void OnCoreOutput(object? sender, DataReceivedEventArgs e)
	{
		if (!string.IsNullOrWhiteSpace(e.Data))
		{
			if (CoreFailureClassifier.Classify(e.Data) is { } failure) Volatile.Write(ref _lastFailure, failure);
			_logger.Log(LogLevel.Debug, "[core] " + e.Data);
			if (e.Data.Contains("FATAL", StringComparison.Ordinal) || e.Data.Contains("failed", StringComparison.OrdinalIgnoreCase))
			{
				Interlocked.Exchange(ref _lastFatal, e.Data);
			}
		}
	}

	private static async Task WriteRuleSetIfChangedAsync(VpnOptions options, CancellationToken cancellationToken)
	{
		string text = Path.Combine(AppPaths.DataDirectory, "blocklist.rules.json");
		string text2 = SingBoxConfigBuilder.BuildBlockRuleSet(options.ContentFilter);
		FileInfo fileInfo = new FileInfo(text);
		if (!fileInfo.Exists || fileInfo.Length != Encoding.UTF8.GetByteCount(text2))
		{
			await File.WriteAllTextAsync(text, text2, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		}
	}

	private static bool IsElevated()
	{
		using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
		return new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
	}

	public async ValueTask DisposeAsync()
	{
		if (_disposed)
		{
			return;
		}
		_disposed = true;
		await _gate.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			await StopCoreAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
		}
		finally
		{
			_gate.Release();
			_gate.Dispose();
		}
	}
}
