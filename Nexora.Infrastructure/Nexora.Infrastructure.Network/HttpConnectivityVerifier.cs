using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
namespace Nexora.Infrastructure.Network;

public sealed class HttpConnectivityVerifier(IAppLogger logger) : IConnectivityVerifier, IDisposable
{
    public async Task<TimeSpan?> VerifyAsync(int httpPort, CancellationToken cancellationToken)
    {
        // A call owns its client: a simultaneous quality check cannot dispose it.
        using var handler = new HttpClientHandler { UseProxy = httpPort > 0,
            Proxy = httpPort > 0 ? new WebProxy($"http://127.0.0.1:{httpPort}") : null,
            AllowAutoRedirect = false, UseCookies = false };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        if (httpPort > 0)
            return (await HttpPingHealthChecker.MeasureSteadyAsync("connected", client,
                HttpPingHealthChecker.ProbeEndpoints, cancellationToken).ConfigureAwait(false)).Latency;

        // The adapter and its routes may settle after the core announces startup.
        // Accept a verified response on either pass through the OS routing table.
        var result = await HttpPingHealthChecker.MeasureAsync("connected", client,
            HttpPingHealthChecker.ProbeEndpoints, cancellationToken).ConfigureAwait(false);
        return result.Latency ?? (await HttpPingHealthChecker.MeasureAsync("connected", client,
            HttpPingHealthChecker.ProbeEndpoints, cancellationToken).ConfigureAwait(false)).Latency;
    }
    public void Dispose() { }
}
