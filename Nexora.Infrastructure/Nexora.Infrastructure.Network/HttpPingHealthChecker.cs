using System;
using System.Collections.Concurrent;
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
using Nexora.Core.Errors;
using Nexora.Core.Models;
using Nexora.Core.Vpn;
using Nexora.Infrastructure.Vpn;

namespace Nexora.Infrastructure.Network;

// Each probe owns a separate core and loopback ports. It never applies system proxy,
// DNS, firewall or TUN changes, and cannot replace the user's active connection.
public sealed class HttpPingHealthChecker(IAppLogger logger, Func<VpnOptions> settings) : IHealthChecker
{
    // Each worker starts a native core. Limit simultaneous process startup on x86 and smaller machines.
    public static int MaxConcurrency { get; } = Math.Min(Environment.Is64BitProcess ? 16 : 8,
        Math.Max(2, Environment.ProcessorCount));
    public static TimeSpan ProbeTimeout { get; } = TimeSpan.FromSeconds(25);
    private static readonly ConcurrentDictionary<int, byte> ProbePorts = new();
    private readonly SemaphoreSlim _workers = new(MaxConcurrency, MaxConcurrency);
    public async Task<ServerHealth> CheckAsync(VpnServer server, CancellationToken cancellationToken)
    {
        try
        {
            if (server.Protocol == VpnProtocol.OpenVPN)
                return await OpenVpnEndpointProbe.CheckAsync(server, logger, cancellationToken).ConfigureAwait(false);

            return await WithIsolatedProxyAsync(server, (client, token) =>
                MeasureWithRetryAsync(server.Id, client, ProbeEndpoints, token, limitSlowRetry: true),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            string reason = exception switch
            {
                VpnException vpn => vpn.Error.Code.ToString(),
                OperationCanceledException => VpnErrorCode.ConnectionTimeout.ToString(),
                _ => exception.GetType().Name
            };
            logger.Log(LogLevel.Debug, "Configuration ping failed: " + reason);
            return new ServerHealth { ServerId = server.Id, Status = ServerHealthStatus.Offline,
                PacketLoss = 1, LastCheckedUtc = DateTimeOffset.UtcNow, FailureReason = reason };
        }
    }

    internal async Task<TResult> WithIsolatedProxyAsync<TResult>(VpnServer server,
        Func<HttpClient, CancellationToken, Task<TResult>> send, CancellationToken cancellationToken)
    {
        await _workers.WaitAsync(cancellationToken).ConfigureAwait(false);
        string directory = Path.Combine(AppPaths.DataDirectory, "ping", Guid.NewGuid().ToString("N"));
        var ports = new List<int>(4);
        try
        {
            Directory.CreateDirectory(directory);
            var configured = settings();
            var appPorts = new[] { configured.SocksPort, configured.HttpPort, configured.StatsPort, configured.BridgeStatsPort };
            int Port()
            {
                for (int attempt = 0; attempt < 32; attempt++)
                {
                    using var listener = new TcpListener(IPAddress.Loopback, 0) { ExclusiveAddressUse = true };
                    listener.Start();
                    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    if (appPorts.Contains(port) || !ProbePorts.TryAdd(port, 0)) continue;
                    ports.Add(port);
                    return port;
                }
                throw new IOException("Unable to allocate a unique local port for this probe.");
            }
            var options = configured with {
                Mode = TunnelMode.SystemProxy, SocksPort = Port(), HttpPort = Port(), StatsPort = Port(), BridgeStatsPort = Port(),
                ContentFilter = ContentFilterCategories.None, ShareOnLocalNetwork = false, TrackApplicationTraffic = false,
                RouteIranDirect = false, KillSwitch = false, ExclusiveConnection = false,
                SplitTunnelBypassApps = Array.Empty<string>(), SplitTunnelBypassSites = Array.Empty<string>(),
                StartupTimeout = TimeSpan.FromSeconds(12)
            };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ProbeTimeout);
            await using var engine = new SingBoxEngine(logger, Path.Combine(directory, "core.json"));
            await engine.StartAsync(server, options, timeout.Token).ConfigureAwait(false);
            using var handler = new HttpClientHandler {
                UseProxy = true, Proxy = new WebProxy($"http://127.0.0.1:{options.HttpPort}"),
                AllowAutoRedirect = false, UseCookies = false
            };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
            return await send(client, timeout.Token).ConfigureAwait(false);
        }
        finally
        {
            try { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            foreach (int port in ports) ProbePorts.TryRemove(port, out _);
            _workers.Release();
        }
    }

    internal static readonly Uri[] ProbeEndpoints = { new("https://www.gstatic.com/generate_204"),
        new("https://cp.cloudflare.com/generate_204") };

    internal static async Task<ServerHealth> MeasureWithRetryAsync(string id, HttpClient client,
        IReadOnlyList<Uri> endpoints, CancellationToken token, bool limitSlowRetry = false)
    {
        var started = Stopwatch.StartNew();
        var result = await MeasureAsync(id, client, endpoints, token).ConfigureAwait(false);
        if (result.TrafficVerified) return result;
        await Task.Delay(TimeSpan.FromMilliseconds(250), token).ConfigureAwait(false);
        using var retry = CancellationTokenSource.CreateLinkedTokenSource(token);
        if (limitSlowRetry && started.Elapsed >= TimeSpan.FromSeconds(2))
            retry.CancelAfter(TimeSpan.FromSeconds(3));
        try { return await MeasureAsync(id, client, endpoints, retry.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return result; }
    }

    // Exclude cold DNS/TCP/TLS setup from the displayed latency. Both list and
    // connected checks use this policy and the same empty HTTPS endpoints.
    public static async Task<ServerHealth> MeasureSteadyAsync(string id, HttpClient client, IReadOnlyList<Uri> endpoints, CancellationToken token)
    {
        _ = await MeasureAsync(id, client, endpoints, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        // A failed measured request must not be hidden behind a successful warmup.
        return await MeasureAsync(id, client, endpoints, token).ConfigureAwait(false);
    }

    // Race empty HTTPS responses. A blocked measurement host must not hold
    // back a working configuration. No response bodies or speed samples are read.
    public static async Task<ServerHealth> MeasureAsync(string id, HttpClient client, IReadOnlyList<Uri> endpoints, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfZero(endpoints.Count);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        async Task<TimeSpan?> Probe(Uri endpoint)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                request.Headers.CacheControl = new() { NoCache = true };
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stop.Token).ConfigureAwait(false);
                return response.StatusCode == HttpStatusCode.NoContent ? watch.Elapsed : null;
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { return null; }
        }
        var pending = endpoints.Distinct().Select(Probe).ToList();
        TimeSpan? latency = null;
        while (pending.Count > 0)
        {
            var done = await Task.WhenAny(pending).ConfigureAwait(false);
            pending.Remove(done);
            token.ThrowIfCancellationRequested();
            if (await done.ConfigureAwait(false) is { } measured) { latency = measured; break; }
        }
        await stop.CancelAsync().ConfigureAwait(false);
        await Task.WhenAll(pending).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var now = DateTimeOffset.UtcNow;
        return new ServerHealth { ServerId = id, TrafficVerified = latency.HasValue, Latency = latency,
            Status = latency is null ? ServerHealthStatus.Offline : latency.Value.TotalMilliseconds > 2500 ? ServerHealthStatus.Degraded
                : latency.Value.TotalMilliseconds > 800 ? ServerHealthStatus.Warning : ServerHealthStatus.Healthy,
            LastCheckedUtc = now, LastSuccessUtc = latency.HasValue ? now : null,
            FailureReason = latency.HasValue ? null : "NoVerifiedHttpResponse" };
    }

    public Task<IReadOnlyList<ServerHealth>> CheckManyAsync(IEnumerable<VpnServer> servers, int maxConcurrency, CancellationToken cancellationToken)
        => CheckManyAsync(servers, maxConcurrency, cancellationToken, null);

    public async Task<IReadOnlyList<ServerHealth>> CheckManyAsync(IEnumerable<VpnServer> servers, int maxConcurrency,
        CancellationToken cancellationToken, IProgress<ServerHealth>? progress)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrency, 1);
        var items = servers.ToArray();
        var results = new ServerHealth[items.Length];
        await Parallel.ForEachAsync(Enumerable.Range(0, items.Length), new ParallelOptions {
            MaxDegreeOfParallelism = Math.Min(MaxConcurrency, maxConcurrency), CancellationToken = cancellationToken
        }, async (i, token) => {
            results[i] = await CheckAsync(items[i], token).ConfigureAwait(false);
            progress?.Report(results[i]);
        }).ConfigureAwait(false);
        return results;
    }
}
