using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Models;
using Nexora.Core.Errors;
using Nexora.Core.Parsing;
using System.Linq;

namespace Nexora.Infrastructure.Network;

// Prefer the active Nexora proxy so the refresh can reach filtered hosts and
// doesn't need a direct route around the kill switch.
public sealed class SubscriptionHttpHandler(Func<int?> activeProxyPort, HttpPingHealthChecker? isolatedProxy = null) : HttpMessageHandler
{
    internal static readonly HttpRequestOptionsKey<VpnServer[]> CachedRoutes = new("Nexora.SubscriptionRoutes");
    private static readonly TimeSpan RouteTimeout = TimeSpan.FromSeconds(8);
    private readonly HttpClient _direct = CreateClient(useProxy: false);
    private readonly HttpClient _system = CreateClient(useProxy: true);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        int? port = activeProxyPort();
        using var local = port is > 0 ? CreateClient(true, new WebProxy($"http://127.0.0.1:{port}")) : null;
        HttpClient preferred = local ?? _direct;
        HttpClient? alternate = local != null ? _direct :
            HttpClient.DefaultProxy.IsBypassed(request.RequestUri!) ? null : _system;

        HttpResponseMessage? failedResponse = null;
        Exception? failure = null;
        async Task<HttpResponseMessage?> TryRouteAsync(Func<Task<HttpResponseMessage>> send)
        {
            try
            {
                var response = await send().ConfigureAwait(false);
                bool accepted = false;
                try
                {
                    accepted = await LooksUsableAsync(response, token).ConfigureAwait(false);
                    if (accepted) return response;
                    failedResponse ??= response;
                }
                finally
                {
                    if (!accepted && !ReferenceEquals(failedResponse, response)) response.Dispose();
                }
            }
            catch (Exception exception) when (!token.IsCancellationRequested &&
                exception is HttpRequestException or OperationCanceledException or VpnException or System.IO.IOException)
            {
                failure ??= exception;
            }
            return null;
        }

        try
        {
            var usable = await TryRouteAsync(() => SendCopyAsync(preferred, request, token)).ConfigureAwait(false);
            if (usable != null) return usable;
            if (alternate != null)
            {
                usable = await TryRouteAsync(() => SendCopyAsync(alternate, request, token)).ConfigureAwait(false);
                if (usable != null) return usable;
            }
            if (isolatedProxy != null && request.Options.TryGetValue(CachedRoutes, out var routes))
            {
                foreach (var route in routes)
                {
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
                    limit.CancelAfter(TimeSpan.FromSeconds(10));
                    usable = await TryRouteAsync(() => isolatedProxy.WithIsolatedProxyAsync(route,
                        (client, probeToken) => SendCopyAsync(client, request, probeToken), limit.Token)).ConfigureAwait(false);
                    if (usable != null) return usable;
                }
            }

            if (failedResponse == null)
                throw failure ?? new HttpRequestException("No subscription route returned a response.");
            var original = failedResponse;
            failedResponse = null;
            return original;
        }
        finally { failedResponse?.Dispose(); }
    }

    private static async Task<bool> LooksUsableAsync(HttpResponseMessage response, CancellationToken token)
    {
        var body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
        var text = Base64Text.TryDecodeUtf8(body, out var decoded) ? decoded : body;
        if (SubscriptionServerProvider.ClassifyAccountNotice(text) != SubscriptionAccountStatus.ActiveOrUnknown)
            return true;
        if (!response.IsSuccessStatusCode || string.IsNullOrWhiteSpace(text) || text.TrimStart().StartsWith('<'))
            return false;
        if (response.Headers.TryGetValues("Subscription-Userinfo", out var usage) &&
            SubscriptionInfoParser.Parse(Array.Empty<string>(), string.Join(";", usage)).StatusAt(DateTimeOffset.UtcNow)
                != SubscriptionAccountStatus.ActiveOrUnknown) return true;
        return SubscriptionParser.Parse(body).Servers.Any(server =>
            !SubscriptionInfoParser.IsSummaryLabel(server.Name) ||
            SubscriptionServerProvider.ClassifyAccountNotice(server.Name) != SubscriptionAccountStatus.ActiveOrUnknown);
    }

    private static async Task<HttpResponseMessage> SendCopyAsync(HttpClient client, HttpRequestMessage request, CancellationToken token)
    {
        using var copy = new HttpRequestMessage(request.Method, request.RequestUri);
        foreach (var header in request.Headers) copy.Headers.TryAddWithoutValidation(header.Key, header.Value);
        return await client.SendAsync(copy, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false);
    }

    private static HttpClient CreateClient(bool useProxy, IWebProxy? proxy = null) =>
        new(new HttpClientHandler { UseProxy = useProxy, Proxy = proxy, UseCookies = false })
        {
            Timeout = RouteTimeout,
            MaxResponseContentBufferSize = 16 * 1024 * 1024
        };

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _direct.Dispose(); _system.Dispose(); }
        base.Dispose(disposing);
    }
}
