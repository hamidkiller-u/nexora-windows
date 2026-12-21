using System.IO.Compression;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Nexora.App.Services;
using Nexora.App.Views;
using Nexora.Core.Errors;
using Nexora.Core.Parsing;
using Nexora.Core.Vpn;
using Nexora.Core.Configuration;

internal static class PortableTransferChecks
{
    internal static async Task Run(Action<bool, string> check)
    {
        const string link = "trojan://MiXeD%2BPassword@example.invalid:443?peer=tls.example.invalid&allowInsecure=1#US%201.3";
        check(ShareLinkParser.TryParse(link, out var server, out _) && server.OriginalLink == link, "Imported configuration retains its original share link byte-for-byte");
        var config = JsonNode.Parse(SingBoxConfigBuilder.Build(server!, new VpnOptions()))!;
        var outbound = config["outbounds"]!.AsArray().Single(n => (string?)n!["tag"] == "proxy")!;
        check((bool?)outbound["tls"]?["enabled"] == true && (string?)outbound["tls"]?["server_name"] == "tls.example.invalid", "Trojan defaults to TLS and retains the peer SNI alias");
        check((bool?)outbound["tls"]?["insecure"] == true, "An explicit per-config allowInsecure preference reaches the core");
        bool pinRequired = false;
        try { XrayConfigBuilder.Build(server!, new VpnOptions()); } catch (VpnException ex) { pinRequired = ex.Error.Code == VpnErrorCode.CertificatePinRequired; }
        check(pinRequired, "Xray's removed allowInsecure option produces an actionable error before core launch");
        var pinned = server! with { Transport = new Dictionary<string,string>(server!.Transport, StringComparer.OrdinalIgnoreCase) { ["pcs"] = new string('a',64) } };
        var xray = JsonNode.Parse(XrayConfigBuilder.Build(pinned, new VpnOptions()))!;
        check((string?)xray["outbounds"]![0]!["streamSettings"]!["tlsSettings"]!["pinnedPeerCertSha256"] == new string('a',64) &&
            xray["outbounds"]![0]!["streamSettings"]!["tlsSettings"]!["allowInsecure"] == null && CoreSelector.SelectFor(pinned) == VpnCoreKind.Xray,
            "Certificate pin fields are preserved and route to a compatible core without removed flags");
        var single = new MobileSyncImport(new[] { new MobileSyncEntry(link, "Personal", false) });
        check(PortableSyncTransfer.BuildShareText(single) == link, "One selected configuration exports its original link");
        const string url = "https://sub.example.invalid/CaseSensitive?token=MiXeD%2BValue";
        var subscription = new MobileSyncImport(new[] { new MobileSyncEntry(url, "اشتراک", true) });
        check(PortableSyncTransfer.BuildShareText(subscription) == url, "One subscription exports its original update URL, without resolving its content");
        var bundle = new MobileSyncImport(new[] { single.Entries[0], subscription.Entries[0], single.Entries[0] with { Name = "Second group" } }, new MobileSyncFeatures(true, null, null, false, null));
        string share = PortableSyncTransfer.BuildShareText(bundle);
        var decoded = PortableSyncTransfer.Parse(share);
        check(share.StartsWith("nexora://import?v=1&data=") && decoded.EntryCount == 3, "Portable Nexora link carries selected groups and subscription without a LAN address");
        check(decoded.Entries[0].Value == link && decoded.Entries[1].Value == url && decoded.Features?.BlockAds == true, "GZIP/base64url round trip preserves case, escaped credentials, group names and optional features");
        check(PortableSyncTransfer.Parse(PortableSyncTransfer.Serialize(bundle)).EntryCount == 3, "The same envelope imports from a plain Nexora file");
        var vector = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory,"transfer-v1-vectors.json")))!;
        var external = PortableSyncTransfer.Parse(vector["link"]!.GetValue<string>());
        var externalFile = PortableSyncTransfer.Parse(vector["json"]!.GetValue<string>());
        check(external.EntryCount == 2 && external.Entries.SequenceEqual(externalFile.Entries) && external.Features == externalFile.Features,
            "A Python-generated GZIP/base64url fixture decodes identically to its JSON file");
        check(PortableSyncWindow.ReadInput(url).Entries.Single().IsSubscription, "Offline import stores a subscription as an updateable subscription without a download");
        check(PortableSyncWindow.ReadInput(link).Entries.Single().Value == link, "Offline import accepts a direct original configuration link");
        foreach (string invalid in new[] { "nexora://import?v=2&data=abc", "nexora://import?v=1&data=***", "nexora://other?v=1&data=abc", "{\"kind\":\"nexora-sync\",\"version\":2,\"sources\":[]}", "{\"kind\":\"nexora-sync\",\"version\":1,\"sources\":[{\"kind\":\"subscription\",\"value\":\"file:///secret\"}]}" })
        {
            bool rejected = false;
            try { PortableSyncTransfer.Parse(invalid); } catch (FormatException) { rejected = true; }
            check(rejected, "Invalid transfer is rejected before import");
        }
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionLevel.Optimal, true))
            gzip.Write(new byte[PortableSyncTransfer.MaxBodyBytes + 1]);
        string bomb = "nexora://import?v=1&data=" + Convert.ToBase64String(compressed.ToArray()).TrimEnd('=').Replace('+','-').Replace('/','_');
        bool oversized = false;
        try { PortableSyncTransfer.Parse(bomb); } catch (FormatException) { oversized = true; }
        check(oversized, "Compressed transfers cannot expand beyond 16 MiB");
        check(!PortableSyncTransfer.FitsQr(new string('x', 1801)), "Oversized transfers fall back to file or copied link");
        foreach (var (message, code) in new[] {
            ("tls: failed to verify certificate", VpnErrorCode.TlsHandshakeFailed),
            ("dial tcp: i/o timeout", VpnErrorCode.ConnectionTimeout),
            ("lookup example.invalid: no such host", VpnErrorCode.DnsResolutionFailed),
            ("listen tcp 127.0.0.1:10809: bind: Only one usage of each socket address is normally permitted.", VpnErrorCode.LocalPortUnavailable),
            ("listen tcp 127.0.0.1:10809: bind: address already in use", VpnErrorCode.LocalPortUnavailable),
            ("connection refused", VpnErrorCode.ServerUnreachable),
            ("authentication failed", VpnErrorCode.AuthenticationFailed),
            ("decode config: unknown field", VpnErrorCode.InvalidConfiguration) })
            check(CoreFailureClassifier.Classify(message)?.Code == code, "Core evidence produces the specific error category: " + code);
        await Task.CompletedTask;
    }
}
