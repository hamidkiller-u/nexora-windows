using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Nexora.Core.Abstractions;
using Nexora.Core.Vpn;
using Nexora.Infrastructure.Network;

internal static class TrafficRecoveryChecks
{
    internal static async Task Run(Action<bool, string> check)
    {
        await using var coreServer = new StatsServer(false);
        await using var appServer = new StatsServer(true);
        await using var meter = new CoreTrafficMeter(new Logger());
        await using var apps = new ClashAppTrafficMeter(new Logger());
        var recovered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var appRecovered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        long down = 0, up = 0, appDown = 0;
        meter.Updated += (_, totals) => {
            down = totals.Downloaded; up = totals.Uploaded;
            if (down == 3000 && up == 600) recovered.TrySetResult();
        };
        apps.Increased += (_, usage) => {
            Interlocked.Add(ref appDown, usage.Sum(a => a.Downloaded));
            if (Interlocked.Read(ref appDown) == 3000) appRecovered.TrySetResult();
        };
        await meter.StartAsync(VpnCoreKind.SingBox, coreServer.Port, default);
        await apps.StartAsync(appServer.Port, default);
        await Task.WhenAll(recovered.Task, appRecovered.Task).WaitAsync(TimeSpan.FromSeconds(25));
        check(down == 3000 && up == 600 && coreServer.Requests >= 5,
            "Traffic counters resume after a real HTTP timeout, unavailable core and malformed response");
        check(appDown == 3000 && appServer.Requests >= 5,
            "Per-app traffic resumes after an outage without losing or duplicating the previous counters");
        await meter.StopAsync(); await apps.StopAsync();
        int stopped = coreServer.Requests, appsStopped = appServer.Requests;
        await Task.Delay(1200);
        check(down == 0 && up == 0 && coreServer.Requests == stopped && appServer.Requests == appsStopped,
            $"Explicit stop clears traffic counters and stops both polling sessions (down={down}, up={up}, core={stopped}->{coreServer.Requests}, apps={appsStopped}->{appServer.Requests})");
        var restarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        meter.Updated += (_, totals) => { if (totals.Downloaded == 3000) restarted.TrySetResult(); };
        await meter.StartAsync(VpnCoreKind.SingBox, coreServer.Port, default);
        await restarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        check(down == 3000, "Traffic polling can be started again after disconnect");
    }

    private sealed class Logger : IAppLogger { public void Log(LogLevel level, string message, Exception? exception = null) { } }

    private sealed class StatsServer : IAsyncDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource stop = new();
        private readonly List<Task> clients = new();
        private readonly Task loop;
        private readonly bool app;
        private int requests;
        public int Requests => Volatile.Read(ref requests);
        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
        public StatsServer(bool app) { this.app = app; listener.Start(); loop = Accept(); }
        private async Task Accept()
        {
            try {
                while (!stop.IsCancellationRequested) {
                    var client = await listener.AcceptTcpClientAsync(stop.Token);
                    clients.Add(Serve(client));
                }
            } catch (OperationCanceledException) { }
        }
        private async Task Serve(TcpClient client)
        {
            using (client)
            try {
                var stream = client.GetStream();
                using var reader = new StreamReader(stream, leaveOpen: true);
                while (await reader.ReadLineAsync(stop.Token) is { Length: > 0 }) { }
                int n = Interlocked.Increment(ref requests);
                // Deliberately exceed the real meters' three-second request timeout.
                if (n == 2) await Task.Delay(5000, stop.Token);
                string status = n == 3 ? "503 Service Unavailable" : "200 OK";
                int total = n == 1 ? 1000 : 3000;
                string body = n == 4 ? "invalid JSON" : app
                    ? System.Text.Json.JsonSerializer.Serialize(new { connections = new[] { new { id = "one", download = total, upload = 0, metadata = new { process = "synthetic.exe" } } } })
                    : System.Text.Json.JsonSerializer.Serialize(new { downloadTotal = total, uploadTotal = total / 5 });
                byte[] data = Encoding.UTF8.GetBytes(body);
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: {data.Length}\r\nConnection: close\r\n\r\n"), stop.Token);
                await stream.WriteAsync(data, stop.Token);
            } catch (Exception ex) when (ex is IOException or OperationCanceledException or SocketException) { }
        }
        public async ValueTask DisposeAsync()
        {
            await stop.CancelAsync();
            listener.Stop();
            await loop;
            await Task.WhenAll(clients);
            stop.Dispose();
        }
    }
}
