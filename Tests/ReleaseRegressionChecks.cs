using System.Net;
using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Core.Vpn;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Network;

internal static class ReleaseRegressionChecks
{
    const string Id = "22222222-2222-4222-8222-222222222222";
    public static async Task Run(Action<bool,string> check)
    {
        check(typeof(DashboardViewModel).GetProperty("SyncFromMobileCommand") != null, "QR transfer has a bindable command");
        var updateFeed = new UpdateManifest
        {
            Version = "0.9.4.0", Mandatory = true,
            UrlX64 = "https://example.invalid/app-x64.exe", Sha256X64 = new string('A', 64), SizeX64 = 1024,
            UrlX86 = "https://example.invalid/app-x86.exe", Sha256X86 = new string('B', 64), SizeX86 = 2048
        };
        check(updateFeed.ForArchitecture(true).Url == updateFeed.UrlX64 && updateFeed.ForArchitecture(true).Size == 1024,
            "64-bit updates select the matching installer and checksum");
        check(updateFeed.ForArchitecture(false).Url == updateFeed.UrlX86 && updateFeed.ForArchitecture(false).Size == 2048,
            "32-bit updates select the matching installer and checksum");
        check(updateFeed.Mandatory && updateFeed.ForArchitecture(false).Mandatory,
            "Mandatory update policy applies to both Windows architectures");
        var json = SubscriptionParser.Parse("""
        {"outbounds":[{"type":"vless","server":"example.invalid","server_port":443,"uuid":"22222222-2222-4222-8222-222222222222","tls":{"enabled":true,"server_name":"tls.example.invalid","utls":{"enabled":true,"fingerprint":"chrome"}},"transport":{"type":"ws","path":"/ws","headers":{"Host":"cdn.example.invalid"}}}]}
        """);
        check(json.Servers.Count == 1 && json.Failures.Count == 0, "Structured import does not report each JSON line as a failed share link");
        var imported = json.Servers.Single();
        check(imported.Transport["security"] == "tls" && imported.Transport["type"] == "ws", "Nested sing-box TLS and WebSocket are preserved");
        check(imported.Transport["sni"] == "tls.example.invalid" && imported.Transport["host"] == "cdn.example.invalid" && imported.Transport["path"] == "/ws", "WebSocket host, path and SNI survive import");
        var yaml = SubscriptionParser.Parse("""
        proxies:
          - name: "US (v1.3) نیم‌بها"
            type: vless
            server: example.invalid
            port: 443
            uuid: 22222222-2222-4222-8222-222222222222
            network: tcp
            tls: true
            flow: xtls-rprx-vision
            reality-opts: {public-key: test-public-key, short-id: abcd}
            alpn:
              - h2
              - http/1.1
        """);
        check(yaml.Servers.Count == 1 && yaml.Failures.Count == 0, "Clash YAML with nested sequences is read as one server");
        var reality = yaml.Servers.Single();
        check(reality.Transport["security"] == "reality" && reality.Transport["pbk"] == "test-public-key" && reality.Transport["sid"] == "abcd", "Reality public key and short ID use canonical link keys");
        check(reality.Transport["alpn"] == "h2,http/1.1", "Nested ALPN does not truncate the proxy entry");
        var singbox = JsonNode.Parse(SingBoxConfigBuilder.Build(reality, new VpnOptions()))!;
        var outbound = singbox["outbounds"]!.AsArray().First(n => (string?)n!["tag"] == "proxy")!;
        check((string?)outbound["flow"] == "xtls-rprx-vision" && (bool?)outbound["tls"]?["reality"]?["enabled"] == true, "Reality + Vision retains flow in the generated sing-box outbound");
        Strings.Use(AppLanguage.English);
        var row = new ServerRowViewModel(reality);
        check(row.CountryCode == "us" && row.FlagUri != null && row.IsLocation, "A US country with a version suffix retains its flag");
        check(row.Name.Contains("1.3"), "Provider version numbers are preserved when localising names");
        check(!Countries.LocaliseQualifier("نیم‌بها").Contains("نیم"), "Known Persian traffic labels can be localised to English");
        Strings.Use(AppLanguage.Persian);
        check(Countries.LocaliseQualifier("NimBaha 1.3").Contains("نیم بها") && Countries.LocaliseQualifier("NimBaha 1.3").Contains("1.3"), "NimBaha is localised without changing version numbers");
        check(Countries.Resolve(null, "de") == "de" && Countries.Resolve(null, "Germany") == "de" && Countries.Resolve(null, "Deutschland") == "de",
            "German country names and a lower-case de label resolve to Germany");
        var germanRow = new ServerRowViewModel(new VpnServer { Id = "germany-label", Name = "de nim baha 1.2", Host = "example.invalid", Port = 443, Protocol = VpnProtocol.VLess });
        check(germanRow.Name == "آلمان نیم بها 1.2" && germanRow.FlagUri?.EndsWith("/de.png", StringComparison.Ordinal) == true,
            "Lower-case de is translated with its half-price label and version intact");
        Strings.Use(AppLanguage.English);
        row.ApplyConnection(new ConnectionSnapshot { Server = reality, State = ConnectionState.Connecting });
        check(row.IsConnectionPending && !row.IsActiveConnection, "A connecting row is distinct from an established session");
        row.ApplyConnection(new ConnectionSnapshot { Server = reality, State = ConnectionState.Connected });
        check(row.IsActiveConnection && !row.IsConnectionPending, "A connected row keeps its own status independent of selection");
        row.ApplyConnection(ConnectionSnapshot.Disconnected);
        check(!row.HasConnectionStatus, "Disconnect clears the row status");
        var fragmentOptions = new VpnOptions { FragmentTls = true };
        check(CoreSelector.SelectFor(imported, fragmentOptions) == VpnCoreKind.Xray, "Enabling TLS fragmentation chooses Xray");
        var fragment = JsonNode.Parse(XrayConfigBuilder.Build(imported, fragmentOptions))!;
        check((string?)fragment["outbounds"]![0]!["streamSettings"]!["sockopt"]!["dialerProxy"] == "fragment" && fragment["outbounds"]!.AsArray().Any(n => (string?)n!["tag"] == "fragment"), "TLS fragmentation is wired to an actual outbound");
        check(ShareLinkParser.TryParse("trojan://test@example.invalid:443?type=xhttp&security=tls", out var trojan, out _)
            && CoreSelector.SelectFor(trojan!) == VpnCoreKind.Xray, "Trojan XHTTP selects the core implementing its transport");
        check(JsonNode.Parse(XrayConfigBuilder.Build(trojan!, new VpnOptions()))!["outbounds"]![0]!["protocol"]!.GetValue<string>() == "trojan", "Trojan XHTTP has a Trojan outbound");
        check(ShareLinkParser.TryParse("openconnect://user:pass@example.invalid:443", out var oc, out _) && oc!.Protocol == VpnProtocol.Cisco && ClientConfigExporter.RequiresExternalClient(oc), "OpenConnect imports honestly as an external-client configuration");
        const string dnsttLink = "dnstt://t.example.invalid?pubkey=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa&resolver=https%3A%2F%2Fcloudflare-dns.com%2Fdns-query&service=ssh&ssh_user=tester&ssh_password=sample-pass#DNSTT";
        check(ShareLinkParser.TryParse(dnsttLink, out var dnstt, out _) && dnstt!.Protocol == VpnProtocol.Dnstt, "DNSTT share links parse with a tunnel domain and pinned public key");
        check(SubscriptionSource.Classify(dnsttLink) == SubscriptionKind.Manual, "A DNSTT link is classified as a configuration, not a subscription URL");
        check(ShareLinkParser.TryParse(ShareLinkBuilder.Build(dnstt!), out var dnsttRoundTrip, out _) && dnsttRoundTrip!.Transport["ssh_password"] == "sample-pass", "DNSTT settings survive share-link round trips");
        check(DnsttTunnelOptions.TryRead(dnstt!, out var dnsttOptions, out _) && dnsttOptions!.ResolverUrl.StartsWith("https://", StringComparison.Ordinal), "DNSTT accepts a free DNS-over-HTTPS resolver");
        var dnsttSsh = dnsttOptions!.CreateUpstreamServer(dnstt!, 23456);
        var dnsttSshJson = JsonNode.Parse(SingBoxConfigBuilder.Build(dnsttSsh, new VpnOptions()))!;
        var dnsttSshOutbound = dnsttSshJson["outbounds"]!.AsArray().First(n => (string?)n!["tag"] == "proxy")!;
        check((string?)dnsttSshOutbound["type"] == "ssh" && (int?)dnsttSshOutbound["server_port"] == 23456, "DNSTT chains its local TCP stream into the sing-box SSH outbound");
        var dnsttSocksTransport = dnstt!.Transport.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        dnsttSocksTransport["service"] = "socks5";
        dnsttSocksTransport["socks_user"] = "proxy-user";
        dnsttSocksTransport["socks_password"] = "proxy-pass";
        var dnsttSocks = dnstt with { Transport = dnsttSocksTransport };
        check(DnsttTunnelOptions.TryRead(dnsttSocks, out var dnsttSocksOptions, out _) && dnsttSocksOptions!.CreateUpstreamServer(dnsttSocks, 23457).Protocol == VpnProtocol.Socks5, "DNSTT can bridge to an existing SOCKS5 service");
        var dnsttSocksJson = JsonNode.Parse(SingBoxConfigBuilder.Build(dnsttSocksOptions.CreateUpstreamServer(dnsttSocks, 23457), new VpnOptions()))!;
        check((string?)dnsttSocksJson["outbounds"]!.AsArray().First(n => (string?)n!["tag"] == "proxy")!["type"] == "socks", "DNSTT SOCKS5 mode generates the correct upstream outbound");
        const string ovpnProfile = "client\ndev tun\nproto udp\nremote vpn.example.invalid 1194\nresolv-retry infinite\nremote-cert-tls server\n<ca>\nSYNTHETIC-CA\n</ca>\n";
        var ovpnExtracted = ConfigTextExtractor.Extract(ovpnProfile);
        VpnServer? ovpnImported = null;
        bool ovpnParsed = ovpnExtracted.Links.Count == 1 && ShareLinkParser.TryParse(ovpnExtracted.Links[0], out ovpnImported, out _) && ovpnImported!.Protocol == VpnProtocol.OpenVPN;
        check(ovpnParsed, "OpenVPN .ovpn profiles import as a preserved configuration");
        if (ovpnParsed) check(ClientConfigExporter.Build(ovpnImported!) == ovpnProfile.Trim(), "OpenVPN export retains the original profile directives and inline CA block");
        check(OpenVpnProfileParser.IsSafeForInAppConnection(ovpnProfile, out _) && !OpenVpnProfileParser.IsSafeForInAppConnection(ovpnProfile + "up run-me.cmd\n", out _) && !OpenVpnProfileParser.IsSafeForInAppConnection(ovpnProfile + "management 0.0.0.0 1234\n", out _), "OpenVPN in-app profile validation blocks command-execution directives and custom management endpoints");
        string validAuthenticatedProfile = ovpnProfile.Replace("<ca>", "auth-user-pass\n<ca>", StringComparison.Ordinal);
        check(OpenVpnProfileParser.TryPrepareRuntimeProfile(validAuthenticatedProfile, "alice:secret", "C:\\session\\auth.txt", "C:\\session\\management.txt", new string('b', 64), 23458, out var runtimeProfile, out var authFile, out _)
            && authFile == "alice" + Environment.NewLine + "secret" + Environment.NewLine && !runtimeProfile.Contains("alice:secret", StringComparison.Ordinal) && runtimeProfile.Contains("management 127.0.0.1 23458", StringComparison.Ordinal), "OpenVPN writes username/password separately and restricts its protected management socket to loopback");
        check(!OpenVpnProfileParser.TryPrepareRuntimeProfile(ovpnProfile + "ca relative-ca.pem\n", string.Empty, "C:\\session\\auth.txt", "C:\\session\\management.txt", new string('b', 64), 23458, out _, out _, out _), "OpenVPN refuses relative certificate file paths");
        await Cache(check);
        await Sync(check);
        await CoreConfigurations(check);
        await SelectionAndProxy(check);
        await PortableTransferChecks.Run(check);
        await LocalProtocolChecks.Run(check);
        await FastProxyChecks.Run(check);
        await SubscriptionInfoChecks.Run(check);
    }

    static async Task Sync(Action<bool,string> check)
    {
        string link = $"vless://{Id}@example.invalid:443?type=ws&security=tls#US%201.3";
        var outgoing = new MobileSyncImport(new[] {
            new MobileSyncEntry("https://sub.example.invalid/list", "Subscription", true),
            new MobileSyncEntry(link + "\nssh://test:test@example.invalid:22#US", "Personal", false)
        }, new MobileSyncFeatures(true, null, false, true, null));
        await using var server = MobileSyncServer.Start(export: outgoing, localOnly: true);
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(8) };
        string endpoint = "http://127.0.0.1:" + server.Port;
        string query = new Uri(server.SyncUrl).Query;
        check(server.LoopbackOnly && new Uri(server.SyncUrl).Scheme == "http", "Sync can be checked on loopback without exposing a LAN listener");
        using (var bad = await client.GetAsync(endpoint + "/api/v1/export?token=wrong"))
            check(bad.StatusCode == HttpStatusCode.Unauthorized, "Export rejects a missing or incorrect session token");
        using (var response = await client.GetAsync(endpoint + "/api/v1/status" + query))
        {
            var status = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
            check(response.IsSuccessStatusCode && (int?)status["version"] == 1 && (int?)status["maxBodyBytes"] == 16777216, "Sync advertises its actual version and size limit");
        }
        string payload;
        using (var response = await client.GetAsync(endpoint + "/api/v1/export" + query))
        {
            payload = await response.Content.ReadAsStringAsync();
            var export = JsonNode.Parse(payload)!;
            check(response.IsSuccessStatusCode && export["sources"]!.AsArray().Count == 2 && (bool?)export["features"]!["blockAds"] == true,
                "Export sends named source groups and portable feature settings");
        }
        using (var page = await client.GetAsync(endpoint + "/" + query))
            check(page.Content.Headers.ContentType?.MediaType == "text/html" && (await page.Content.ReadAsStringAsync()).Contains("api/v1/export"), "Phone browsers receive a page offering both transfer directions");
        using (var invalid = await client.PostAsync(endpoint + "/api/v1/import" + query, new StringContent("{\"version\":2}")))
            check(invalid.StatusCode == HttpStatusCode.BadRequest, "Import rejects an incompatible schema version");
        var received = new TaskCompletionSource<MobileSyncImport>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.PayloadReceived += (_, e) => received.TrySetResult(e.Import);
        using (var posted = await client.PostAsync(endpoint + "/api/v1/import" + query, new StringContent(payload, System.Text.Encoding.UTF8, "application/json")))
            check(posted.IsSuccessStatusCode, "The exported envelope can be imported by the same contract");
        var imported = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        check(imported.EntryCount == 2 && imported.Entries.Single(e => !e.IsSubscription).Value.Contains('\n') && imported.Features?.FragmentTls == true,
            "Round-trip sync preserves multi-link groups, sources and optional preferences");
        using var coordinator = new SettingsCoordinator(new MemoryStore());
        await coordinator.LoadAsync(default);
        var vm = new SubscriptionsViewModel(coordinator, new Logger());
        check(await vm.ImportSyncAsync(imported.Entries) == 3 && coordinator.Current.Subscriptions.Count == 2, "A transfer stores its two named groups with three entries atomically");
        check(await vm.ImportSyncAsync(imported.Entries) == 0 && coordinator.Current.Subscriptions.Count == 2, "Repeating a transfer does not duplicate subscriptions or configurations");
    }

    sealed class MemoryStore : ISettingsStore
    {
        AppSettings settings = AppSettings.Default;
        public Task<AppSettings> LoadAsync(CancellationToken ct) => Task.FromResult(settings);
        public Task SaveAsync(AppSettings value, CancellationToken ct) { settings = value; return Task.CompletedTask; }
    }

    internal static async Task CoreConfigurations(Action<bool,string> check)
    {
        var servers = new[] {
            ($"vless://{Id}@192.0.2.1:443?type=xhttp&security=tls&sni=example.invalid&mode=stream-up&extra=%7B%22xPaddingBytes%22%3A%22100-1000%22%2C%22xPaddingObfsMode%22%3Atrue%7D", true, false, "XHTTP"),
            ($"vless://{Id}@192.0.2.1:443?type=ws&security=tls&sni=example.invalid", true, true, "Fragment"),
            ("trojan://synthetic-password@192.0.2.1:443?type=xhttp&security=tls&sni=example.invalid", true, false, "Trojan-XHTTP"),
            ($"vless://{Id}@192.0.2.1:443?type=httpupgrade&security=tls&sni=example.invalid&path=%2F", true, false, "HTTPUpgrade"),
            ($"vless://{Id}@10.0.0.1:443?type=kcp&security=none&seed=synthetic&headerType=none", true, false, "KCP"),
            ("ssh://synthetic:synthetic@192.0.2.1:22", false, false, "SSH"),
            ("wireguard://" + Uri.EscapeDataString(Convert.ToBase64String(Enumerable.Range(1,32).Select(i=>(byte)i).ToArray())) + "@192.0.2.1:51820?publickey=" + Uri.EscapeDataString(Convert.ToBase64String(Enumerable.Range(33,32).Select(i=>(byte)i).ToArray())) + "&address=10.0.0.2%2F32", false, false, "WireGuard"),
            (ConfigTextExtractor.Extract(ImportProtocolAuditChecks.WireGuardProfile+"\n").Links.Single(), false, false, "WireGuardImportedProfile"),
            (ConfigTextExtractor.Extract(ImportProtocolAuditChecks.WireGuardProfile.Replace("MTU = 1280","MTU = 1280\nListenPort = 0")).Links.Single(), false, false, "WireGuardListenPort"),
            (AuditChecks.Samples().Split('\n').Single(s=>s.StartsWith("ss://")), false, false, "Shadowsocks"),
            (AuditChecks.Samples().Split('\n').Single(s=>s.StartsWith("hysteria2://")), false, false, "Hysteria2"),
            (AuditChecks.Samples().Split('\n').Single(s=>s.StartsWith("tuic://")), false, false, "TUIC")
        };
        foreach (var (link, xray, fragment, label) in servers)
        {
            check(ShareLinkParser.TryParse(link, out var server, out _), "Synthetic core fixture parses: " + label);
            var options = new VpnOptions { FragmentTls = fragment, Mode = TunnelMode.SystemProxy };
            string config = xray ? XrayConfigBuilder.Build(server!, options) : SingBoxConfigBuilder.Build(server!, options);
            string file = Path.Combine(AppPaths.DataDirectory, "validate-" + label + ".json");
            await File.WriteAllTextAsync(file, config);
            var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, xray ? "xray" : "singbox", xray ? "xray.exe" : "sing-box.exe")) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            if (xray) { start.ArgumentList.Add("run"); start.ArgumentList.Add("-test"); } else start.ArgumentList.Add("check");
            start.ArgumentList.Add("-c"); start.ArgumentList.Add(file);
            using var process = System.Diagnostics.Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            try { await process.WaitForExitAsync(deadline.Token); }
            catch { if (!process.HasExited) process.Kill(entireProcessTree: true); throw; }
            await Task.WhenAll(output, errors);
            check(process.ExitCode == 0, "Bundled core accepts generated config without connecting: " + label + (process.ExitCode == 0 ? "" : " (" + output.Result.Trim() + errors.Result.Trim() + ")"));
        }
    }

    static async Task SelectionAndProxy(Action<bool,string> check)
    {
        var proxy = new FakeProxy(); var verifier = new FakeVerifier(proxy); var engine = new FakeEngine();
        await using var manager = new ConnectionManager(engine, proxy, verifier, new Logger());
        manager.UpdateSettings(AppSettings.Default with { AutoReconnect = false, Mode = TunnelMode.SystemProxy });
        var a = new VpnServer { Id="ranked-a",Name="A",Host="192.0.2.1",Port=443,Protocol=VpnProtocol.Trojan,Credential="synthetic" };
        var b = a with { Id="ranked-b",Name="B",Host="192.0.2.2" };
        var health = new Dictionary<string, ServerHealth> {
            [a.Id] = new ServerHealth { ServerId=a.Id, Status=ServerHealthStatus.Healthy, LastCheckedUtc=DateTimeOffset.UtcNow, Latency=TimeSpan.FromMilliseconds(10), TrafficVerified=true, DownloadBytesPerSecond=800_000 },
            [b.Id] = new ServerHealth { ServerId=b.Id, Status=ServerHealthStatus.Healthy, LastCheckedUtc=DateTimeOffset.UtcNow, Latency=TimeSpan.FromMilliseconds(20), TrafficVerified=true, DownloadBytesPerSecond=400_000 }
        };
        check(await manager.ConnectToBestAsync(new[] {a,b}, id=>health.GetValueOrDefault(id),default), "Automatic selection tries the next measured candidate when the first local core fails");
        check(manager.Snapshot.Server?.Id == b.Id && engine.Started == 2, "Automatic selection settles on a candidate whose local core starts");
        check(proxy.Applied == 1, "A candidate whose core failed never redirects the system proxy");
        await manager.DisconnectAsync(default);
        check(!manager.IsChoosingBestServer && proxy.Restored > 0 && !engine.IsRunning, "Selection and disconnect leave no fake engine or active selection flag");
    }
    sealed class FakeProxy : ISystemProxyManager
    {
        public int Applied,Restored;
        public bool HasOrphanedBackup => false;
        public Task ApplyAsync(int port,IReadOnlyList<string> bypass,CancellationToken ct){Applied++;return Task.CompletedTask;}
        public Task RestoreAsync(CancellationToken ct){Restored++;return Task.CompletedTask;}
    }
    sealed class FakeVerifier(FakeProxy proxy) : IConnectivityVerifier
    {
        int calls;
        public bool SawPrematureProxy;
        public Task<TimeSpan?> VerifyAsync(int port,CancellationToken ct){SawPrematureProxy|=proxy.Applied>0;return Task.FromResult<TimeSpan?>(TimeSpan.FromMilliseconds(20));}
    }
    sealed class FakeEngine : IVpnEngine
    {
        public int Started;
        public bool IsRunning {get;private set;}
        public event EventHandler<string>? Crashed {add{} remove{}}
        public Task StartAsync(VpnServer server,VpnOptions options,CancellationToken ct){Started++;if(Started==1) throw new Nexora.Core.Errors.VpnException(Nexora.Core.Errors.VpnErrorCode.InvalidConfiguration);IsRunning=true;return Task.CompletedTask;}
        public Task StopAsync(CancellationToken ct){IsRunning=false;return Task.CompletedTask;}
        public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
    }

    static async Task Cache(Action<bool,string> check)
    {
        var handler = new Handler();
        using var client = new HttpClient(handler);
        var provider = new SubscriptionServerProvider(client, new Logger()) {
            Sources = new[] {
                new SubscriptionSource {Id="cache-a",Name="A",Value="https://a.invalid/sub",Kind=SubscriptionKind.Url},
                new SubscriptionSource {Id="cache-b",Name="B",Value="https://b.invalid/sub",Kind=SubscriptionKind.Url}
            }
        };
        check((await provider.GetServersAsync(default)).Count == 2, "Both fake subscriptions populate their own cache");
        handler.FailB = true;
        check((await provider.GetServersAsync(default)).Count == 2, "A partial HTTP failure retains the failed source's saved servers");
        check(provider.LastFailures.ContainsKey("cache-b") && provider.LastCounts["cache-b"] == 1, "Failure status is separate from the retained server count");
        check((await provider.GetCachedServersAsync(default)).Count == 2, "Retained configurations survive saving and reloading cache");
        handler.EmptyB = true; handler.FailB = false;
        check((await provider.GetServersAsync(default)).Count == 2 && provider.LastFailures.ContainsKey("cache-b"), "An unreadable subscription response does not erase a good cache");
        provider.Sources = Array.Empty<SubscriptionSource>();
        check((await provider.GetCachedServersAsync(default)).Count == 0, "Disabled or removed sources do not reappear from the cache");
        if (File.Exists(AppPaths.ServerCacheFile)) File.Delete(AppPaths.ServerCacheFile);
        provider.Sources = new[] { new SubscriptionSource { Id="offline-manual",Name="Offline",Kind=SubscriptionKind.Manual,Value=$"vless://{Id}@offline.invalid:443?security=tls" } };
        check((await provider.GetCachedServersAsync(default)).Count == 1, "New manual groups display offline without a subscription refresh or existing cache");
    }
    sealed class Handler : HttpMessageHandler
    {
        public bool FailB, EmptyB;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            bool b = request.RequestUri!.Host == "b.invalid";
            return Task.FromResult(new HttpResponseMessage(b && FailB ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK) {
                Content = new StringContent(b && EmptyB ? "not a configuration" : $"vless://{Id}@{(b ? "b" : "a")}.invalid:443?security=tls") });
        }
    }
    sealed class Logger : IAppLogger { public void Log(LogLevel level, string message, Exception? e = null) { } }
}
