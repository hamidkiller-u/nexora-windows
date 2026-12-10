using System.Text;
using System.Text.Json.Nodes;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Core.Vpn;

internal static class ImportProtocolAuditChecks
{
    internal static readonly string Key = Convert.ToBase64String(Enumerable.Range(1,32).Select(n => (byte)n).ToArray());
    internal static string WireGuardProfile => $"""
        # Name = Private WireGuard
        [Interface]
        PrivateKey = {Key}
        Address = 10.23.0.2/32, fd00::2/128
        DNS = 1.1.1.1
        MTU = 1280
        [Peer]
        PublicKey = {Key}
        PresharedKey = {Key}
        AllowedIPs = 0.0.0.0/0, ::/0
        Endpoint = [2001:db8::1]:51820
        PersistentKeepalive = 0
        """;

    internal static void Run(Action<bool,string> check)
    {
        var failures = new List<string>();
        void Verify(bool ok,string message) { if (ok) check(true,message); else { failures.Add(message); Console.WriteLine("FAIL "+message); } }
        var wg = ConfigTextExtractor.Extract(WireGuardProfile);
        Verify(wg.Links.Count == 1 && wg.Rejected.Count == 0, "A dual-stack WireGuard profile extracts as one valid configuration");
        Verify(QrImportService.Classify(WireGuardProfile) == QrPayloadKind.SingleConfig, "A multiline single WireGuard profile is classified as one config, not a subscription or config list");
        if (wg.Links.Count == 1 && ShareLinkParser.TryParse(wg.Links[0],out var server,out _))
        {
            var endpoint=JsonNode.Parse(SingBoxConfigBuilder.Build(server,new VpnOptions()))!["endpoints"]![0]!;
            Verify((int?)endpoint["peers"]![0]!["persistent_keepalive_interval"] == 0, "WireGuard PersistentKeepalive=0 survives import and runtime generation");
            Verify((string?)endpoint["peers"]![0]!["pre_shared_key"] == Key && endpoint["address"]!.AsArray().Count==2,
                "WireGuard IPv6, both local addresses and preshared key survive runtime generation");
        }
        var multi=ConfigTextExtractor.Extract(WireGuardProfile+$"\n[Peer]\nPublicKey = {Key}\nEndpoint = other.invalid:51820\nAllowedIPs = 10.0.0.0/8\n");
        Verify(multi.Links.Count==0 && multi.Rejected.Count>0,"A multi-peer WireGuard profile is never silently merged into one damaged peer");
        var commented=ConfigTextExtractor.Extract(WireGuardProfile.Replace("MTU = 1280","MTU = 1280 # standard mobile MTU"));
        Verify(commented.Links.Count==1 && ShareLinkParser.TryParse(commented.Links[0],out var cs,out _) && cs.Transport["mtu"]=="1280",
            "WireGuard inline comments are removed from option values");
        string prefix="wireguard://"+Uri.EscapeDataString(Key)+"@wg.example.invalid:51820?publickey="+Uri.EscapeDataString(Key);
        Verify(!ShareLinkParser.TryParse(prefix.Replace(Uri.EscapeDataString(Key),"bad"),out _,out _),"Invalid WireGuard keys are rejected before saving or starting the core");
        Verify(!ShareLinkParser.TryParse(prefix+"&address=10.0.0.2%2F99",out _,out _),"Invalid WireGuard CIDR is rejected before runtime generation");
        Verify(!ShareLinkParser.TryParse(prefix+"&persistent_keepalive_interval=-1",out _,out _),"Invalid WireGuard keepalive is rejected before runtime generation");
        Verify(!QrImportService.IsSubscriptionUrl("https://") && !QrImportService.IsSubscriptionUrl("https://example.invalid/ text"),
            "Incomplete and whitespace-containing HTTP text is not classified as a subscription");
        Verify(QrImportService.IsSubscriptionUrl("https://example.invalid/sub?token=AbC") && SubscriptionSource.Classify(prefix)==SubscriptionKind.Manual,
            "A real HTTP subscription stays separate from a standalone protocol link");
        Strings.Use(AppLanguage.Persian);
        var email="premium@example.com";
        Verify(Countries.LocaliseQualifier(email)==email,"Translation preserves the entire email address, including a translatable local part");
        var domain="(premium.example.com)";
        Verify(Countries.LocaliseQualifier(domain)==domain,"Translation preserves a domain inside punctuation");
        var link="vless://VIP@premium.example.com:443?security=tls#gaming";
        Verify(Countries.LocaliseQualifier(link)==link,"Translation preserves complete protocol links without modifying credentials or fragments");
        Verify(Countries.Resolve(null,"premium@germany.com")==null && Countries.Resolve(null,"(germany.example.com)")==null,
            "Country labels are not inferred from an email or hostname embedded in the display name");
        string handles=Countries.LocaliseQualifier("@first @second gaming");
        Verify(handles.Split(Strings.Get("Label.HandleHint")).Length-1==1,"A name with several handles shows the explanatory note once");
        var timer=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<10000;i++) Countries.LocaliseQualifier("MCI gaming low latency @first @second");
        Verify(timer.Elapsed < TimeSpan.FromSeconds(2),"Repeated translations use a bounded cache and complete ten thousand calls within two seconds");
        Console.WriteLine("Translation repeat benchmark: "+timer.ElapsedMilliseconds+" ms");
        Strings.Use(AppLanguage.English);
        Verify(Countries.LocaliseQualifier("MCI gaming low latency @first @second").Contains("gaming"),"Changing the UI language does not reuse a cached Persian translation");
        if(failures.Count>0) throw new Exception($"{failures.Count} import/translation checks failed: "+string.Join("; ",failures));
    }
}
