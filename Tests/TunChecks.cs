using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Net;
using System.Net.Http;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Core.Vpn;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Vpn;

internal static class TunChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var server=new VpnServer { Id="tun-fixture",Name="synthetic",Host="example.invalid",Port=443,Protocol=VpnProtocol.Trojan,Credential="synthetic" };
        var options=new VpnOptions {Mode=TunnelMode.Tun,LoopbackInterface="Loopback Pseudo-Interface 1",TunnelRouteExclusions=new[]{"192.0.2.1/32"}};
        foreach (bool bridge in new[]{false,true})
        {
            string config=bridge?SingBoxConfigBuilder.BuildTunBridge(server,options):SingBoxConfigBuilder.Build(server,options);
            var root=JsonNode.Parse(config)!;var tun=root["inbounds"]!.AsArray().Single();
            check(tun["address"]!.AsArray().Count==2 && (bool?)tun["strict_route"]==true && (int?)tun["mtu"]==1400,
                "TUN captures both address families with strict DNS routing: "+bridge);
            check(tun["route_exclude_address"]!.AsArray().Any(n=>(string?)n=="192.0.2.1/32"),
                "The transport endpoint cannot be routed back into its own tunnel: "+bridge);
            if(bridge) check((string?)root["outbounds"]![0]!["bind_interface"]==options.LoopbackInterface,
                "The SOCKS bridge binds loopback instead of the physical default interface");
            check(root["route"]!["rules"]!.AsArray().Any(r=>(int?)r!["port"]==53 && (string?)r["action"]=="hijack-dns")
                && (string?)root["dns"]!["servers"]![0]!["type"]=="https",
                "TUN DNS uses an explicit port rule and HTTPS over the proxy without UDP relay: "+bridge);
            string path=Path.Combine(AppPaths.DataDirectory,"tun-schema-"+bridge+".json");File.WriteAllText(path,config);
            using var core=Process.Start(new ProcessStartInfo(AppPaths.CoreExecutable) {ArgumentList={"check","-c",path},UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})!;
            string output=core.StandardOutput.ReadToEnd()+core.StandardError.ReadToEnd();core.WaitForExit();
            check(core.ExitCode==0,"Bundled sing-box accepts the corrected TUN configuration: "+bridge+" "+output);
        }
        check(SingBoxConfigBuilder.TunDnsAddress=="172.19.0.2","The DNS peer is distinct from the adapter's own address");
        var named = server with { Host = "transport.example.invalid", Protocol = VpnProtocol.VLess,
            Credential = "22222222-2222-4222-8222-222222222222",
            Transport = new Dictionary<string,string> { ["security"] = "tls", ["peer"] = "certificate.example.invalid" } };
        var resolvedOptions = options with { ResolvedServerAddress = "192.0.2.17", TransportInterface = "Ethernet" };
        var sing = JsonNode.Parse(SingBoxConfigBuilder.Build(named, resolvedOptions))!;
        var xray = JsonNode.Parse(XrayConfigBuilder.Build(named, resolvedOptions with { Mode = TunnelMode.SystemProxy }))!;
        check((string?)sing["outbounds"]![0]!["server"] == "192.0.2.17" &&
            (string?)sing["outbounds"]![0]!["bind_interface"] == "Ethernet" &&
            (string?)sing["outbounds"]![0]!["tls"]!["server_name"] == "certificate.example.invalid" &&
            (string?)xray["outbounds"]![0]!["settings"]!["vnext"]![0]!["address"] == "192.0.2.17" &&
            (string?)xray["outbounds"]![0]!["streamSettings"]!["tlsSettings"]!["serverName"] == "certificate.example.invalid",
            "Both cores keep the TLS peer name, and native TUN binds to the transport interface");
        check(!(AppSettings.Default with {KillSwitch=true,ExclusiveConnection=false}).ToVpnOptions().ExclusiveConnection,
            "Enabling the kill switch does not silently disconnect unrelated Windows VPN sessions");
    }

    internal static async Task ProbeSaved(string source,string directory)
    {
        Directory.CreateDirectory(directory);Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",Path.GetFullPath(directory));
        string resultPath=Path.Combine(directory,"result.json");
        if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
        { await File.WriteAllTextAsync(resultPath,"{\"administrator\":false}");return; }
        var settings=JsonSerializer.Deserialize<AppSettings>(await File.ReadAllTextAsync(Path.Combine(source,"settings.json")))!;
        var servers=JsonSerializer.Deserialize<VpnServer[]>(await File.ReadAllTextAsync(Path.Combine(source,"servers.cache.json")))!
            .Where(s=>Nexora.App.Localization.ServerLabel.Classify(s.Name)==Nexora.App.Localization.ServerRowKind.Location && s.Protocol!=VpnProtocol.OpenVPN).ToArray();
        var candidates=servers.Where(s=>s.Protocol!=VpnProtocol.WireGuard).GroupBy(s=>CoreSelector.SelectFor(s,settings.ToVpnOptions())).Take(2).ToArray();
        var results=new List<object>();
        await File.WriteAllTextAsync(Path.Combine(directory,"started.json"),"{\"administrator\":true}");
        foreach(var group in candidates)
        {
            var logger=new Logger(directory);
            VpnServer? server=null;
            var quality=new HttpPingHealthChecker(logger,()=>settings.ToVpnOptions());
            foreach(var candidate in group.OrderByDescending(s=>s.Id==settings.LastServerId)
                .ThenBy(s=>s.Protocol==VpnProtocol.WireGuard?3:s.Transport.GetValueOrDefault("type")=="ws"?0:s.Transport.GetValueOrDefault("security")=="none"?1:2).Take(8))
                if((await quality.CheckAsync(candidate,default)).TrafficVerified) {server=candidate;break;}
            if(server==null)
            {
                results.Add(new {core=group.Key.ToString(),connected=false,error="NoWorkingConfigurationBeforeTun"});
                await File.WriteAllTextAsync(resultPath,JsonSerializer.Serialize(results));continue;
            }
            var preflight=new List<object>();
            await using(var engine=new SingBoxEngine(logger,Path.Combine(directory,"dns-preflight.json")))
            {
                var probeOptions=settings.ToVpnOptions() with {Mode=TunnelMode.SystemProxy,ExclusiveConnection=false,SocksPort=22808,HttpPort=22809,StatsPort=22810};
                await engine.StartAsync(server,probeOptions,default);
                using var client=new HttpClient(new HttpClientHandler {UseProxy=true,Proxy=new WebProxy("http://127.0.0.1:22809")}) {Timeout=TimeSpan.FromSeconds(8)};
                foreach(string host in new[]{"1.1.1.1","8.8.8.8","cloudflare-dns.com"})
                {
                    try {using var response=await client.GetAsync("https://"+host+"/dns-query?dns=EjQBAAABAAAAAAAAB2V4YW1wbGUDY29tAAABAAE");preflight.Add(new {host,status=(int)response.StatusCode,bytes=(await response.Content.ReadAsByteArrayAsync()).Length});}
                    catch(Exception e){preflight.Add(new {host,error=e.GetType().Name});}
                }
                await File.WriteAllTextAsync(Path.Combine(directory,"dns-preflight-results.json"),JsonSerializer.Serialize(preflight));
            }
            using var dns=new WindowsDnsManager(logger);
            var tunnelEngine = new SingBoxEngine(logger);
            using var verifier = new HttpConnectivityVerifier(logger, tunnelEngine);
            using var firewall = new WindowsKillSwitch(logger, () => tunnelEngine.ActiveTunAdapterId);
            await using var manager=new ConnectionManager(tunnelEngine,new Proxy(),verifier,logger,dns:dns,killSwitch:firewall);
            manager.UseTunnelPrograms(new[]{AppPaths.CoreExecutable,AppPaths.XrayExecutable,AppPaths.DnsttClientExecutable});
            manager.UpdateSettings(settings with {Mode=TunnelMode.Tun,ExclusiveConnection=false,KillSwitch=true,AutoReconnect=false,
                SocksPort=21808,HttpPort=21809});
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(90));
            bool connected=false;string? error=null;
            try { connected=await manager.ConnectAsync(server,timeout.Token);error=manager.Snapshot.Error?.Code.ToString(); }
            catch(Exception e) {error=e.GetType().Name;}
            finally { await manager.DisconnectAsync(default); }
            results.Add(new { core=CoreSelector.SelectFor(server,settings.ToVpnOptions()).ToString(),connected,error,dnsBackupCleared=!dns.HasOrphanedBackup,firewallBackupCleared=!firewall.HasOrphanedBackup });
            await File.WriteAllTextAsync(resultPath,JsonSerializer.Serialize(results));
        }
    }
    private sealed class Proxy:ISystemProxyManager
    {
        public bool HasOrphanedBackup=>false;
        public Task ApplyAsync(int port,IReadOnlyList<string> bypass,CancellationToken token)=>Task.CompletedTask;
        public Task RestoreAsync(CancellationToken token)=>Task.CompletedTask;
    }
    private sealed class Logger(string directory):IAppLogger
    {
        private readonly object gate=new();
        public void Log(LogLevel level,string message,Exception? exception=null) {lock(gate)File.AppendAllText(Path.Combine(directory,"private.log"),level+" "+message+" "+exception?.ToString()+Environment.NewLine);}
    }
}
