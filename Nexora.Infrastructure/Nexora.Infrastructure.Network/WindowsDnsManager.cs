using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Nexora.Core.Abstractions;

namespace Nexora.Infrastructure.Network;

public sealed class WindowsDnsManager(IAppLogger logger) : IDnsManager, IDisposable
{
	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	private static readonly JsonSerializerOptions Format = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private bool _disposed;

    internal Func<string, bool, string>? ExecuteCommand { get; init; }
    internal Action FlushResolverCache { get; init; } = () => { if (!DnsFlushResolverCache()) throw new IOException("The Windows DNS cache could not be flushed."); };
    [DllImport("dnsapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DnsFlushResolverCache();

	public bool HasOrphanedBackup => File.Exists(AppPaths.DnsBackupFile);

	public async Task ApplyAsync(string tunnelDns, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(tunnelDns, "tunnelDns");
        if (!IPAddress.TryParse(tunnelDns, out var resolver) || resolver.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            throw new ArgumentException("The tunnel resolver must be an IPv4 address.", nameof(tunnelDns));
		ObjectDisposedException.ThrowIf(_disposed, this);
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (File.Exists(AppPaths.DnsBackupFile))
			{
				_logger.Log(LogLevel.Debug, "Name resolution is already pointed at the tunnel.");
				return;
			}
			List<DnsBackupEntry> entries = new List<DnsBackupEntry>();
			foreach (NetworkInterface item in Candidates())
			{
				entries.Add(new DnsBackupEntry(item.Name, ReadStaticServers(item)));
			}
			if (entries.Count == 0)
			{
				_logger.Log(LogLevel.Warning, "No adapter could be pointed at the tunnel, so name resolution was left alone.");
				return;
			}
			await File.WriteAllTextAsync(AppPaths.DnsBackupFile, JsonSerializer.Serialize(entries, Format), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			foreach (DnsBackupEntry item2 in entries)
			{
				await RunNetshAsync($"interface ipv4 set dnsservers name=\"{item2.Name}\" static {tunnelDns} primary no", cancellationToken).ConfigureAwait(false);
			}
			FlushCache();
			_logger.Log(LogLevel.Information, $"Name resolution pointed at the tunnel on {entries.Count} adapter(s).");
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task RestoreAsync(CancellationToken cancellationToken)
	{
		if (_disposed)
		{
			return;
		}
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			if (!File.Exists(AppPaths.DnsBackupFile))
			{
				return;
			}
			List<DnsBackupEntry> entries = null;
			try
			{
				entries = JsonSerializer.Deserialize<List<DnsBackupEntry>>(await File.ReadAllTextAsync(AppPaths.DnsBackupFile, cancellationToken).ConfigureAwait(continueOnCapturedContext: false));
			}
			catch (Exception exception)
			{
				throw new IOException("The saved name-server settings could not be read; its backup was retained.", exception);
			}
			if (entries == null || entries.Any(e => e == null || string.IsNullOrWhiteSpace(e.Name) || e.Name.IndexOfAny(new[] {'"', '\r', '\n'}) >= 0 || e.Servers == null || e.Servers.Any(ip => !IPAddress.TryParse(ip, out _))))
                throw new IOException("Invalid DNS backup; refusing to overwrite the original configuration.");
            foreach (DnsBackupEntry entry in entries) await RestoreAsync(entry, cancellationToken).ConfigureAwait(false);

			FlushCache();
			try
			{
				File.Delete(AppPaths.DnsBackupFile);
			}
			catch (IOException exception2)
			{
				_logger.Log(LogLevel.Warning, "The name-server backup could not be deleted.", exception2);
			}
			_logger.Log(LogLevel.Information, "Name resolution restored.");
		}
		finally
		{
			_gate.Release();
		}
	}

	private async Task RestoreAsync(DnsBackupEntry entry, CancellationToken cancellationToken)
	{
		if (entry.Servers.Count == 0)
		{
			await RunNetshAsync("interface ipv4 set dnsservers name=\"" + entry.Name + "\" dhcp", cancellationToken).ConfigureAwait(false);
			return;
		}
		await RunNetshAsync($"interface ipv4 set dnsservers name=\"{entry.Name}\" static {entry.Servers[0]} primary no", cancellationToken).ConfigureAwait(false);
		for (int i = 1; i < entry.Servers.Count; i++)
		{
			await RunNetshAsync($"interface ipv4 add dnsservers name=\"{entry.Name}\" address={entry.Servers[i]} index={i + 1} no", cancellationToken).ConfigureAwait(false);
		}
	}

	private static IEnumerable<NetworkInterface> Candidates()
	{
		return (from n in (from n in NetworkInterface.GetAllNetworkInterfaces()
				where n.OperationalStatus == OperationalStatus.Up
				select n).Where((NetworkInterface n) =>
			{
				NetworkInterfaceType networkInterfaceType = n.NetworkInterfaceType;
				return (networkInterfaceType == NetworkInterfaceType.Ethernet || networkInterfaceType == NetworkInterfaceType.Wireless80211 || networkInterfaceType == NetworkInterfaceType.GigabitEthernet) ? true : false;
			})
			where !n.Description.Contains("sing-tun", StringComparison.OrdinalIgnoreCase) && !n.Description.Contains("TAP-Windows", StringComparison.OrdinalIgnoreCase) && !n.Description.Contains("WireGuard", StringComparison.OrdinalIgnoreCase)
			select n).Where(HasRealConnectivity);
	}

	private static bool HasRealConnectivity(NetworkInterface adapter)
	{
		try
		{
			IPInterfaceProperties iPProperties = adapter.GetIPProperties();
			return iPProperties.GatewayAddresses.Any((GatewayIPAddressInformation g) =>
			{
				IPAddress address = g.Address;
				return address != null && !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any);
			}) && iPProperties.DnsAddresses.Count > 0;
		}
		catch (Exception)
		{
			return false;
		}
	}

	private IReadOnlyList<string> ReadStaticServers(NetworkInterface adapter)
	{
		try
		{
			using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces\\" + adapter.Id);
			if (registryKey?.GetValue("NameServer") is string text && text.Trim().Length > 0)
			{
				return new _003C_003Ez__ReadOnlyArray<string>(text.Split(new char[2] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToArray());
			}
		}
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "The name servers for \"" + adapter.Name + "\" could not be read.", exception);
		}
		return Array.Empty<string>();
	}

    private async Task RunNetshAsync(string arguments, CancellationToken cancellationToken)
    {
        try {
            cancellationToken.ThrowIfCancellationRequested();
            if (ExecuteCommand != null) ExecuteCommand(arguments, false);
            else await WindowsNetworkCommand.RunAsync(arguments, false, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) {
            _logger.Log(LogLevel.Warning, "Changing name servers failed.", exception);
            throw;
        }
    }

    private void FlushCache() => FlushResolverCache();

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			_gate.Dispose();
		}
	}
}
