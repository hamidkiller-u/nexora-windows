using System.Net;
using System.Net.Sockets;
using System.Text;
using Nexora.App.Localization;
using Nexora.App.ViewModels;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Core.Selection;
using Nexora.Infrastructure.Network;

internal static class FastProxyChecks
{
    internal static async Task Run(Action<bool,string> check)
    {
        var server = new VpnServer { Id="weak-network", Name="test",Host="example.invalid",Port=443,Protocol=VpnProtocol.Trojan,Credential="synthetic" };
        var verifier = new PendingVerifier(); var engine = new Engine(); var proxy = new Proxy();
        await using var manager = new ConnectionManager(engine, proxy, verifier, new Logger());
        manager.UpdateSettings(AppSettings.Default with { Mode=TunnelMode.SystemProxy,AutoReconnect=false });
        var connection = manager.ConnectAsync(server, default);
        check(await connection.WaitAsync(TimeSpan.FromSeconds(2)), "Manual system proxy becomes ready without waiting for an internet response");
        await verifier.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        check(proxy.Applied == 1 && manager.State == ConnectionState.Connected && !manager.Snapshot.TrafficVerified,
            "Pending internet check does not prevent applying a ready local proxy");
        verifier.Result.TrySetResult(null);
        for (int i=0; i<50 && manager.Snapshot.TrafficCheckedAtUtc == null; i++) await Task.Delay(10);
        check(manager.State == ConnectionState.Connected && engine.IsRunning && manager.Snapshot.Error == null && !manager.Snapshot.TrafficVerified,
            "Weak or offline internet keeps the local proxy active without a false server failure");
        check(!manager.ConfirmInternetAccess("another-session",TunnelMode.SystemProxy) &&
            !manager.ConfirmInternetAccess(server.Id,TunnelMode.Tun) && !manager.Snapshot.TrafficVerified,
            "Internet evidence for a different server or route cannot verify the active connection");
        check(manager.ConfirmInternetAccess(server.Id,TunnelMode.SystemProxy) && manager.Snapshot.TrafficVerified,
            "A successful internet response through the active proxy verifies a working connection when probe sites are blocked");
        await manager.DisconnectAsync(default);
        check(!engine.IsRunning && proxy.Restored > 0, "Disconnect cancels background checking and restores proxy ownership");
        var delayed = new PendingVerifier();
        await using var second = new ConnectionManager(new Engine(),new Proxy(),delayed,new Logger());
        second.UpdateSettings(AppSettings.Default with {Mode=TunnelMode.SystemProxy});
        await second.ConnectAsync(server,default);
        await delayed.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await second.DisconnectAsync(default);
        delayed.Result.TrySetResult(TimeSpan.FromMilliseconds(1));
        check(second.State == ConnectionState.Disconnected && !second.Snapshot.TrafficVerified,
            "Late background results cannot revive a disconnected session");
        check(!second.ConfirmInternetAccess(server.Id,TunnelMode.SystemProxy), "Internet evidence cannot revive a disconnected session");
        var blocked = new PendingVerifier();
        await using var working = new ConnectionManager(new Engine(),new Proxy(),blocked,new Logger());
        working.UpdateSettings(AppSettings.Default with { Mode=TunnelMode.SystemProxy });
        await working.ConnectAsync(server,default);
        await blocked.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        working.ConfirmInternetAccess(server.Id,TunnelMode.SystemProxy);
        var verifiedAt = working.Snapshot.TrafficCheckedAtUtc;
        blocked.Result.TrySetResult(null);
        for(int i=0;i<100 && working.Snapshot.TrafficCheckedAtUtc==verifiedAt;i++) await Task.Delay(10);
        check(working.Snapshot.TrafficVerified && working.State==ConnectionState.Connected,
            "A late failed probe cannot overwrite successful internet evidence from the same connection");
        await working.DisconnectAsync(default);

        var tunEngine = new Engine(); var tunDns = new CountingDns(); var tunVerifier = new NullVerifier(); var tunFirewall = new CountingFirewall();
        await using var tunManager = new ConnectionManager(tunEngine, new Proxy(), tunVerifier, new Logger(), dns: tunDns, killSwitch: tunFirewall);
        tunManager.UseTunnelPrograms(new[] { Environment.ProcessPath ?? "nexora.exe" });
        tunManager.UpdateSettings(AppSettings.Default with { Mode = TunnelMode.Tun, TunnelDns = "9.9.9.9", KillSwitch = true,
            AutoReconnect = false });
        var tunConnect = tunManager.ConnectAsync(server, default);
        await tunVerifier.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        check(!tunConnect.IsCompleted && tunEngine.IsRunning && tunManager.State == ConnectionState.Connecting && tunDns.Applied == 0 && tunFirewall.Engaged == 1 &&
            !tunManager.Snapshot.TrafficVerified,
            "TUN waits for real internet verification and leaves DNS on physical interfaces intact");
        tunVerifier.Result.TrySetResult(null);
        check(!await tunConnect && tunManager.State == ConnectionState.Faulted && !tunEngine.IsRunning &&
            tunManager.Snapshot.Error?.Code == Nexora.Core.Errors.VpnErrorCode.NoInternet,
            "An adapter with no internet never appears connected");
        check(!tunEngine.IsRunning && tunDns.Restored == 1 && tunFirewall.Released == 1,
            "Failed TUN verification restores DNS, releases the kill switch and stops the core");
        var verified = new PendingVerifier();
        await using var workingTun = new ConnectionManager(new Engine(), new Proxy(), verified, new Logger());
        workingTun.UpdateSettings(AppSettings.Default with { Mode = TunnelMode.Tun, AutoReconnect = false });
        var verifiedConnect = workingTun.ConnectAsync(server, default);
        await verified.Started.Task;
        verified.Result.SetResult(TimeSpan.FromMilliseconds(25));
        check(await verifiedConnect && workingTun.State == ConnectionState.Connected && workingTun.Snapshot.TrafficVerified,
            "TUN reports connected only after internet traffic succeeds");
        var liveSample = await workingTun.CheckConnectedLatencyAsync(server, default);
        check(liveSample is { TrafficVerified: true } && liveSample.Latency == workingTun.Snapshot.Latency,
            "Manual latency for the active server comes from its live tunnel and matches the panel");
        await workingTun.DisconnectAsync(default);
        using var unbound = new HttpConnectivityVerifier(new Logger());
        check(await unbound.VerifyAsync(0, default) is null,
            "A whole-system probe cannot fall back to the physical connection without a session adapter");
        Strings.Use(AppLanguage.Persian);
        check(Strings.Get("Servers.Ping") == "تست پینگ" && Strings.Get("Servers.Unreachable") == "بدون پاسخ",
            "Persian ping controls stay concise and unverified results are named clearly");
        foreach (string label in new[] {"nim baha 1.2","NimBaha 1.2","nim-baha 1.2","nim_baha 1.2","نیم‌بها 1.2","نیمبها 1.2","نیم بها 1.2"})
            check(Countries.LocaliseQualifier(label) == "نیم بها 1.2", "Half-price label is normalised while preserving 1.2: " + label);
        Strings.Use(AppLanguage.English);
        check(Countries.LocaliseQualifier("نیم بها 1.2").Contains("1.2") && !Countries.LocaliseQualifier("نیم بها 1.2").Contains("نیم"), "English translation preserves provider version numbers");
        var row = new ServerRowViewModel(server);
        row.ApplyHealth(new ServerHealth {ServerId=server.Id,Status=ServerHealthStatus.Healthy,Latency=TimeSpan.FromMilliseconds(20)});
        check(row.LatencyText == "20 ms" && row.SignalBars == 4, "Successful latency appears without a download or traffic-verification flag");
        row.ApplyHealth(new ServerHealth {ServerId=server.Id,Status=ServerHealthStatus.Degraded,Latency=TimeSpan.FromMilliseconds(300),TrafficVerified=true,DownloadBytesPerSecond=1000});
        check(row.LatencyText == "300 ms" && row.SignalBars == 2 && row.Quality == "Fair", "Latency quality ignores historic throughput measurements");
        check(Strings.Get("Servers.Ping") == "Test ping" && !Strings.Get("Servers.Ping").Contains("TCP", StringComparison.OrdinalIgnoreCase),
            "Ping control uses a short label without technical implementation details");
        var fast = server with {Id="fast-throughput"};
        var now=DateTimeOffset.UtcNow;
        var health = new Dictionary<string,ServerHealth> {
            [server.Id]=new() {ServerId=server.Id,Status=ServerHealthStatus.Healthy,Latency=TimeSpan.FromMilliseconds(10),LastCheckedUtc=now,TrafficVerified=true,DownloadBytesPerSecond=1000},
            [fast.Id]=new() {ServerId=fast.Id,Status=ServerHealthStatus.Healthy,Latency=TimeSpan.FromMilliseconds(300),LastCheckedUtc=now,TrafficVerified=true,DownloadBytesPerSecond=1000000} };
        check(FastestServer.Select(new[]{server,fast},id=>health[id],now)?.Id == server.Id, "Best server selects verified ping without speed scores");
        check(FastestServer.Select(new[]{server,fast},id=>health[id] with {TrafficVerified=false,DownloadBytesPerSecond=null},now)?.Id == server.Id,
            "Best server works with latency alone");
        await LatencyOnly(check);
    }
    private static async Task LatencyOnly(Action<bool,string> check)
    {
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        try {
            int port=((IPEndPoint)listener.LocalEndpoint).Port;
            var probe=new TcpHealthChecker(new Logger());
            var result=await probe.CheckAsync(new VpnServer{Id="latency",Name="local",Host="127.0.0.1",Port=port,Protocol=VpnProtocol.Trojan},default);
            using var accepted=await listener.AcceptTcpClientAsync();
            using var stream=accepted.GetStream();
            check(result.Latency.HasValue && !result.TrafficVerified && result.DownloadBytesPerSecond==null,"Ping returns latency without starting a core or measuring download");
            check(await stream.ReadAsync(new byte[1])==0,"Ping sends no application bytes or speed-test payload");
            var row=new ServerRowViewModel(new VpnServer{Id="latency",Name="local",Host="127.0.0.1",Port=port,Protocol=VpnProtocol.Trojan});row.ApplyHealth(result);
            check(row.LatencyText.EndsWith(" ms") && row.LatencyMilliseconds.HasValue,"Real loopback ping result is visible in the row");
            listener.Stop();
            var failed=await probe.CheckAsync(row.Server,default);row.ApplyHealth(failed);
            check(!row.LatencyMilliseconds.HasValue && row.LatencyText=="No response","A failed ping clears the previous latency and reports no response");
        } finally {listener.Stop();}
    }
    private sealed class PendingVerifier : IConnectivityVerifier {
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<TimeSpan?> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<TimeSpan?> VerifyAsync(int port,CancellationToken ct){Started.TrySetResult();return Result.Task.WaitAsync(ct);}
    }
    private sealed class NullVerifier : IConnectivityVerifier {
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<TimeSpan?> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<TimeSpan?> VerifyAsync(int port, CancellationToken ct) { Started.TrySetResult(); return Result.Task.WaitAsync(ct); }
    }
    private sealed class CountingDns : IDnsManager {
        public int Applied, Restored; public bool HasOrphanedBackup => false;
        public Task ApplyAsync(string dns, CancellationToken ct) { Applied++; return Task.CompletedTask; }
        public Task RestoreAsync(CancellationToken ct) { Restored++; return Task.CompletedTask; }
    }
    private sealed class CountingFirewall : IKillSwitch {
        public int Engaged, Released; public bool HasOrphanedBackup => false;
        public Task EngageAsync(IReadOnlyList<string> programs, TunnelMode mode, CancellationToken ct) { Engaged++; return Task.CompletedTask; }
        public Task ReleaseAsync(CancellationToken ct) { Released++; return Task.CompletedTask; }
    }
    private sealed class Engine:IVpnEngine {public bool IsRunning{get;private set;} public event EventHandler<string>? Crashed{add{} remove{}} public Task StartAsync(VpnServer s,VpnOptions o,CancellationToken ct){IsRunning=true;return Task.CompletedTask;}public Task StopAsync(CancellationToken ct){IsRunning=false;return Task.CompletedTask;}public ValueTask DisposeAsync()=>ValueTask.CompletedTask;}
    private sealed class Proxy:ISystemProxyManager {public int Applied,Restored;public bool HasOrphanedBackup=>false;public Task ApplyAsync(int port,IReadOnlyList<string>bypass,CancellationToken ct){Applied++;return Task.CompletedTask;}public Task RestoreAsync(CancellationToken ct){Restored++;return Task.CompletedTask;}}
    private sealed class Logger:IAppLogger {public void Log(LogLevel l,string m,Exception?e=null){}}
}
