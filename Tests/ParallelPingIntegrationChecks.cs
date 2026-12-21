using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Network;

internal static class ParallelPingIntegrationChecks
{
    internal static async Task Run(Action<bool, string> check)
    {
        // Exercise the production checker and real isolated VPN cores through a
        // local SOCKS peer and HTTP 204 origin. No external accounts or OS routing.
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        var origin = new TcpListener(IPAddress.Loopback, 0);
        origin.Start();
        int port = ((IPEndPoint)origin.LocalEndpoint).Port;
        int replies = 0;
        var responses = new List<Task>();
        var accept = Task.Run(async () => {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    TcpClient connection;
                    try { connection = await origin.AcceptTcpClientAsync(stop.Token); }
                    catch (SocketException error) when (!stop.IsCancellationRequested &&
                        error.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionAborted)
                    { continue; }
                    responses.Add(Task.Run(async () => {
                        try
                        {
                        using (connection)
                        {
                            var stream = connection.GetStream();
                            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                            string? request = await reader.ReadLineAsync(stop.Token);
                            if (string.IsNullOrEmpty(request)) return;
                            string? header;
                            do { header = await reader.ReadLineAsync(stop.Token); } while (!string.IsNullOrEmpty(header));
                            if (header is null) return;
                            await Task.Delay(request.StartsWith("GET /slow ", StringComparison.Ordinal) ? 4500 : 100, stop.Token);
                            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 204 No Content\r\nConnection: close\r\n\r\n"), stop.Token);
                            Interlocked.Increment(ref replies);
                        }
                        }
                        // Losing endpoint requests are canceled as soon as their
                        // parallel peer wins; the local responder can see a reset.
                        catch (IOException) { }
                        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
                    }));
                }
            }
            catch (OperationCanceledException) { }
            catch (SocketException) when (stop.IsCancellationRequested) { }
        });
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int socks = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        string file = Path.Combine(AppPaths.DataDirectory, "ping-peer.json");
        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(new {
            log = new { level = "error" },
            inbounds = new[] { new { type = "socks", listen = "127.0.0.1", listen_port = socks } },
            outbounds = new[] { new { type = "direct" } }
        }));
        var start = new ProcessStartInfo(AppPaths.CoreExecutable) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardError = true, RedirectStandardOutput = true };
        start.ArgumentList.Add("run"); start.ArgumentList.Add("-c"); start.ArgumentList.Add(file);
        using var peer = Process.Start(start)!;
        var stdout = peer.StandardOutput.ReadToEndAsync();
        var stderr = peer.StandardError.ReadToEndAsync();
        var previous = HttpPingHealthChecker.ProbeEndpoints.ToArray();
        try
        {
            for (int attempt = 0; ; attempt++)
            {
                try { using var ready = new TcpClient(); await ready.ConnectAsync(IPAddress.Loopback, socks, stop.Token); break; }
                catch (SocketException) when (attempt < 100) { await Task.Delay(20, stop.Token); }
            }
            for (int i = 0; i < HttpPingHealthChecker.ProbeEndpoints.Length; i++)
                HttpPingHealthChecker.ProbeEndpoints[i] = new Uri($"http://127.0.0.1:{port}/generate_204");
            var checker = new HttpPingHealthChecker(new Logger(), () => AppSettings.Default.ToVpnOptions());
            var servers = Enumerable.Range(0, 20).Select(i => new VpnServer { Id = "parallel-" + i,
                Name = "Synthetic local SOCKS", Host = "127.0.0.1", Port = socks, Protocol = VpnProtocol.Socks5 }).ToArray();
            var progress = new Progress();
            var timer = Stopwatch.StartNew();
            check(HttpPingHealthChecker.MaxConcurrency is >= 2 and <= 16 &&
                (Environment.Is64BitProcess || HttpPingHealthChecker.MaxConcurrency <= 8),
                "Parallel ping caps concurrent core launches for each process architecture");
            var results = await checker.CheckManyAsync(servers, 16, stop.Token, progress);
            Console.WriteLine("Probe failures: " + string.Join(", ", results.Where(r => !r.TrafficVerified).Select(r => r.FailureReason)));
            Console.WriteLine($"Verified={results.Count(r => r.TrafficVerified)}, minimum latency={results.Min(r => r.Latency?.TotalMilliseconds)}, replies={replies}, progress={progress.Count}");
            check(results.Count == 20 && results.All(r => r.TrafficVerified && r.Latency >= TimeSpan.FromMilliseconds(80)) && replies >= 20 && progress.Count == 20,
                "Twenty production probes verify real 204 responses through isolated cores, preserving measured delay and streaming every result");
            for (int i = 0; i < HttpPingHealthChecker.ProbeEndpoints.Length; i++)
                HttpPingHealthChecker.ProbeEndpoints[i] = new Uri($"http://127.0.0.1:{port}/slow");
            var slow = await checker.CheckAsync(servers[0], stop.Token);
            check(slow.TrafficVerified && slow.Latency >= TimeSpan.FromSeconds(4),
                "A verified response after the old four-second limit still reports a ping");
            check(!Directory.EnumerateDirectories(Path.Combine(AppPaths.DataDirectory, "ping")).Any(),
                "Parallel production probes remove their private core configurations after completing");
            Console.WriteLine($"Production parallel ping: {results.Count} verified, {timer.Elapsed.TotalSeconds:F2} seconds");
        }
        finally
        {
            for (int i = 0; i < previous.Length; i++) HttpPingHealthChecker.ProbeEndpoints[i] = previous[i];
            await stop.CancelAsync();
            origin.Stop();
            try
            {
                await accept;
                try { await Task.WhenAll(responses); } catch (OperationCanceledException) { }
            }
            finally
            {
                if (!peer.HasExited) peer.Kill(true);
                await peer.WaitForExitAsync(); await stdout; await stderr;
            }
        }
    }
    private sealed class Progress : IProgress<ServerHealth>
    {
        public int Count;
        public void Report(ServerHealth value) => Interlocked.Increment(ref Count);
    }
    private sealed class Logger : IAppLogger { public void Log(LogLevel level, string message, Exception? exception = null) { } }
}
