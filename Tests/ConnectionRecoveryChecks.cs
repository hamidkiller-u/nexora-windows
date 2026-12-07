using System.IO;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;

internal static class ConnectionRecoveryChecks
{
    internal static async Task Run(Action<bool,string> check)
    {
        var engine = new Engine();
        await using var manager = new ConnectionManager(engine, new Proxy(), new Verifier(), new Logger());
        manager.UpdateSettings(AppSettings.Default with { Mode=TunnelMode.SystemProxy, AutoReconnect=true, MaxReconnectAttempts=3 });
        var server = new VpnServer { Id="recovery", Host="example.invalid", Port=443, Name="Recovery", Protocol=VpnProtocol.Trojan, Credential="synthetic" };
        await manager.ConnectAsync(server, default);
        engine.FailNext=1;
        engine.Crash();
        await Until(() => engine.Starts >= 3 && manager.State == ConnectionState.Connected, TimeSpan.FromSeconds(12));
        check(engine.Starts==3 && engine.IsRunning && manager.Snapshot.Server?.Id==server.Id,
            "Automatic reconnection retries after a failed attempt and uses normal startup");
        engine.Crash();
        await Until(() => manager.State == ConnectionState.Reconnecting, TimeSpan.FromSeconds(2));
        await manager.DisconnectAsync(default);
        var other=server with {Id="new-user-choice",Name="New choice"};
        await manager.ConnectAsync(other, default);
        int starts=engine.Starts, stops=engine.Stops;
        await Task.Delay(2800);
        check(manager.State==ConnectionState.Connected && manager.Snapshot.Server?.Id==other.Id && engine.Starts==starts && engine.Stops==stops,
            "Canceling delayed reconnect never stops or replaces the next user connection");
        await manager.DisconnectAsync(default);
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
    private sealed class Logger:IAppLogger {public void Log(LogLevel level,string message,Exception? e=null){}}
    private sealed class Proxy:ISystemProxyManager {public bool HasOrphanedBackup=>false;public Task ApplyAsync(int p,IReadOnlyList<string>b,CancellationToken ct)=>Task.CompletedTask;public Task RestoreAsync(CancellationToken ct)=>Task.CompletedTask;}
    private sealed class Verifier:IConnectivityVerifier {public Task<TimeSpan?>VerifyAsync(int p,CancellationToken ct)=>Task.FromResult<TimeSpan?>(TimeSpan.FromMilliseconds(1));}
}
