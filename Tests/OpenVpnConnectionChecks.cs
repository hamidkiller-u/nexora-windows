using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Vpn;

internal static class OpenVpnConnectionChecks
{
    internal static async Task Run(string directory)
    {
        Directory.CreateDirectory(directory); Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",Path.GetFullPath(directory));
        string result=Path.Combine(directory,"result.txt");
        try { await Check(directory); await File.WriteAllTextAsync(result,"PASS OpenVPN TLS authentication, TAP initialization and encrypted IP packet transfer through the real Nexora engine"); }
        catch(Exception ex) { await File.WriteAllTextAsync(result,"FAIL "+ex); throw; }
    }
    private static async Task Check(string directory)
    {
        if (!Nexora.Dependencies.OpenVpnPrerequisite.IsReady) throw new Exception("OpenVPN client/driver missing");
        using var rsa=RSA.Create(2048);
        var request=new CertificateRequest("CN=nexora-openvpn-test",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        using var cert=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddHours(1));
        string pem=cert.ExportCertificatePem(), key=rsa.ExportPkcs8PrivateKeyPem();
        string certPath=Path.Combine(directory,"server.pem"), keyPath=Path.Combine(directory,"server.key");
        await File.WriteAllTextAsync(certPath,pem); await File.WriteAllTextAsync(keyPath,key);
        string pin=Convert.ToHexString(cert.GetCertHash(HashAlgorithmName.SHA256));
        pin=string.Join(":",Enumerable.Range(0,pin.Length/2).Select(i=>pin.Substring(i*2,2)));
        int port=LocalProtocolChecks.FreePort();
        string serverConfig=Path.Combine(directory,"server.ovpn");
        string serverLog=Path.Combine(directory,"server.log");
        await File.WriteAllTextAsync(serverConfig,"dev null\nproto tcp-server\nlocal 127.0.0.1\nport "+port+
            "\ntls-server\nifconfig 10.253.231.1 10.253.231.2\ndh none\ncert \""+certPath.Replace("\\","/")+"\"\nkey \""+keyPath.Replace("\\","/")+"\"\npeer-fingerprint "+pin+
            "\ndata-ciphers AES-256-GCM\nverb 7\ndisable-dco\n");
        var start=new ProcessStartInfo(AppPaths.OpenVpnExecutable) {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        start.ArgumentList.Add("--config");start.ArgumentList.Add(serverConfig);
        using var server=Process.Start(start)!;
        var output=server.StandardOutput.ReadToEndAsync();var errors=server.StandardError.ReadToEndAsync();
        try {
            await Task.Delay(700);if(server.HasExited)throw new Exception("Server exited: "+await output+await errors);
            string client="client\ndev tun\nproto tcp-client\nremote 127.0.0.1 "+port+"\nnobind\nifconfig 10.253.231.2 10.253.231.1\nroute-nopull\nroute 198.18.23.1 255.255.255.255 10.253.231.1\npeer-fingerprint "+pin+
                "\ndata-ciphers AES-256-GCM\nverb 4\n<cert>\n"+pem+"\n</cert>\n<key>\n"+key+"\n</key>\n";
            if(!OpenVpnProfileParser.TryParse(client,out var target,out var error))throw new Exception(error);
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(65));
            await using var engine=new SingBoxEngine(new Logger(directory));
            await engine.StartAsync(target!,new VpnOptions {Mode=TunnelMode.Tun,StartupTimeout=TimeSpan.FromSeconds(12),ExclusiveConnection=false},stop.Token);
            Console.WriteLine("PASS OpenVPN TLS authentication and TAP initialization through Nexora engine");
            using var udp=new UdpClient(new IPEndPoint(IPAddress.Parse("10.253.231.2"),0));
            byte[] payload=Encoding.ASCII.GetBytes("nexora-openvpn-packet-proof-"+new string('p',400));
            for(int i=0;i<3;i++) {await udp.SendAsync(payload,new IPEndPoint(IPAddress.Parse("198.18.23.1"),32001));await Task.Delay(150);}
            await engine.StopAsync(default);
            if (File.ReadAllText(Path.Combine(directory,"client.log")).Contains("management shutdown did not complete"))
                throw new Exception("OpenVPN did not stop cleanly through its protected management channel");
            if (Directory.EnumerateFiles(directory,"openvpn-*").Any())
                throw new Exception("OpenVPN session credentials or configuration were not removed");
            Console.WriteLine("PASS protected OpenVPN management shutdown and temporary credential cleanup");
            if(!server.HasExited)server.Kill();await server.WaitForExitAsync();
            string log=await output+await errors;await File.WriteAllTextAsync(serverLog,log);
            if(!System.Text.RegularExpressions.Regex.IsMatch(log,@"P_DATA_V1 kid=0 DATA len=[4-9][0-9]{2}"))throw new Exception("No test-sized encrypted data packet appeared in server log");
            Console.WriteLine("PASS OpenVPN server receives test-sized encrypted IP packets sent through the tunnel");
        }
        finally {if(!server.HasExited)server.Kill();await server.WaitForExitAsync();await File.WriteAllTextAsync(serverLog,await output+await errors);}
    }
    private sealed class Logger(string directory):IAppLogger { public void Log(LogLevel level,string message,Exception? exception=null) {lock(directory)File.AppendAllText(Path.Combine(directory,"client.log"),message+Environment.NewLine);} }
}
