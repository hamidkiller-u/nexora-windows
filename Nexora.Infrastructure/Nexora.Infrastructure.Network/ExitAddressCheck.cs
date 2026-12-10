using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;

namespace Nexora.Infrastructure.Network;

public sealed class ExitAddressCheck(IAppLogger logger)
{
    private static readonly string[] Services = ["https://www.cloudflare.com/cdn-cgi/trace",
        "https://api.ipify.org?format=json", "https://ipinfo.io/json"];

    public async Task<ExitAddress> QueryAsync(int httpProxyPort, CancellationToken cancellationToken)
    {
        using var handler = new HttpClientHandler { UseProxy = httpProxyPort > 0,
            Proxy = httpProxyPort > 0 ? new WebProxy("127.0.0.1", httpProxyPort) : null,
            UseCookies = false, AllowAutoRedirect = false };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(4) };
        return await QueryWithClientAsync(client, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ExitAddress> QueryWithClientAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        async Task<ExitAddress?> Probe(string url)
        {
            using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            requestTimeout.CancelAfter(TimeSpan.FromSeconds(3));
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.CacheControl = new() { NoCache = true, NoStore = true };
                using var response = await client.SendAsync(request, requestTimeout.Token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                var body = await response.Content.ReadAsStringAsync(requestTimeout.Token).ConfigureAwait(false);
                string? address, country;
                if (url.Contains("cdn-cgi/trace", StringComparison.Ordinal))
                {
                    var lines = body.Split('\n');
                    address = lines.FirstOrDefault(line => line.StartsWith("ip=", StringComparison.Ordinal))?[3..].Trim();
                    country = lines.FirstOrDefault(line => line.StartsWith("loc=", StringComparison.Ordinal))?[4..].Trim();
                }
                else
                {
                    using var json = JsonDocument.Parse(body);
                    address = json.RootElement.TryGetProperty("ip", out var ip) ? ip.GetString() : null;
                    country = json.RootElement.TryGetProperty("country", out var location) ? location.GetString() : null;
                }
                return IPAddress.TryParse(address, out var parsed) ? new ExitAddress(parsed.ToString(), country ?? "") : null;
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return null; }
            catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException)
            {
                logger.Log(LogLevel.Debug, "An IP lookup service did not answer.");
                return null;
            }
        }
        var pending = Services.Select(Probe).ToList();
        ExitAddress? result = null;
        try
        {
            while (pending.Count > 0)
            {
                var done = await Task.WhenAny(pending).ConfigureAwait(false);
                pending.Remove(done);
                cancellationToken.ThrowIfCancellationRequested();
                if (await done.ConfigureAwait(false) is { } address) { result = address; break; }
            }
        }
        finally
        {
            await stop.CancelAsync().ConfigureAwait(false);
            await Task.WhenAll(pending).ConfigureAwait(false);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return result ?? new ExitAddress("", "");
    }
}
