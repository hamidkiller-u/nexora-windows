using System.Net;
using System.Net.Http;
using Nexora.Core.Models;
using Nexora.Core.Selection;
using Nexora.Infrastructure.Network;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.IO;
using Nexora.Core.Connection;

internal static class QualityChecks
{
    public static async Task Run(Action<bool, string> check)
    {
        await SubscriptionTransport(check);
        await RankedTrafficFallback(check);
        var handler = new Handler();
        using var client = new HttpClient(handler);
        var urls = new[] { new Uri("https://example.invalid/check") };
        var healthy = await HttpPingHealthChecker.MeasureAsync("healthy", client, urls, default);
        check(healthy.TrafficVerified && healthy.Latency.HasValue && handler.Calls == 1 && healthy.DownloadBytesPerSecond == null,
            "HTTP ping verifies an empty response without a speed download or repeated sampling");
        var transient = new Handler { FailFirst = true };
        using var transientClient = new HttpClient(transient);
        var recovered = await HttpPingHealthChecker.MeasureWithRetryAsync("retry", transientClient, urls, default);
        check(recovered.TrafficVerified && recovered.Latency.HasValue && transient.Calls == 2,
            "A transient response is retried once and only a valid second response produces a ping");
        handler.Portal = true;
        var portal = await HttpPingHealthChecker.MeasureAsync("portal", client, urls, default);
        check(!portal.TrafficVerified && portal.Status == ServerHealthStatus.Offline,
            "A reachable port serving a login page does not qualify as working internet");
        handler.Portal = false;
        var fast = await HttpPingHealthChecker.MeasureAsync("race", client,
            new[] { new Uri("https://example.invalid/slow"), urls[0] }, default);
        check(fast.TrafficVerified && handler.SlowCanceled,
            "A working endpoint completes the ping and cancels a blocked measurement host");
        using var canceled = new CancellationTokenSource(); canceled.Cancel();
        bool stopped = false;
        try { await HttpPingHealthChecker.MeasureAsync("cancel", client, urls, canceled.Token); }
        catch (OperationCanceledException) { stopped = true; }
        check(stopped, "Canceling a ping propagates cancellation");
        using var coldClient = new HttpClient(new ColdStartHandler());
        var steady = await HttpPingHealthChecker.MeasureSteadyAsync("steady", coldClient, urls, default);
        check(steady.TrafficVerified && steady.Latency!.Value.TotalMilliseconds < 150,
            "Displayed ping excludes the slow first connection setup");
        using var failedClient = new HttpClient(new ColdStartHandler { FailMeasured = true });
        var failedMeasured = await HttpPingHealthChecker.MeasureSteadyAsync("failed", failedClient, urls, default);
        check(!failedMeasured.TrafficVerified && failedMeasured.Latency == null,
            "A successful warmup cannot conceal a failed measured request");
        var now = DateTimeOffset.UtcNow;
        var a = new VpnServer { Id = "a", Name = "a", Host = "a.invalid", Port = 443, Protocol = VpnProtocol.VLess };
        var b = a with { Id = "b" };
        var measures = new Dictionary<string, ServerHealth> {
            [a.Id] = healthy with { Latency = TimeSpan.FromMilliseconds(10), DownloadBytesPerSecond = 1000, LastCheckedUtc = now },
            [b.Id] = healthy with { Latency = TimeSpan.FromMilliseconds(250), DownloadBytesPerSecond = 2000000, LastCheckedUtc = now }
        };
        check(FastestServer.Select(new[] { a, b }, id => measures[id], now)?.Id == a.Id,
            "Best chooses the lowest verified ping regardless of historic speed samples");
    }
    private sealed class ColdStartHandler : HttpMessageHandler
    {
        private int calls;
        public bool FailMeasured;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            int call = ++calls;
            await Task.Delay(call == 1 ? 250 : 10, token);
            return new HttpResponseMessage(FailMeasured && call > 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NoContent);
        }
    }
    private static async Task RankedTrafficFallback(Action<bool,string> check)
    {
        var engine = new CandidateEngine();
        await using var manager = new ConnectionManager(engine, new CandidateProxy(), new CandidateVerifier(engine), new QuietLogger());
        manager.UpdateSettings(AppSettings.Default with { Mode = TunnelMode.SystemProxy, AutoReconnect = false });
        var a = new VpnServer { Id="no-traffic", Name="a", Host="a.invalid", Port=443, Protocol=VpnProtocol.VLess };
        var b = a with { Id="working" };
        ServerHealth Health(string id) => new() { ServerId=id, Status=ServerHealthStatus.Healthy, TrafficVerified=true,
            Latency=TimeSpan.FromMilliseconds(id==a.Id?10:200), DownloadBytesPerSecond=1000000, LastCheckedUtc=DateTimeOffset.UtcNow };
        check(await manager.ConnectToBestAsync(new[]{a,b},Health,default) && manager.Snapshot.Server?.Id == b.Id && manager.Snapshot.TrafficVerified && engine.Starts == 2,
            "Best skips a ready local proxy with no internet and verifies the next candidate");
        await manager.DisconnectAsync(default);
    }
    private sealed class CandidateEngine : IVpnEngine
    {
        public string? Id; public int Starts;
        public bool IsRunning {get;private set;}
        public event EventHandler<string>? Crashed {add{} remove{}}
        public Task StartAsync(VpnServer server,VpnOptions options,CancellationToken token) {Id=server.Id;Starts++;IsRunning=true;return Task.CompletedTask;}
        public Task StopAsync(CancellationToken token) {IsRunning=false;return Task.CompletedTask;}
        public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
    }
    private sealed class CandidateVerifier(CandidateEngine engine) : IConnectivityVerifier
    {
        public Task<TimeSpan?> VerifyAsync(int port,CancellationToken token)=>Task.FromResult<TimeSpan?>(engine.Id=="working"?TimeSpan.FromMilliseconds(200):null);
    }
    private sealed class CandidateProxy : ISystemProxyManager
    {
        public bool HasOrphanedBackup=>false;
        public Task ApplyAsync(int port,IReadOnlyList<string> bypass,CancellationToken token)=>Task.CompletedTask;
        public Task RestoreAsync(CancellationToken token)=>Task.CompletedTask;
    }
    private static async Task SubscriptionTransport(Action<bool, string> check)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var response = Task.Run(async () => {
            using var accepted = await listener.AcceptTcpClientAsync(stop.Token);
            using var stream = accepted.GetStream();
            using var reader = new StreamReader(stream, leaveOpen: true);
            string? line; do { line = await reader.ReadLineAsync(stop.Token); } while (!string.IsNullOrEmpty(line));
            byte[] bytes = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 11\r\nConnection: close\r\n\r\nsaved-links");
            await stream.WriteAsync(bytes, stop.Token);
        });
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            using var handler = new SubscriptionHttpHandler(() => port);
            using var client = new HttpClient(handler);
            // A closed direct destination forces the alternate local proxy path.
            var closed = new TcpListener(IPAddress.Loopback, 0); closed.Start();
            int closedPort = ((IPEndPoint)closed.LocalEndpoint).Port; closed.Stop();
            string body = await client.GetStringAsync($"http://127.0.0.1:{closedPort}/sub", stop.Token);
            check(body == "saved-links", "Subscription refresh falls back to the configured proxy after direct transport failure");
            await response;
        }
        finally { listener.Stop(); stop.Cancel(); }
    }

    public static async Task ProbeSaved(string dataDirectory, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(outputDirectory));
        var settings = JsonSerializer.Deserialize<AppSettings>(await File.ReadAllTextAsync(Path.Combine(dataDirectory, "settings.json")))!;
        var saved = JsonSerializer.Deserialize<VpnServer[]>(await File.ReadAllTextAsync(Path.Combine(dataDirectory, "servers.cache.json")))!;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var servers = saved.Where(s => Nexora.App.Localization.ServerLabel.Classify(s.Name) == Nexora.App.Localization.ServerRowKind.Location)
            .OrderByDescending(s => s.Id == settings.LastServerId).Take(8).ToArray();
        var checker = new HttpPingHealthChecker(new QuietLogger(), () => settings.ToVpnOptions());
        var results = await checker.CheckManyAsync(servers, 8, default, new ProbeProgress(watch));
        // Only aggregate results leave the private configuration boundary.
        Console.WriteLine(JsonSerializer.Serialize(results.Select((h, i) => new { candidate = i + 1, h.TrafficVerified,
            latencyMs = h.Latency?.TotalMilliseconds, elapsedMs = watch.Elapsed.TotalMilliseconds, h.FailureReason })));
    }
    private sealed class QuietLogger : IAppLogger { public void Log(LogLevel level, string message, Exception? exception = null) { } }
    private sealed class ProbeProgress(System.Diagnostics.Stopwatch watch) : IProgress<ServerHealth>
    {
        public void Report(ServerHealth health) => Console.WriteLine(JsonSerializer.Serialize(new { completed=true, health.TrafficVerified, latencyMs=health.Latency?.TotalMilliseconds, elapsedMs=watch.Elapsed.TotalMilliseconds }));
    }
    private sealed class Handler : HttpMessageHandler
    {
        public bool Portal, SlowCanceled, FailFirst;
        public int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            token.ThrowIfCancellationRequested();
            if (request.RequestUri!.AbsolutePath == "/slow")
            {
                try { await Task.Delay(Timeout.Infinite, token); }
                catch (OperationCanceledException) { SlowCanceled = true; throw; }
            }
            if (FailFirst && Calls == 1) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            return new HttpResponseMessage(Portal ? HttpStatusCode.OK : HttpStatusCode.NoContent) { Content = new StringContent(Portal ? "Login required" : "") };
        }
    }
}
