using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Core.Vpn;
using Nexora.Infrastructure.Vpn;

namespace Nexora.Infrastructure.Network;

// Each probe owns a separate core and loopback ports. It never applies system proxy,
// DNS, firewall or TUN changes, and cannot replace the user's active connection.
public sealed class QualityHealthChecker(IAppLogger logger, Func<VpnOptions> settings) : IHealthChecker
{
    private readonly SemaphoreSlim _workers = new(3, 3);
    public async Task<ServerHealth> CheckAsync(VpnServer server, CancellationToken cancellationToken)
    {
        await _workers.WaitAsync(cancellationToken).ConfigureAwait(false);
        string directory = Path.Combine(AppPaths.DataDirectory, "quality", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            var ports = new HashSet<int>();
            int Port()
            {
                while (true)
                {
                    var listener = new TcpListener(IPAddress.Loopback, 0);
                    listener.Start();
                    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    listener.Stop();
                    if (ports.Add(port)) return port;
                }
            }
            var options = settings() with {
                Mode = TunnelMode.SystemProxy, SocksPort = Port(), HttpPort = Port(), StatsPort = Port(), BridgeStatsPort = Port(),
                ContentFilter = ContentFilterCategories.None, ShareOnLocalNetwork = false,
                RouteIranDirect = false, KillSwitch = false, ExclusiveConnection = false,
                SplitTunnelBypassApps = Array.Empty<string>(), SplitTunnelBypassSites = Array.Empty<string>(),
                StartupTimeout = TimeSpan.FromSeconds(8)
            };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(35));
            await using var engine = new SingBoxEngine(logger, Path.Combine(directory, "core.json"));
            await engine.StartAsync(server, options, timeout.Token).ConfigureAwait(false);
            using var handler = new HttpClientHandler {
                UseProxy = true, Proxy = new WebProxy($"http://127.0.0.1:{options.HttpPort}"),
                AllowAutoRedirect = false, UseCookies = false
            };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(6) };
            return await MeasureAsync(server.Id, client, new[] {
                new Uri("https://www.gstatic.com/generate_204"), new Uri("https://cp.cloudflare.com/generate_204")
            }, new Uri("https://speed.cloudflare.com/__down?bytes=262144"), timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            logger.Log(LogLevel.Debug, "Configuration quality check failed: " + exception.GetType().Name);
            return new ServerHealth { ServerId = server.Id, Status = ServerHealthStatus.Offline,
                PacketLoss = 1, LastCheckedUtc = DateTimeOffset.UtcNow, FailureReason = exception.GetType().Name };
        }
        finally
        {
            try { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            _workers.Release();
        }
    }

    public static async Task<ServerHealth> MeasureAsync(string id, HttpClient client, IReadOnlyList<Uri> endpoints, Uri download, CancellationToken token)
    {
        var latencies = new List<double>();
        for (int i = 0; i < 3; i++)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoints[i % endpoints.Count]);
                request.Headers.CacheControl = new() { NoCache = true };
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NoContent) latencies.Add(watch.Elapsed.TotalMilliseconds);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (HttpRequestException) { }
            catch (OperationCanceledException) { }
        }
        double? speed = null;
        if (latencies.Count > 0)
        {
            try
            {
                var watch = Stopwatch.StartNew();
                using var response = await client.GetAsync(download, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
                if (response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "application/octet-stream")
                {
                    using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                    byte[] buffer = new byte[16384];
                    int bytes = 0, read;
                    while (bytes < 262144 && (read = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, 262144 - bytes)), token).ConfigureAwait(false)) > 0) bytes += read;
                    // A truncated download must not be presented as successful throughput.
                    if (bytes == 262144) speed = bytes / Math.Max(0.001, watch.Elapsed.TotalSeconds);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (HttpRequestException) { }
            catch (IOException) { }
            catch (OperationCanceledException) { }
        }
        var now = DateTimeOffset.UtcNow;
        double loss = (3 - latencies.Count) / 3d;
        latencies.Sort();
        double median = latencies.Count == 0 ? 0 : latencies[latencies.Count / 2];
        double jitter = latencies.Count < 2 ? 0 : latencies.Max() - latencies.Min();
        return new ServerHealth { ServerId = id, TrafficVerified = latencies.Count > 0,
            Latency = latencies.Count > 0 ? TimeSpan.FromMilliseconds(median) : null,
            DownloadBytesPerSecond = speed, PacketLoss = loss, JitterMilliseconds = jitter,
            Status = latencies.Count == 0 ? ServerHealthStatus.Offline : loss > 0 || speed is null or < 65536 ? ServerHealthStatus.Degraded
                : median > 800 || jitter > 300 ? ServerHealthStatus.Warning : ServerHealthStatus.Healthy,
            LastCheckedUtc = now, LastSuccessUtc = latencies.Count > 0 ? now : null };
    }

    public async Task<IReadOnlyList<ServerHealth>> CheckManyAsync(IEnumerable<VpnServer> servers, int maxConcurrency, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrency, 1);
        var items = servers.ToArray();
        var results = new ServerHealth[items.Length];
        await Parallel.ForEachAsync(Enumerable.Range(0, items.Length), new ParallelOptions {
            MaxDegreeOfParallelism = Math.Min(3, maxConcurrency), CancellationToken = cancellationToken
        }, async (i, token) => results[i] = await CheckAsync(items[i], token).ConfigureAwait(false)).ConfigureAwait(false);
        return results;
    }
}
