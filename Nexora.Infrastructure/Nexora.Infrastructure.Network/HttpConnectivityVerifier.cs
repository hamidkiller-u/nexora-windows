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
        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var pending = new[] { Probe(client, "https://www.gstatic.com/generate_204", stop.Token),
                Probe(client, "https://cp.cloudflare.com/generate_204", stop.Token) }.ToList();
            var all = pending.ToArray();
            TimeSpan? result = null;
            while (pending.Count > 0)
            {
                var done = await Task.WhenAny(pending).ConfigureAwait(false); pending.Remove(done);
                result = await done.ConfigureAwait(false);
                if (result.HasValue) { stop.Cancel(); break; }
            }
            await Task.WhenAll(all).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (result.HasValue) return result;
        }
        return null;
    }
    private async Task<TimeSpan?> Probe(HttpClient client, string url, CancellationToken token)
    {
        try
        {
            var watch = Stopwatch.StartNew();
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            // A captive portal, login page or filtering response is not verified internet.
            return response.StatusCode == HttpStatusCode.NoContent ? watch.Elapsed : null;
        }
        catch (OperationCanceledException) { return null; }
        catch (HttpRequestException) { logger.Log(LogLevel.Debug, "Internet verification request failed."); return null; }
    }
    public void Dispose() { }
}
