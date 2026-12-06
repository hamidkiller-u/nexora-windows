using System.IO;
using System.Net.Http;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Errors;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Vpn;

/// <summary>Explicit opt-in public probes, never part of the deterministic regression suite.</summary>
internal static class PublicProtocolProbes
{
    internal static async Task Run(string? sourceOverride = null)
    {
        string source = sourceOverride ?? "https://raw.githubusercontent.com/mahdibland/V2RayAggregator/master/sub/sub_merge.txt";
        using var download = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(25) };
        string text;
        try {
            using var response = await download.GetAsync(source, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            using var stream = await response.Content.ReadAsStreamAsync();
            using var reader = new StreamReader(stream);
            char[] data = new char[2 * 1024 * 1024];
            int length = await reader.ReadBlockAsync(data, 0, data.Length);
            text = new string(data, 0, length);
        }
        catch (Exception)
        {
            try { text = await download.GetStringAsync("https://github.com/mahdibland/V2RayAggregator/raw/refs/heads/master/sub/sub_merge.txt"); }
            catch (Exception ex) { Console.WriteLine("SOURCE_UNAVAILABLE " + ex.GetType().Name); return; }
        }
        var parsed = ConfigTextExtractor.Extract(text).Links.Select(link => ShareLinkParser.TryParse(link, out var server, out _) ? server : null).Where(s => s != null).ToArray();
        if (text.Contains("<html", StringComparison.OrdinalIgnoreCase) || parsed.Length == 0) { Console.WriteLine("SOURCE_UNAVAILABLE NonConfigurationResponse"); return; }
        foreach (var protocol in new[] { VpnProtocol.Trojan, VpnProtocol.VMess, VpnProtocol.VLess })
        {
            var candidates = parsed.Where(s => s!.Protocol == protocol).Take(3).ToArray();
            if (candidates.Length == 0) Console.WriteLine(protocol + " NO_SAMPLE_IN_SOURCE");
            for (int i = 0; i < candidates.Length; i++)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(14));
                await using var engine = new SingBoxEngine(new Logger());
                var options = new VpnOptions { Mode = TunnelMode.SystemProxy, SocksPort = LocalProtocolChecks.FreePort(), HttpPort = LocalProtocolChecks.FreePort(), StatsPort = LocalProtocolChecks.FreePort(), StartupTimeout = TimeSpan.FromSeconds(4) };
                try
                {
                    await engine.StartAsync(candidates[i]!, options, timeout.Token);
                    using var verifier = new HttpConnectivityVerifier(new Logger());
                    TimeSpan? latency = await verifier.VerifyAsync(options.HttpPort, timeout.Token);
                    Console.WriteLine(protocol + " sample " + (i + 1) + (latency.HasValue ? " VERIFIED_PROXY_TRAFFIC " + (int)latency.Value.TotalMilliseconds + "ms" : " NOT_VERIFIED " + (engine.LastFailure?.Code.ToString() ?? "TrafficVerification")));
                    if (latency.HasValue) break;
                }
                catch (Exception ex) { Console.WriteLine(protocol + " sample " + (i + 1) + " FAILED " + (ex is VpnException ve ? ve.Error.Code.ToString() : ex is OperationCanceledException ? "Timeout" : ex.GetType().Name)); }
                finally { await engine.StopAsync(default); }
            }
        }
    }
    private sealed class Logger : IAppLogger { public void Log(LogLevel level, string message, Exception? exception = null) { } }
}
