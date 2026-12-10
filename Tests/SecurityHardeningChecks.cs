using System.IO;
using System.IO.Compression;
using System.Text.Json;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Infrastructure.Update;

internal static class SecurityHardeningChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const string profile = "client\ndev tun\nremote vpn.example.invalid 1194\n<ca>\nSYNTHETIC\n</ca>\n";
        foreach (string directive in new[] { "--up run.cmd", "\"up\" run.cmd", "'up' run.cmd", "tls-crypt-v2-verify run.cmd", "pkcs11-providers evil.dll", "providers evil", "engine evil", "tls-export-cert C:/temp", "replay-persist C:/temp/state", "<connection>\n--config injected.ovpn\n</connection>", "<unknown>\nconfig evil\n</unknown>" })
            check(!OpenVpnProfileParser.IsSafeForInAppConnection(profile + directive + "\n", out _), "OpenVPN rejects unsafe or ambiguous option: " + directive.Replace('\n',' '));
        check(!OpenVpnProfileParser.IsSafeForInAppConnection(profile + "<ca>\nunclosed", out _), "OpenVPN rejects unterminated inline blocks");
        check(OpenVpnProfileParser.IsSafeForInAppConnection(profile + "<connection>\nremote backup.example.invalid 443 tcp\n</connection>\n", out _), "OpenVPN preserves safe connection blocks");
        check(!OpenVpnProfileParser.TryPrepareRuntimeProfile(profile + "auth-user-pass\n", "alice:secret", "D:\\session\nauth.txt", "D:\\session\\management.txt", "secret", 23458, out _, out _, out _), "OpenVPN rejects newline injection through generated file paths");
        foreach (var ports in new[] { (10810,65534), (10810,65535), (1025,65535), (65534,65535), (10808,10809) }) {
            var options = (Nexora.Core.Configuration.AppSettings.Default with { SocksPort=ports.Item1, HttpPort=ports.Item2 }).ToVpnOptions();
            check(new[] {options.SocksPort,options.HttpPort,options.StatsPort,options.BridgeStatsPort}.Distinct().Count()==4 && options.StatsPort is >1024 and <=65535 && options.BridgeStatsPort is >1024 and <=65535,
                $"User and statistics ports never collide at the upper boundary: {ports}");
        }
        var manifest = JsonSerializer.Deserialize<UpdateManifest>("{\"version\":\"0.9.14\",\"url\":\"https://example.invalid/setup.exe\",\"sha256\":null,\"deltas\":null}")!;
        check(!manifest.IsUsable() && manifest.SelectDelta(new Version(0,9,13), true) == null, "Null update hashes and delta arrays are rejected without crashing");
        manifest = new UpdateManifest { Deltas = JsonSerializer.Deserialize<UpdateDelta[]>("[null,{\"sha256\":null,\"size\":1}]")! };
        check(manifest.SelectDelta(new Version(0,9,13), true) == null, "Null delta items and hashes cannot crash update selection");
        foreach (string json in new[] { "{\"files\":null}", "{\"files\":[null]}", "{\"fromVersion\":\"0.9.13\",\"version\":\"0.9.14\",\"architecture\":\"any\",\"files\":[{\"path\":null}]}", "{\"fromVersion\":\"0.9.13\",\"version\":\"0.9.14\",\"architecture\":\"any\",\"files\":[{\"path\":\"missing.dll\",\"previousHashes\":null}]}" })
        {
            string root = Path.Combine(Path.GetTempPath(), "nexora-invalid-patch-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
            try {
                string archive = Path.Combine(root,"bad.zip");
                using (var zip = ZipFile.Open(archive,ZipArchiveMode.Create)) using (var writer = new StreamWriter(zip.CreateEntry(UpdatePatch.MetadataName).Open())) writer.Write(json);
                bool rejected=false;try { UpdatePatch.Validate(archive,root,new Version(0,9,13)); } catch(InvalidDataException) { rejected=true; }
                check(rejected,"Malformed patch metadata is rejected as invalid data: " + json);
            } finally { Directory.Delete(root,true); }
        }
    }
}
