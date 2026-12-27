using System.IO;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;

internal static class ConnectionRecoveryChecks
{
    internal static async Task Run(Action<bool,string> check)
    {
        await CancelPending(check);
        var engine = new Engine();
        var guard = new KillSwitch();
        await using var manager = new ConnectionManager(engine, new Proxy(), new Verifier(), new Logger(), killSwitch: guard);
        manager.UseTunnelPrograms(new[] { "nexora-test-core.exe" });
        manager.UpdateSettings(AppSettings.Default with { Mode=TunnelMode.SystemProxy, AutoReconnect=true, MaxReconnectAttempts=3 });
        var server = new VpnServer { Id="recovery", Host="example.invalid", Port=443, Name="Recovery", Protocol=VpnProtocol.Trojan, Credential="synthetic" };
        await manager.ConnectAsync(server, default);
        check(guard.Active && guard.Mode == TunnelMode.SystemProxy, "Proxy connection engages the default kill switch");
        engine.FailNext=1;
        engine.Crash();
        await Until(() => engine.Starts >= 3 && manager.State == ConnectionState.Connected, TimeSpan.FromSeconds(12));
        check(engine.Starts==3 && engine.IsRunning && manager.Snapshot.Server?.Id==server.Id,
            "Automatic reconnection retries after a failed attempt and uses normal startup");
        check(guard.Active && guard.ReleaseCount == 0, "A failed automatic retry keeps the kill switch engaged");
        engine.Crash();
        await Until(() => manager.State == ConnectionState.Reconnecting, TimeSpan.FromSeconds(2));
        await manager.DisconnectAsync(default);
        var other=server with {Id="new-user-choice",Name="New choice"};
        await manager.ConnectAsync(other, default);
        int starts=engine.Starts, stops=engine.Stops;
        await Task.Delay(2800);
        check(manager.State==ConnectionState.Connected && manager.Snapshot.Server?.Id==other.Id && engine.Starts==starts && engine.Stops==stops,
            "Canceling delayed reconnect never stops or replaces the next user connection");
        int releasesBeforeSwitch = guard.ReleaseCount;
        manager.UpdateSettings(AppSettings.Default with { Mode = TunnelMode.Tun, AutoReconnect = false });
        check(await manager.ReconnectAsync(other) && guard.Active && guard.Mode == TunnelMode.Tun &&
            guard.ReleaseCount == releasesBeforeSwitch,
            "Switching from the proxy to the whole-system route retains the kill switch until the new tunnel is ready");
        engine.Crash();
        await Until(() => manager.State == ConnectionState.Faulted, TimeSpan.FromSeconds(2));
        check(guard.Active && manager.IsKillSwitchEngaged, "An unexpected core exit stays blocked when automatic reconnect is disabled");
        await manager.DisconnectAsync(default);
        check(!guard.Active && !manager.IsKillSwitchEngaged, "An explicit disconnect restores internet after a failed connection");
    }
    internal static async Task CancelPending(Action<bool,string> check)
    {
        var engine=new PendingEngine();
        await using var manager=new ConnectionManager(engine,new Proxy(),new Verifier(),new Logger());
        manager.UpdateSettings(AppSettings.Default with {AutoReconnect=true});
        var connection=manager.ConnectAsync(new VpnServer {Id="cancel",Name="cancel",Host="example.invalid",Port=443,Protocol=VpnProtocol.Trojan},default);
        await engine.Started.Task;
        var clock=System.Diagnostics.Stopwatch.StartNew();
        await manager.DisconnectAsync(default).WaitAsync(TimeSpan.FromSeconds(2));
        await connection.WaitAsync(TimeSpan.FromSeconds(2));
        check(manager.State==ConnectionState.Disconnected && !engine.IsRunning && manager.Snapshot.Error==null && clock.Elapsed<TimeSpan.FromSeconds(2),
            "Cancel during pending core startup stops the core without a fault or automatic retry");
    }
    private sealed class PendingEngine:IVpnEngine
    {
        public TaskCompletionSource Started=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool IsRunning{get;private set;}
        public event EventHandler<string>? Crashed {add{} remove{}}
        public async Task StartAsync(VpnServer server,VpnOptions options,CancellationToken token) {IsRunning=true;Started.SetResult();await Task.Delay(Timeout.Infinite,token);}
        public Task StopAsync(CancellationToken token){IsRunning=false;return Task.CompletedTask;}
        public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
    }

    private static async Task Until(Func<bool> condition, TimeSpan timeout)
    {
        var end=DateTime.UtcNow+timeout;
        while (!condition() && DateTime.UtcNow<end) await Task.Delay(10);
        if (!condition()) throw new TimeoutException("Connection recovery did not reach the expected state.");
    }
    private sealed class Engine:IVpnEngine
    {
        public int Starts,Stops,FailNext;
        public bool IsRunning {get;private set;}
        public event EventHandler<string>? Crashed;
        public void Crash() { IsRunning=false; Crashed?.Invoke(this,"synthetic crash"); }
        public Task StartAsync(VpnServer s,VpnOptions o,CancellationToken token)
        {
            token.ThrowIfCancellationRequested(); Starts++;
            if(FailNext-- > 0) throw new IOException("synthetic failed reconnect");
            IsRunning=true; return Task.CompletedTask;
        }
        public Task StopAsync(CancellationToken token) { Stops++;IsRunning=false;return Task.CompletedTask; }
        public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
    }
    private sealed class KillSwitch : IKillSwitch
    {
        public TunnelMode Mode { get; private set; }
        public bool Active { get; private set; }
        public int ReleaseCount { get; private set; }
        public bool HasOrphanedBackup => false;
        public Task EngageAsync(IReadOnlyList<string> programs, TunnelMode mode, CancellationToken token)
        {
            Mode = mode;
            Active = true;
            return Task.CompletedTask;
        }
        public Task ReleaseAsync(CancellationToken token)
        {
            ReleaseCount++;
            Active = false;
            return Task.CompletedTask;
        }
    }
    private sealed class Logger:IAppLogger {public void Log(LogLevel level,string message,Exception? e=null){}}
    private sealed class Proxy:ISystemProxyManager {public bool HasOrphanedBackup=>false;public Task ApplyAsync(int p,IReadOnlyList<string>b,CancellationToken ct)=>Task.CompletedTask;public Task RestoreAsync(CancellationToken ct)=>Task.CompletedTask;}
    private sealed class Verifier:IConnectivityVerifier {public Task<TimeSpan?>VerifyAsync(int p,CancellationToken ct)=>Task.FromResult<TimeSpan?>(TimeSpan.FromMilliseconds(1));}
}
