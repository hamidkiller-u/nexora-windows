using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using Nexora.Infrastructure.Network;
using Nexora.Core.Connection;
using System.Text;
using System.Text.Json.Nodes;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Vpn;

internal static class WireGuardTrafficChecks
{
    internal static async Task Run(Action<bool,string> check, bool tun = false)
    {
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(tun ? 100 : 25));
        string loopback=NetworkInterface.GetAllNetworkInterfaces().Single(n=>n.NetworkInterfaceType==NetworkInterfaceType.Loopback).Name;
        async Task<(string Private,string Public)> Keys()
        {
            using var p=Process.Start(new ProcessStartInfo(AppPaths.CoreExecutable) {ArgumentList={"generate","wg-keypair"},UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})!;
            string output=await p.StandardOutput.ReadToEndAsync();await p.WaitForExitAsync(stop.Token);
            string Read(string key)=>output.Split('\n').First(x=>x.StartsWith(key+":")).Split(':',2)[1].Trim();
            return (Read("PrivateKey"),Read("PublicKey"));
        }
        var serverKeys=await Keys();var clientKeys=await Keys();
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        int originPort=((IPEndPoint)listener.LocalEndpoint).Port;
        var proofUrl = new Uri($"http://93.184.216.34:{originPort}/wireguard-proof");
        var origin=Task.Run(async()=>{
            using var c=await listener.AcceptTcpClientAsync(stop.Token);using var stream=c.GetStream();
            byte[] b=new byte[8192];await stream.ReadAsync(b,stop.Token);
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 15\r\nConnection: close\r\n\r\nwireguard-proof"),stop.Token);
        });
        int port=LocalProtocolChecks.FreePort();
        var config=new JsonObject {
            ["log"]=new JsonObject{["level"]="debug"},
            ["endpoints"]=new JsonArray(new JsonObject{
                ["type"]="wireguard",["tag"]="wg-server",["bind_interface"]=loopback,["listen_port"]=port,["address"]=new JsonArray("93.184.216.34/32"),
                ["private_key"]=serverKeys.Private,["peers"]=new JsonArray(new JsonObject{["public_key"]=clientKeys.Public,["allowed_ips"]=new JsonArray("10.77.0.2/32")})}),
            ["outbounds"]=new JsonArray(new JsonObject{["type"]="direct",["tag"]="direct"},
                new JsonObject{["type"]="block",["tag"]="block"}),
            ["route"]=new JsonObject
            {
                ["rules"]=new JsonArray(new JsonObject
                {
                    ["ip_cidr"]=new JsonArray("127.0.0.1/32", "93.184.216.34/32"),
                    ["port"]=new JsonArray(originPort),
                    ["action"]="route",
                    ["override_address"]="127.0.0.1",
                    ["override_port"]=originPort,
                    ["outbound"]="direct"
                }),
                ["final"]="block"
            }
        };
        string file=Path.Combine(AppPaths.DataDirectory,"wireguard-server.json");await File.WriteAllTextAsync(file,config.ToJsonString());
        using var server=Process.Start(new ProcessStartInfo(AppPaths.CoreExecutable){ArgumentList={"run","-c",file},UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})!;
        var stderr=server.StandardError.ReadToEndAsync();var stdout=server.StandardOutput.ReadToEndAsync();
        try
        {
            await Task.Delay(400,stop.Token);check(!server.HasExited,"Local WireGuard endpoint starts with the bundled core");
            string profile = $"[Interface]\nPrivateKey = {clientKeys.Private}\nAddress = 10.77.0.2/32\n" +
                $"DNS = 10.77.0.1\n[Peer]\nPublicKey = {serverKeys.Public}\nEndpoint = 127.0.0.1:{port}\n" +
                "AllowedIPs = 0.0.0.0/0\nPersistentKeepalive = 1";
            check(Nexora.Core.Parsing.WireGuardConf.TryBuildLink(profile, out string link), "Native WireGuard profile imports in Nexora");
            check(Nexora.Core.Parsing.ShareLinkParser.TryParse(link, out var imported, out _),
                "Imported WireGuard profile retains a usable endpoint and peer");
            var target = imported!;
            var dnsConfig = JsonNode.Parse(Nexora.Core.Vpn.SingBoxConfigBuilder.Build(target,
                VpnOptions.Default with { Mode = TunnelMode.Tun }))!["dns"]!["servers"]![0];
            check(dnsConfig!["server"]!.GetValue<string>() == "10.77.0.1" &&
                dnsConfig["type"]!.GetValue<string>() == "udp",
                "Whole-system WireGuard uses the DNS address supplied by the profile");
            var options=new VpnOptions{LoopbackInterface=loopback,SocksPort=LocalProtocolChecks.FreePort(),HttpPort=LocalProtocolChecks.FreePort(),StatsPort=LocalProtocolChecks.FreePort()};
            var logger = new Logger(tun);
            await using var engine=new SingBoxEngine(logger,Path.Combine(AppPaths.DataDirectory,"wireguard-client.json"));
            ConnectionManager? manager = null;
            if (tun)
            {
                using var dns = new WindowsDnsManager(new Logger());
                using var firewall = new WindowsKillSwitch(new Logger(), () => engine.ActiveTunAdapterId);
                manager = new ConnectionManager(engine,new Proxy(),new ProofVerifier(proofUrl, logger),logger,dns:dns,killSwitch:firewall);
                manager.UseTunnelPrograms(new[]{AppPaths.CoreExecutable});
                manager.UpdateSettings(AppSettings.Default with {Mode=TunnelMode.Tun,AutoReconnect=false,ExclusiveConnection=false,KillSwitch=true,SocksPort=options.SocksPort,HttpPort=options.HttpPort});
                try
                {
                    bool connected = await manager.ConnectAsync(target, stop.Token);
                    if (!connected) Console.WriteLine($"TUN connection result: {manager.Snapshot.Error?.Code} {manager.Snapshot.Error?.Diagnostic}");
                    check(connected,"Whole-system WireGuard verifies HTTP traffic with the real DNS manager and kill switch enabled");
                }
                finally
                {
                    await manager.DisconnectAsync(default);
                    check(!dns.HasOrphanedBackup && !firewall.HasOrphanedBackup,"WireGuard TUN disconnect restores DNS and firewall and removes recovery backups");
                    await manager.DisposeAsync();
                }
                return;
            }
            await engine.StartAsync(target,options,stop.Token);
            using var http=new HttpClient(new HttpClientHandler{UseProxy=true,Proxy=new WebProxy("http://127.0.0.1:"+options.HttpPort)}){Timeout=TimeSpan.FromSeconds(10)};
            string body=await http.GetStringAsync(proofUrl, stop.Token);
            check(body=="wireguard-proof","Real WireGuard handshake and HTTP packets cross both bundled endpoints");
            await engine.StopAsync(default);await origin;
        }
        finally
        {
            stop.Cancel();listener.Stop();if(!server.HasExited)server.Kill(true);await server.WaitForExitAsync();
            await File.WriteAllTextAsync(Path.Combine(AppPaths.DataDirectory,"wireguard-server.log"),await stderr+await stdout);
        }
    }
    internal static async Task RunProxyGuard(Action<bool, string> check)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        async Task<bool> DirectConnectAsync(IPAddress address)
        {
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
            attempt.CancelAfter(TimeSpan.FromSeconds(2));
            using var client = new TcpClient(address.AddressFamily);
            try
            {
                await client.ConnectAsync(address, 443, attempt.Token);
                return true;
            }
            catch (Exception error) when (error is SocketException or OperationCanceledException)
            {
                return false;
            }
        }

        IPAddress? reachable = null;
        foreach (var address in new[] { "1.1.1.1", "8.8.8.8", "9.9.9.9" }.Select(IPAddress.Parse))
        {
            if (!await DirectConnectAsync(address)) continue;
            reachable = address;
            break;
        }
        check(reachable != null, "A direct TCP connection is reachable before testing the real kill switch");

        using var firewall = new WindowsKillSwitch(new Logger());
        try
        {
            await firewall.EngageAsync(new[] { AppPaths.CoreExecutable }, TunnelMode.SystemProxy, timeout.Token);
            check(!await DirectConnectAsync(reachable!), "The real proxy kill switch blocks a previously reachable direct route");
            await Run(check);
        }
        finally { await firewall.ReleaseAsync(CancellationToken.None); }
        check(await DirectConnectAsync(reachable!), "Releasing the real proxy kill switch restores the direct route");
    }

    private sealed class Proxy:ISystemProxyManager
    {
        public bool HasOrphanedBackup=>false;
        public Task ApplyAsync(int port,IReadOnlyList<string> bypass,CancellationToken token)=>Task.CompletedTask;
        public Task RestoreAsync(CancellationToken token)=>Task.CompletedTask;
    }
    private sealed class ProofVerifier(Uri proofUrl, IAppLogger logger):IConnectivityVerifier
    {
        public async Task<TimeSpan?> VerifyAsync(int port,CancellationToken token)
        {
            using var http=new HttpClient(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromSeconds(8)};
            var clock=Stopwatch.StartNew();
            try { return await http.GetStringAsync(proofUrl, token)=="wireguard-proof" ? clock.Elapsed : null; }
            catch (Exception exception) when (exception is HttpRequestException || exception is TaskCanceledException && !token.IsCancellationRequested)
            {
                logger.Log(LogLevel.Debug, "Local WireGuard proof did not complete.", exception);
                return null;
            }
        }
    }
    private sealed class Logger(bool verbose = false) : IAppLogger
    {
        public void Log(LogLevel level, string message, Exception? exception = null)
        {
            if (verbose) Console.WriteLine($"{level} {message} {exception?.Message} {exception?.InnerException?.Message}");
        }
    }
}
