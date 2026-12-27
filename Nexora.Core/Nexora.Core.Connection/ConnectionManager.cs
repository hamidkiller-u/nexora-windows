using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Errors;
using Nexora.Core.Models;
using Nexora.Core.Selection;
using Nexora.Core.Vpn;

namespace Nexora.Core.Connection;

public sealed class ConnectionManager : IAsyncDisposable
{
	private readonly IVpnEngine _engine;

	private readonly ISystemProxyManager _proxy;

	private readonly IConnectivityVerifier _verifier;

	private readonly IAppLogger _logger;

	private readonly ServerScorer _scorer;

	private readonly ITrafficMeter? _traffic;

	private readonly IAppTrafficMeter? _appTraffic;

	private readonly IDnsManager? _dns;

	private readonly IKillSwitch? _killSwitch;

	private IReadOnlyList<string> _tunnelPrograms = Array.Empty<string>();

	private readonly ConnectionStateMachine _machine = new ConnectionStateMachine();

	private readonly SemaphoreSlim _operationGate = new SemaphoreSlim(1, 1);

	private CancellationTokenSource? _operationCts;
    private CancellationTokenSource? _monitorCts;
    private Task? _monitorTask;

	private ConnectionSnapshot _snapshot = ConnectionSnapshot.Disconnected;

	private AppSettings _settings = AppSettings.Default;

	private int _reconnectAttempt;

	private bool _disposed;


	public ConnectionState State => _machine.State;

	public ConnectionSnapshot Snapshot => _snapshot;
    public bool HasRunningCore => _engine.IsRunning;
    public VpnOptions? ActiveOptions { get; private set; }
    public bool IsKillSwitchEngaged { get; private set; }

	public event EventHandler<IReadOnlyList<AppUsage>>? AppUsageIncreased;

	public event EventHandler<ConnectionSnapshot>? SnapshotChanged;

	public ConnectionManager(IVpnEngine engine, ISystemProxyManager proxy, IConnectivityVerifier verifier, IAppLogger logger, ServerScorer? scorer = null, ITrafficMeter? traffic = null, IDnsManager? dns = null, IKillSwitch? killSwitch = null, IAppTrafficMeter? appTraffic = null)
	{
		_engine = engine ?? throw new ArgumentNullException("engine");
		_proxy = proxy ?? throw new ArgumentNullException("proxy");
		_verifier = verifier ?? throw new ArgumentNullException("verifier");
		_logger = logger ?? throw new ArgumentNullException("logger");
		_scorer = scorer ?? new ServerScorer();
		_traffic = traffic;
		_dns = dns;
		_killSwitch = killSwitch;
		_appTraffic = appTraffic;
		if (_traffic != null)
		{
			_traffic.Updated += OnTrafficUpdated;
		}
		if (_appTraffic != null)
		{
			_appTraffic.Increased += OnAppTrafficIncreased;
		}
		_machine.StateChanged += OnStateChanged;
		_engine.Crashed += OnEngineCrashed;
	}

	private static int? AppUsagePort(VpnServer server, VpnOptions options)
	{
		if (CoreSelector.SelectFor(server, options) == VpnCoreKind.Xray)
		{
			if (options.Mode != TunnelMode.Tun)
			{
				return null;
			}
			return options.BridgeStatsPort;
		}
		return options.StatsPort;
	}

	private void OnAppTrafficIncreased(object? sender, IReadOnlyList<AppUsage> increases)
	{
		if (_snapshot.State == ConnectionState.Connected)
		{
			AppUsageIncreased?.Invoke(this, increases);
		}
	}

	private void OnTrafficUpdated(object? sender, TrafficTotals totals)
	{
		if (_machine.State == ConnectionState.Connected)
		{
			UpdateSnapshot(_snapshot with
			{
				BytesDownloaded = totals.Downloaded,
				BytesUploaded = totals.Uploaded
			});
		}
	}

    public async Task<bool> ReassertProxyAsync(CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var options = ActiveOptions;
            if (options?.Mode != TunnelMode.SystemProxy || State != ConnectionState.Connected) return true;
            await _proxy.ApplyAsync(options.HttpPort, options.ProxyBypass, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.Log(LogLevel.Warning, "The system proxy could not be taken back.", exception);
            return false;
        }
        finally { _operationGate.Release(); }
    }

    public async Task<ServerHealth?> CheckConnectedLatencyAsync(VpnServer server, CancellationToken token)
    {
        var session = _snapshot;
        var options = ActiveOptions;
        if (session.State != ConnectionState.Connected || session.Server?.Id != server.Id || options is null)
            return null;

        var latency = await _verifier.VerifyAsync(options.Mode == TunnelMode.Tun ? 0 : options.HttpPort, token)
            .ConfigureAwait(false);
        var current = _snapshot;
        if (current.State != ConnectionState.Connected || current.ConnectedAtUtc != session.ConnectedAtUtc ||
            !ReferenceEquals(options, ActiveOptions))
            return null;

        var checkedAt = DateTimeOffset.UtcNow;
        UpdateSnapshot(current with { Latency = latency, TrafficVerified = latency.HasValue,
            IsCheckingTraffic = false, TrafficCheckedAtUtc = checkedAt });
        return new ServerHealth { ServerId = server.Id, Latency = latency, TrafficVerified = latency.HasValue,
            LastCheckedUtc = checkedAt, LastSuccessUtc = latency.HasValue ? checkedAt : null,
            Status = latency is null ? ServerHealthStatus.Offline :
                latency.Value.TotalMilliseconds > 2500 ? ServerHealthStatus.Degraded :
                latency.Value.TotalMilliseconds > 800 ? ServerHealthStatus.Warning : ServerHealthStatus.Healthy };
    }

    public bool ConfirmInternetAccess(string serverId, TunnelMode mode)
    {
        var snapshot = _snapshot;
        if (snapshot.State != ConnectionState.Connected || snapshot.Server?.Id != serverId || snapshot.Mode != mode) return false;
        if (!snapshot.TrafficVerified)
            UpdateSnapshot(snapshot with { TrafficVerified = true, IsCheckingTraffic = false, TrafficCheckedAtUtc = DateTimeOffset.UtcNow });
        return true;
    }

	public void UpdateSettings(AppSettings settings)
	{
		_settings = settings ?? throw new ArgumentNullException("settings");
	}

	public void UseTunnelPrograms(IReadOnlyList<string> programs)
	{
		_tunnelPrograms = programs ?? Array.Empty<string>();
	}

	public async Task RecoverFromUncleanShutdownAsync(CancellationToken cancellationToken)
	{
		IKillSwitch killSwitch = _killSwitch;
		if (killSwitch != null && killSwitch.HasOrphanedBackup)
		{
			_logger.Log(LogLevel.Warning, "The firewall was left locked down by a previous run. Releasing it.");
			try
			{
				await _killSwitch.ReleaseAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (Exception exception)
			{
				_logger.Log(LogLevel.Error, "The kill switch could not be released.", exception);
			}
		}
		IDnsManager dns = _dns;
		if (dns != null && dns.HasOrphanedBackup)
		{
			_logger.Log(LogLevel.Warning, "Name resolution was left pointed at a tunnel from a previous run. Restoring it.");
			try
			{
				await _dns.RestoreAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (Exception exception2)
			{
				_logger.Log(LogLevel.Error, "Name resolution could not be restored.", exception2);
			}
		}
		if (!_proxy.HasOrphanedBackup)
		{
			return;
		}
		_logger.Log(LogLevel.Warning, "A proxy backup from a previous run was found, so that run did not exit cleanly. Restoring it.");
		try
		{
			await _proxy.RestoreAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			_logger.Log(LogLevel.Information, "Previous proxy settings restored.");
		}
		catch (Exception exception3)
		{
			_logger.Log(LogLevel.Error, "Could not restore the previous proxy settings.", exception3);
		}
	}

	public async Task<bool> ConnectAsync(VpnServer server, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		ObjectDisposedException.ThrowIf(_disposed, this);
		cancellationToken.ThrowIfCancellationRequested();
		if (!_machine.TryBeginConnect())
		{
			_logger.Log(LogLevel.Debug, $"Connect ignored: a connection operation is already in progress (state {_machine.State}).");
			return false;
		}
		await _operationGate.WaitAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			_reconnectAttempt = 0;
			await RunConnectAsync(server, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			return State == ConnectionState.Connected;
		}
		finally
		{
			_operationGate.Release();
		}
	}

    public bool IsChoosingBestServer { get; private set; }
    public async Task<bool> ConnectToBestAsync(IReadOnlyList<VpnServer> servers, Func<string, ServerHealth?> healthLookup, CancellationToken cancellationToken,
        Func<VpnServer, Task<bool>>? prepareConnection = null)
    {
        ArgumentNullException.ThrowIfNull(servers);
        ArgumentNullException.ThrowIfNull(healthLookup);
        if (IsChoosingBestServer || State is ConnectionState.Preparing or ConnectionState.Connecting or ConnectionState.Reconnecting) return false;
        IsChoosingBestServer = true;
        try
        {
            var remaining = servers.Where(server => healthLookup(server.Id) is { Latency: not null }).ToList();
            for (int attempt = 0; attempt < 3; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var chosen = FastestServer.Select(remaining, healthLookup, DateTimeOffset.UtcNow);
                if (chosen == null) return false;
                remaining.RemoveAll(s => s.Id == chosen.Id);
                if (prepareConnection != null && !await prepareConnection(chosen).ConfigureAwait(false)) return false;
                if (State == ConnectionState.Connected) await DisconnectAsync(cancellationToken).ConfigureAwait(false);
                _logger.Log(LogLevel.Information, $"Verifying ranked server candidate {attempt + 1} of at most 3.");
                if (await ConnectAsync(chosen, cancellationToken).ConfigureAwait(false))
                {
                    var latency = _snapshot.TrafficVerified ? _snapshot.Latency : await _verifier.VerifyAsync(
                        _settings.Mode == TunnelMode.SystemProxy ? _settings.HttpPort : 0, cancellationToken).ConfigureAwait(false);
                    if (State != ConnectionState.Connected || _snapshot.Server?.Id != chosen.Id) return false;
                    if (latency.HasValue)
                    {
                        UpdateSnapshot(_snapshot with { Latency = latency, TrafficVerified = true, IsCheckingTraffic = false, TrafficCheckedAtUtc = DateTimeOffset.UtcNow });
                        return true;
                    }
                    await DisconnectAsync(cancellationToken).ConfigureAwait(false);
                    continue;
                }
                // A user cancellation ends selection immediately; only a connection fault tries the next candidate.
                if (State != ConnectionState.Faulted) return false;
            }
            return false;
        }
        finally { IsChoosingBestServer = false; }
    }

    public Task<bool> DisconnectAsync(CancellationToken cancellationToken) =>
        DisconnectCurrentAsync(cancellationToken, keepKillSwitch: false);

    public async Task<bool> ReconnectAsync(VpnServer server)
    {
        if (!await DisconnectCurrentAsync(CancellationToken.None, keepKillSwitch: true).ConfigureAwait(false)) return false;
        return await ConnectAsync(server, CancellationToken.None).ConfigureAwait(false);
    }

	private async Task<bool> DisconnectCurrentAsync(CancellationToken cancellationToken, bool keepKillSwitch)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		cancellationToken.ThrowIfCancellationRequested();
		if (!_machine.TryBeginDisconnect())
		{
			return false;
		}
        UpdateSnapshot(_snapshot with { State = ConnectionState.Disconnecting, IsCheckingTraffic = false });
		await CancelCurrentOperationAsync().ConfigureAwait(continueOnCapturedContext: false);
		await _operationGate.WaitAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			await CleanUpAsync(CancellationToken.None, keepKillSwitch).ConfigureAwait(continueOnCapturedContext: false);
			_machine.TryTransition(ConnectionState.Disconnected);
			UpdateSnapshot(_snapshot with
			{
				State = ConnectionState.Disconnected,
				Server = null,
				ConnectedAtUtc = null,
				Latency = null, TrafficVerified = false, IsCheckingTraffic = false, TrafficCheckedAtUtc = null,
				Error = null,
				BytesDownloaded = 0L,
				BytesUploaded = 0L
			});
			return true;
		}
		finally
		{
			_operationGate.Release();
		}
	}

	private async Task RunConnectAsync(VpnServer server, CancellationToken cancellationToken)
	{
		CancellationTokenSource cts = (_operationCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken));
		CancellationToken token = cts.Token;
		VpnOptions options = _settings.ToVpnOptions();
        ActiveOptions = options;
		UpdateSnapshot(_snapshot with
		{
			State = ConnectionState.Preparing,
			Server = server,
			Mode = options.Mode,
			Error = null,
			ConnectedAtUtc = null,
			Latency = null,
            TrafficVerified = false, IsCheckingTraffic = false, TrafficCheckedAtUtc = null
		});
        bool guardAlreadyActive = IsKillSwitchEngaged;
		try
		{
			if (!_machine.TryTransition(ConnectionState.Connecting))
			{
				return;
			}
			UpdateSnapshot(_snapshot with
			{
				State = ConnectionState.Connecting
			});
			_logger.Log(LogLevel.Information, $"Starting tunnel to {server} in {options.Mode} mode.");
            using (var startup = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                startup.CancelAfter(TimeSpan.FromSeconds(60));
                try { await _engine.StartAsync(server, options, startup.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                { throw new VpnException(VpnErrorCode.ConnectionTimeout, "The connection core did not become ready within 60 seconds."); }
            }
            if (_killSwitch != null && options.KillSwitch && _tunnelPrograms.Count > 0)
            {
                try
                {
                    await _killSwitch.EngageAsync(_tunnelPrograms, options.Mode, token).ConfigureAwait(false);
                    IsKillSwitchEngaged = true;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    throw new VpnException(VpnErrorCode.KillSwitchFailed, "Windows could not enable Nexora's traffic guard.", exception);
                }
            }
            else if (_killSwitch != null && IsKillSwitchEngaged)
            {
                await _killSwitch.ReleaseAsync(token).ConfigureAwait(false);
                IsKillSwitchEngaged = false;
            }
            // sing-tun assigns the resolver to its own Windows adapter. Strict
            // routing blocks port 53 on other interfaces, so their DNS must stay intact.
            TimeSpan? latency = null;
			if (options.Mode == TunnelMode.SystemProxy)
				await _proxy.ApplyAsync(options.HttpPort, options.ProxyBypass, token).ConfigureAwait(false);
            if (options.Mode == TunnelMode.Tun)
            {
                // An adapter alone is not an internet connection. Verify after DNS
                // and routing have been applied, without using the system proxy.
                using var verification = CancellationTokenSource.CreateLinkedTokenSource(token);
                verification.CancelAfter(TimeSpan.FromSeconds(20));
                try
                {
                    for (int attempt = 0; attempt < 4 && !latency.HasValue; attempt++)
                    {
                        if (attempt != 0) await Task.Delay(TimeSpan.FromMilliseconds(500), verification.Token).ConfigureAwait(false);
                        latency = await _verifier.VerifyAsync(0, verification.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
                if (!latency.HasValue)
                    throw new VpnException(VpnErrorCode.NoInternet, "The whole-system adapter started, but internet traffic through the tunnel could not be verified.");
            }
            token.ThrowIfCancellationRequested();
			if (!_machine.TryTransition(ConnectionState.Connected))
				return;
			_reconnectAttempt = 0;
			UpdateSnapshot(_snapshot with
			{
				State = ConnectionState.Connected,
				Server = server,
				ConnectedAtUtc = DateTimeOffset.UtcNow,
				Latency = latency,
				TrafficVerified = latency.HasValue, IsCheckingTraffic = !latency.HasValue,
				TrafficCheckedAtUtc = latency.HasValue ? DateTimeOffset.UtcNow : null,
				Error = null
			});
			if (_traffic != null && server.Protocol != VpnProtocol.OpenVPN)
			{
				await _traffic.StartAsync(CoreSelector.SelectFor(server, options), options.StatsPort, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
			}
			if (_appTraffic != null && server.Protocol != VpnProtocol.OpenVPN)
			{
				int? num = AppUsagePort(server, options);
				if (num.HasValue)
				{
					int valueOrDefault = num.GetValueOrDefault();
					await _appTraffic.StartAsync(valueOrDefault, CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
				}
			}
            _logger.Log(LogLevel.Information, latency.HasValue ? $"Connected to {server}, verified round trip {latency.Value.TotalMilliseconds:F0} ms." : "Local proxy is ready; checking traffic in the background.");
            if (options.Mode == TunnelMode.SystemProxy)
                StartTrafficMonitor(server, options.HttpPort);
		}
		catch (OperationCanceledException)
		{
			_logger.Log(LogLevel.Information, "Connection attempt cancelled.");
            // DisconnectAsync owns cleanup while it is waiting for this operation.
            if (_machine.TryBeginDisconnect())
            {
                await CleanUpAsync(CancellationToken.None).ConfigureAwait(false);
                _machine.TryTransition(ConnectionState.Disconnected);
                UpdateSnapshot(ConnectionSnapshot.Disconnected);
            }
		}
		catch (VpnException ex2)
		{
			await FailAsync(ex2.Error, ex2, guardAlreadyActive).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (Exception ex3)
		{
			await FailAsync(VpnError.From(VpnErrorCode.Unexpected, ex3.Message), ex3, guardAlreadyActive).ConfigureAwait(continueOnCapturedContext: false);
		}
		finally
		{
			_operationCts = null;
			cts.Dispose();
		}
	}

	private async Task FailAsync(VpnError error, Exception exception, bool keepKillSwitch)
	{
		_logger.Log(LogLevel.Error, $"Connection failed: {error.Code}.", exception);
		await CleanUpAsync(CancellationToken.None, keepKillSwitch).ConfigureAwait(continueOnCapturedContext: false);
		Fault(error);
	}

	private void Fault(VpnError error)
	{
		if (!_machine.TryTransition(ConnectionState.Faulted, error))
            return;
		UpdateSnapshot(_snapshot with
		{
			State = ConnectionState.Faulted,
			ConnectedAtUtc = null,
			Latency = null,
			TrafficVerified = false, IsCheckingTraffic = false,
			Error = error,
			BytesDownloaded = 0L,
			BytesUploaded = 0L
		});
	}

	private async Task CleanUpAsync(CancellationToken cancellationToken, bool keepKillSwitch = false)
	{
        ActiveOptions = null;
        var monitor = Interlocked.Exchange(ref _monitorCts, null);
        if (monitor != null)
        {
            monitor.Cancel();
            if (_monitorTask != null) try { await _monitorTask.ConfigureAwait(false); } catch (OperationCanceledException) { }
            monitor.Dispose(); _monitorTask = null;
        }
		if (_dns != null)
		{
			try
			{
				await _dns.RestoreAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (Exception exception2)
			{
				_logger.Log(LogLevel.Error, "Name resolution could not be restored.", exception2);
			}
		}
		if (_traffic != null)
		{
			try
			{
				await _traffic.StopAsync().ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (Exception exception3)
			{
				_logger.Log(LogLevel.Warning, "Stopping the traffic meter raised an error.", exception3);
			}
		}
		if (_appTraffic != null)
		{
			try
			{
				await _appTraffic.StopAsync().ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (Exception exception4)
			{
				_logger.Log(LogLevel.Warning, "Stopping the per-program meter raised an error.", exception4);
			}
		}
		try
		{
			await _proxy.RestoreAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (Exception exception5)
		{
			_logger.Log(LogLevel.Error, "Failed to restore the system proxy during cleanup.", exception5);
		}
		try
		{
			await _engine.StopAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (Exception exception6)
		{
			_logger.Log(LogLevel.Error, "Failed to stop the tunnel core during cleanup.", exception6);
		}
		if (!keepKillSwitch && _killSwitch != null)
		{
			try
			{
				await _killSwitch.ReleaseAsync(cancellationToken).ConfigureAwait(false);
                IsKillSwitchEngaged = false;
			}
			catch (Exception exception)
			{
				_logger.Log(LogLevel.Error, "The kill switch could not be released.", exception);
			}
		}
	}

	private async Task CancelCurrentOperationAsync()
	{
		try { _reconnectCts?.Cancel(); } catch (ObjectDisposedException) { }
		CancellationTokenSource operationCts = _operationCts;
		if (operationCts == null)
		{
			return;
		}
		try
		{
			await operationCts.CancelAsync().ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (ObjectDisposedException)
		{
		}
	}

	private void OnEngineCrashed(object? sender, string reason)
	{
		if (_machine.State != ConnectionState.Connected)
		{
			return;
		}
		_logger.Log(LogLevel.Warning, "The tunnel core exited unexpectedly: " + reason);
		if (!_settings.AutoReconnect)
		{
            var failedSession = _snapshot;
            Task.Run(async () =>
            {
                if (_disposed) return;
                try { await _operationGate.WaitAsync().ConfigureAwait(false); }
                catch (ObjectDisposedException) { return; }
                try
                {
                    if (_disposed || State != ConnectionState.Connected ||
                        _snapshot.ConnectedAtUtc != failedSession.ConnectedAtUtc || _snapshot.Server?.Id != failedSession.Server?.Id) return;
                    await CleanUpAsync(CancellationToken.None, keepKillSwitch: true).ConfigureAwait(false);
                    Fault(VpnError.From(VpnErrorCode.ConnectionLost, reason));
                }
                finally { _operationGate.Release(); }
            });
		}
		else
		{
			Task.Run((Func<Task?>)ReconnectAsync);
		}
	}

    private CancellationTokenSource? _reconnectCts;
    private async Task ReconnectAsync()
    {
        var retry = new CancellationTokenSource();
        if (Interlocked.CompareExchange(ref _reconnectCts, retry, null) != null) { retry.Dispose(); return; }
        var token = retry.Token;
        try
        {
            var server = _snapshot.Server;
            if (_disposed || server == null || !_machine.TryTransition(ConnectionState.Reconnecting)) return;
            var policy = RetryPolicy.Default with { MaxAttempts = _settings.MaxReconnectAttempts };
            while (!token.IsCancellationRequested && policy.TryGetDelay(++_reconnectAttempt, out var delay))
            {
                UpdateSnapshot(_snapshot with { State = ConnectionState.Reconnecting, Latency = null,
                    TrafficVerified = false, IsCheckingTraffic = false });
                await Task.Delay(delay, token).ConfigureAwait(false);
                await _operationGate.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    token.ThrowIfCancellationRequested();
                    if (_disposed || State != ConnectionState.Reconnecting || _snapshot.Server?.Id != server.Id) return;
                    await CleanUpAsync(CancellationToken.None, keepKillSwitch: true).ConfigureAwait(false);
                    // Reuse normal startup: timeout, DNS, firewall, traffic meters and verification.
                    await RunConnectAsync(server, token).ConfigureAwait(false);
                    if (State == ConnectionState.Connected) { _reconnectAttempt = 0; return; }
                    token.ThrowIfCancellationRequested();
                    if (!_machine.TryTransition(ConnectionState.Reconnecting)) return;
                }
                finally { _operationGate.Release(); }
            }
            if (!token.IsCancellationRequested && State == ConnectionState.Reconnecting)
            {
                await _operationGate.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    token.ThrowIfCancellationRequested();
                    await CleanUpAsync(CancellationToken.None, keepKillSwitch: true).ConfigureAwait(false);
                    Fault(VpnError.From(VpnErrorCode.ConnectionLost, "Automatic reconnection was exhausted."));
                }
                finally { _operationGate.Release(); }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (_disposed) { }
        catch (Exception exception) { _logger.Log(LogLevel.Warning, "Automatic reconnection failed.", exception); }
        finally { Interlocked.CompareExchange(ref _reconnectCts, null, retry); retry.Dispose(); }
    }

	private void OnStateChanged(object? sender, ConnectionStateChangedEventArgs e)
	{
		_logger.Log(LogLevel.Debug, $"Connection state {e.Previous} -> {e.Current}.");
	}

    private void StartTrafficMonitor(VpnServer server, int httpPort)
    {
        var stop = new CancellationTokenSource();
        _monitorCts = stop;
        _monitorTask = Task.Run(async () => {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    TimeSpan? latency = await _verifier.VerifyAsync(httpPort, stop.Token).ConfigureAwait(false);
                    if (stop.IsCancellationRequested || !ReferenceEquals(_monitorCts, stop) || _snapshot.Server?.Id != server.Id || State != ConnectionState.Connected) return;
                    UpdateSnapshot(_snapshot with { Latency = latency ?? _snapshot.Latency, TrafficVerified = _snapshot.TrafficVerified || latency.HasValue,
                        TrafficCheckedAtUtc = DateTimeOffset.UtcNow, IsCheckingTraffic = false });
                    if (latency.HasValue) return;
                    // A weak or offline network is not a reason to tear down a ready local proxy.
                    await Task.Delay(TimeSpan.FromSeconds(15), stop.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            catch (Exception ex) { _logger.Log(LogLevel.Debug, "Background traffic check failed: " + ex.GetType().Name); }
        });
    }

	private void UpdateSnapshot(ConnectionSnapshot snapshot)
	{
		_snapshot = snapshot;
		SnapshotChanged?.Invoke(this, snapshot);
	}

	public async ValueTask DisposeAsync()
	{
		if (!_disposed)
		{
			_disposed = true;
			_engine.Crashed -= OnEngineCrashed;
			_machine.StateChanged -= OnStateChanged;
			await CancelCurrentOperationAsync().ConfigureAwait(continueOnCapturedContext: false);
			await CleanUpAsync(CancellationToken.None).ConfigureAwait(continueOnCapturedContext: false);
			await _engine.DisposeAsync().ConfigureAwait(continueOnCapturedContext: false);
			_operationGate.Dispose();
		}
	}
}
