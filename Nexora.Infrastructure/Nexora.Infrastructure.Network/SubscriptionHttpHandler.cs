using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Nexora.Infrastructure.Network;

// A refresh must work even while Windows points to a starting or broken proxy.
public sealed class SubscriptionHttpHandler(Func<int> proxyPort) : HttpMessageHandler
{
    private readonly HttpClient _direct = new(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(8) };
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            using var direct = Copy(request);
            return await _direct.SendAsync(direct, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            using var handler = new HttpClientHandler { UseProxy = true, Proxy = new WebProxy($"http://127.0.0.1:{proxyPort()}") };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) };
            using var fallback = Copy(request);
            return await client.SendAsync(fallback, cancellationToken).ConfigureAwait(false);
        }
    }
    private static HttpRequestMessage Copy(HttpRequestMessage request)
    {
        var result = new HttpRequestMessage(request.Method, request.RequestUri);
        foreach (var header in request.Headers) result.Headers.TryAddWithoutValidation(header.Key, header.Value);
        return result;
    }
    protected override void Dispose(bool disposing) { if (disposing) _direct.Dispose(); base.Dispose(disposing); }
}
