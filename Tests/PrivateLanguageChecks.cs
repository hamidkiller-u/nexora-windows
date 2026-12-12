using System.IO;
using System.Text.Json;
using Nexora.App.Localization;
using Nexora.App.ViewModels;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Infrastructure.Network;

internal static class PrivateLanguageChecks
{
    internal static async Task Run(string source, string directory)
    {
        Directory.CreateDirectory(directory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(directory));
        var settings = JsonSerializer.Deserialize<AppSettings>(await File.ReadAllTextAsync(Path.Combine(source,"settings.json")))!;
        var saved = JsonSerializer.Deserialize<VpnServer[]>(await File.ReadAllTextAsync(Path.Combine(source,"servers.cache.json")))!;
        string Category(VpnServer s) => s.Protocol == VpnProtocol.VLess && s.Transport.GetValueOrDefault("security") == "reality" ? "Reality" : s.Protocol.ToString();
        Strings.Use(AppLanguage.English);
        var results = new List<object>();
        foreach (var category in new[] { "VLess", "VMess", "Reality", "Tuic", "Hysteria2", "WireGuard", "OpenVPN" })
        {
            var candidates = saved.Where(s => Category(s)==category && ServerLabel.Classify(s.Name)==ServerRowKind.Location)
                .OrderByDescending(s=>s.Id==settings.LastServerId).Take(2).ToArray();
            if (candidates.Length==0) { Console.WriteLine(category+" NO_SAVED_SAMPLE"); results.Add(new { category, status="NO_SAVED_SAMPLE" }); continue; }
            if (category=="OpenVPN" && !File.Exists(Nexora.Infrastructure.AppPaths.OpenVpnExecutable))
            { Console.WriteLine(category+" MISSING_OPENVPN_CLIENT"); results.Add(new { category,status="MISSING_OPENVPN_CLIENT" }); continue; }
            foreach (bool translate in new[] {false,true})
            {
                ServerRowViewModel.Translate=translate;
                bool verified=false; int tested=0;
                foreach (var candidate in candidates)
                {
                    var row=new ServerRowViewModel(candidate); row.RefreshLanguage(); tested++;
                    var checker=new HttpPingHealthChecker(new Quiet(),()=>settings.ToVpnOptions() with { Mode=TunnelMode.SystemProxy, ExclusiveConnection=false });
                    using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(19));
                    try {
                        var result=await checker.CheckAsync(row.Server,timeout.Token);
                        if(result.TrafficVerified) { verified=true; break; }
                    } catch(OperationCanceledException) { }
                }
                string status=verified?"VERIFIED_HTTPS_TRAFFIC":"NOT_VERIFIED";
                Console.WriteLine(category+" English translation="+translate+" "+status+" tested="+tested);
                results.Add(new{category,translate,status,tested});
            }
        }
        await File.WriteAllTextAsync(Path.Combine(directory,"aggregate.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions {WriteIndented=true}));
    }
    private sealed class Quiet:IAppLogger { public void Log(LogLevel level,string message,Exception? exception=null){} }
}
