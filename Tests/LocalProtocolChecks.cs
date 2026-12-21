using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nexora.Core.Abstractions;
using Nexora.App.Localization;
using Nexora.App.ViewModels;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Vpn;

/// <summary>Real protocol handshakes and traffic through loopback servers; no Windows network changes.</summary>
internal static class LocalProtocolChecks
{
    internal static async Task Run(Action<bool, string> check)
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(150));
        var origin = new TcpListener(IPAddress.Loopback, 0);
        origin.Start();
        int originPort = ((IPEndPoint)origin.LocalEndpoint).Port;
        Task originLoop = Task.Run(async () => {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    using var connection = await origin.AcceptTcpClientAsync(stop.Token);
                    using var stream = connection.GetStream();
                    byte[] request = new byte[8192];
                    await stream.ReadAsync(request, stop.Token);
                    const string proof = "nexora-protocol-proof";
                    byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: " + proof.Length + "\r\nConnection: close\r\n\r\n" + proof);
                    await stream.WriteAsync(response, stop.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (SocketException) when (stop.IsCancellationRequested) { }
        });
        string certFile = Path.Combine(AppPaths.DataDirectory, "local-test-cert.pem"), keyFile = Path.Combine(AppPaths.DataDirectory, "local-test-key.pem");
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(1));
        await File.WriteAllTextAsync(certFile, cert.ExportCertificatePem());
        await File.WriteAllTextAsync(keyFile, rsa.ExportPkcs8PrivateKeyPem());
        int tlsPort = FreePort();
        var generate = new ProcessStartInfo(AppPaths.CoreExecutable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        generate.ArgumentList.Add("generate"); generate.ArgumentList.Add("reality-keypair");
        using var keygen = Process.Start(generate)!;
        string keys = await keygen.StandardOutput.ReadToEndAsync(); await keygen.WaitForExitAsync();
        string privateKey = keys.Split('\n').First(l => l.StartsWith("PrivateKey:")).Split(':')[1].Trim();
        string publicKey = keys.Split('\n').First(l => l.StartsWith("PublicKey:")).Split(':')[1].Trim();
        try
        {
            foreach (string protocol in new[] { "trojan", "vmess", "vless", "hysteria2", "tuic", "vless-reality" })
            {
                bool usesQuic = protocol is "hysteria2" or "tuic";
                int serverPort = usesQuic ? FreeUdpPort() : FreePort();
                const string uuid = "22222222-2222-4222-8222-222222222222";
                JsonNode users = protocol is "trojan" or "hysteria2"
                    ? new JsonArray(new JsonObject { ["password"] = "SyntheticMiXeD+Password" })
                    : new JsonArray(new JsonObject { ["uuid"] = uuid, ["password"] = "SyntheticMiXeD+Password" });
                var inbound = new JsonObject { ["listen"] = "127.0.0.1", ["listen_port"] = serverPort, ["type"] = protocol == "vless-reality" ? "vless" : protocol,
                    ["users"] = users,
                    ["tls"] = new JsonObject { ["enabled"] = true, ["certificate_path"] = certFile, ["key_path"] = keyFile } };
                if (protocol != "tuic" && protocol != "hysteria2" && protocol != "trojan") users[0]!.AsObject().Remove("password");
                if (protocol is "tuic" or "hysteria2") inbound["tls"]!["alpn"] = new JsonArray("h3");
                if (protocol == "vless-reality") {
                    users[0]!.AsObject().Remove("password");
                    inbound["tls"] = new JsonObject { ["enabled"] = true, ["server_name"] = "localhost",
                        ["reality"] = new JsonObject { ["enabled"] = true, ["private_key"] = privateKey,
                            ["short_id"] = new JsonArray("abcd1234"),
                            ["handshake"] = new JsonObject { ["server"] = "127.0.0.1", ["server_port"] = tlsPort } } };
                }
                var serverConfig = new JsonObject { ["log"] = new JsonObject { ["level"] = "debug" },
                    ["inbounds"] = new JsonArray(inbound),
                    ["route"] = new JsonObject { ["rules"] = new JsonArray(new JsonObject { ["action"] = "route-options", ["override_address"] = "127.0.0.1", ["override_port"] = originPort }) },
                    ["outbounds"] = new JsonArray(new JsonObject { ["type"] = "direct" }) };
                if (protocol == "vless-reality") serverConfig["inbounds"]!.AsArray().Add(new JsonObject {
                    ["type"] = "http", ["listen"] = "127.0.0.1", ["listen_port"] = tlsPort,
                    ["tls"] = new JsonObject { ["enabled"] = true, ["certificate_path"] = certFile, ["key_path"] = keyFile,
                        ["alpn"] = new JsonArray("h2", "http/1.1") }
                });
                string file = Path.Combine(AppPaths.DataDirectory, "local-" + protocol + "-server.json");
                await File.WriteAllTextAsync(file, serverConfig.ToJsonString());
                var start = new ProcessStartInfo(AppPaths.CoreExecutable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
                start.ArgumentList.Add("run"); start.ArgumentList.Add("-c"); start.ArgumentList.Add(file);
                using var serverProcess = Process.Start(start)!;
                Task<string> serverErrors = serverProcess.StandardError.ReadToEndAsync();
                Task<string> serverOutput = serverProcess.StandardOutput.ReadToEndAsync();
                try
                {
                    if (usesQuic)
                    {
                        await WaitUdpPortAsync(serverPort, serverProcess, stop.Token);
                        check(!serverProcess.HasExited, "Local QUIC server starts: " + protocol);
                    }
                    else await WaitPort(serverPort, serverProcess, stop.Token);
                    string link = protocol switch {
                        "hysteria2" => $"hysteria2://SyntheticMiXeD%2BPassword@127.0.0.1:{serverPort}?sni=localhost&insecure=1&alpn=h3#local-hys2",
                        "tuic" => $"tuic://{uuid}:SyntheticMiXeD%2BPassword@127.0.0.1:{serverPort}?sni=localhost&insecure=1&alpn=h3#local-tuic",
                        "trojan" => $"trojan://SyntheticMiXeD%2BPassword@127.0.0.1:{serverPort}?sni=localhost&allowInsecure=1#local-trojan",
                        "vless-reality" => $"vless://{uuid}@127.0.0.1:{serverPort}?security=reality&type=tcp&sni=localhost&fp=chrome&pbk={publicKey}&sid=abcd1234#local-reality",
                        "vless" => $"vless://{uuid}@127.0.0.1:{serverPort}?security=tls&type=tcp&sni=localhost&fp=unsafe&allowInsecure=1#local-vless",
                        _ => "vmess://" + Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { v="2",ps="local-vmess",add="127.0.0.1",port=serverPort,id=uuid,aid=0,net="tcp",tls="tls",sni="localhost" }))) };
                    check(ShareLinkParser.TryParse(link, out var target, out _), "Local fixture parses: " + protocol);
                    Strings.Use(AppLanguage.English);
                    foreach (bool translate in new[] { false, true })
                    foreach (bool useXray in protocol is "tuic" or "hysteria2" ? new[] { false } : new[] { false, true })
                    {
                        var options = new VpnOptions { Mode = TunnelMode.SystemProxy, SocksPort = FreePort(), HttpPort = FreePort(), StatsPort = FreePort(),
                            AllowInsecure = protocol == "vmess" && !useXray, FragmentTls = useXray, StartupTimeout = TimeSpan.FromSeconds(6),
                            ResolvedServerAddress = "127.0.0.1" };
                        var transport = new Dictionary<string,string>(target!.Transport, StringComparer.OrdinalIgnoreCase);
                        if (useXray) { transport.Remove("allowInsecure"); transport["pcs"] = cert.GetCertHashString(HashAlgorithmName.SHA256); }
                        ServerRowViewModel.Translate = translate;
                        var row = new ServerRowViewModel(target with { Name = "آلمان جدید" });
                        row.RefreshLanguage();
                        check(row.Server.Host == target.Host && row.Server.Credential == target.Credential && row.Server.Transport == target.Transport,
                            "English translation " + translate + " preserves connection fields: " + protocol);
                        // Exercise actual Windows DNS for a named proxy endpoint as well as an explicit address override.
                        bool useDomain = protocol == "trojan" && !translate;
                        if (useDomain) options = options with { ResolvedServerAddress = "" };
                        var clientTarget = row.Server with { Transport = transport,
                            Host = useDomain ? "localhost" : "pre-resolved.example.invalid" };
                        await using var engine = new SingBoxEngine(new Logger());
                        await engine.StartAsync(clientTarget, options, stop.Token);
                        using var http = new HttpClient(new HttpClientHandler { UseProxy = true, Proxy = new WebProxy("http://127.0.0.1:" + options.HttpPort), AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(8) };
                        string body = await http.GetStringAsync("http://93.184.216.34/nexora-local-proof", stop.Token);
                        check(body == "nexora-protocol-proof", "Real " + protocol + " TLS handshake and HTTP traffic pass via " + Nexora.Core.Vpn.CoreSelector.SelectFor(clientTarget, options).ToString() + " in English, translation=" + translate + " using loopback servers");
                        await engine.StopAsync(default);
                    }
                }
                finally
                {
                    if (!serverProcess.HasExited) serverProcess.Kill(entireProcessTree: true);
                    await serverProcess.WaitForExitAsync();
                    await Task.WhenAll(serverErrors, serverOutput);
                    await File.WriteAllTextAsync(Path.Combine(AppPaths.DataDirectory, "local-" + protocol + "-server.log"), await serverErrors + await serverOutput);
                }
            }
        }
        finally { stop.Cancel(); origin.Stop(); await originLoop; }
    }

    internal static int FreePort() { var socket = new TcpListener(IPAddress.Loopback, 0); socket.Start(); int port = ((IPEndPoint)socket.LocalEndpoint).Port; socket.Stop(); return port; }
    private static int FreeUdpPort()
    {
        using var socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)socket.Client.LocalEndPoint!).Port;
    }

    private static async Task WaitUdpPortAsync(int port, Process process, CancellationToken token)
    {
        var address = new IPEndPoint(IPAddress.Loopback, port);
        var properties = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties();
        for (int attempt = 0; attempt < 50; attempt++)
        {
            token.ThrowIfCancellationRequested();
            if (process.HasExited) throw new InvalidOperationException("The local QUIC server exited before binding UDP.");
            if (properties.GetActiveUdpListeners().Contains(address)) return;
            await Task.Delay(100, token);
        }
        throw new TimeoutException("The local QUIC server did not bind its UDP port.");
    }

    private static async Task WaitPort(int port, Process process, CancellationToken ct)
    {
        for (int i = 0; i < 40; i++)
        {
            if (process.HasExited) throw new Exception("Local protocol server failed to start.");
            try { using var client = new TcpClient(); await client.ConnectAsync(IPAddress.Loopback, port, ct); return; }
            catch (SocketException) { await Task.Delay(50, ct); }
        }
        throw new TimeoutException("Local protocol server was not ready.");
    }
    private sealed class Logger : IAppLogger
    {
        private static readonly object Gate = new();
        public void Log(LogLevel level, string message, Exception? exception = null)
        {
            lock (Gate) File.AppendAllText(Path.Combine(AppPaths.DataDirectory, "local-client.log"), level + " " + message + "\n");
        }
    }
}
