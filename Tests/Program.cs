using System.IO;
using System.Text.Json.Nodes;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Core.Vpn;
using Nexora.Infrastructure.Storage;

static class Program
{
    static int count;
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        count++;
        Console.WriteLine("PASS " + message);
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--usage-design-check") { ProductVisualChecks.CheckUsageDesign(args[1]); return; }
        if (args.Length == 2 && args[0] == "--parallel-ping-integration-check") { Directory.CreateDirectory(args[1]); Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",Path.GetFullPath(args[1])); ParallelPingIntegrationChecks.Run(Check).GetAwaiter().GetResult(); return; }
        if (args.Length == 2 && args[0] == "--proxy-kill-switch-live-check") { Directory.CreateDirectory(args[1]); Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(args[1])); WireGuardTrafficChecks.RunProxyGuard(Check).GetAwaiter().GetResult(); return; }
        if (args.Length == 2 && args[0] == "--wireguard-tun-check") { Directory.CreateDirectory(args[1]);Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",Path.GetFullPath(args[1]));WireGuardTrafficChecks.Run(Check,true).GetAwaiter().GetResult();return; }
        if (args.Length == 2 && args[0] == "--wireguard-traffic-check") { Directory.CreateDirectory(args[1]);Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",Path.GetFullPath(args[1]));WireGuardTrafficChecks.Run(Check).GetAwaiter().GetResult();return; }
        if (args.Length == 2 && args[0] == "--openvpn-workflow-check") { ProductVisualChecks.CheckOpenVpnWorkflow(args[1]); return; }
        if (args.Length == 2 && args[0] == "--file-drop-window") { ProductVisualChecks.CheckOpenVpnWorkflow(args[1], true); return; }
        if (args.Length == 2 && args[0] == "--openvpn-connection-check") { OpenVpnConnectionChecks.Run(args[1]).GetAwaiter().GetResult(); return; }
        if (args.Length == 3 && args[0] == "--private-language-check") { PrivateLanguageChecks.Run(args[1], args[2]).GetAwaiter().GetResult(); return; }
        if (args.Length == 2 && args[0] == "--presentation-file-check") { ProductVisualChecks.CheckPresentationFiles(args[1]); return; }
        if (args.Length == 1 && args[0] == "--connection-recovery-check") { ConnectionRecoveryChecks.Run(Check).GetAwaiter().GetResult(); return; }
        if (args.Length == 1 && args[0] == "--traffic-recovery-check") { TrafficRecoveryChecks.Run(Check).GetAwaiter().GetResult(); return; }
        if (args.Length == 2 && args[0] == "--automatic-update-check") { ProductVisualChecks.CheckAutomaticUpdates(args[1]); return; }
        if (args.Length == 5 && args[0] == "--live-update-download") { UpdateTransferChecks.Live(args[1],long.Parse(args[2]),args[3],args[4]).GetAwaiter().GetResult();return; }
        if (args.Length == 2 && args[0] == "--protocol-editor-check") { ProductVisualChecks.CheckProtocolEditors(args[1]); return; }
        if (args.Length == 2 && args[0] == "--local-protocol-check") { Directory.CreateDirectory(args[1]); Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(args[1])); LocalProtocolChecks.Run(Check).GetAwaiter().GetResult(); return; }
        if (args.Length == 1 && args[0] == "--import-protocol-check") { ImportProtocolAuditChecks.Run(Check); return; }
        if (args.Length == 2 && args[0] == "--core-config-check") {
            Directory.CreateDirectory(args[1]); Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(args[1]));
            ReleaseRegressionChecks.CoreConfigurations(Check).GetAwaiter().GetResult(); return;
        }
        if (args.Length == 1 && args[0] == "--security-hardening") { SecurityHardeningChecks.Run(Check); Console.WriteLine($"Passed {count} security checks."); return; }
        if (args.Length == 2 && args[0] == "--update-download-check") {
            Directory.CreateDirectory(args[1]); Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(args[1]));
            UpdateDownloadFallbackChecks.Run(Check).GetAwaiter().GetResult(); UpdateTransferChecks.Run(Check).GetAwaiter().GetResult(); return;
        }
        if (args.Length == 2 && args[0] == "--ping-workflow-check") { ProductVisualChecks.CheckPingWorkflow(args[1], false); return; }
        if (args.Length == 2 && args[0] == "--ping-workflow-check-en") { ProductVisualChecks.CheckPingWorkflow(args[1], false, AppLanguage.English); return; }
        if (args.Length == 2 && args[0] == "--reported-bugs-check") { ProductVisualChecks.CheckReportedBugs(args[1]); return; }
        if (args.Length == 2 && args[0] == "--ping-ui-live") { ProductVisualChecks.CheckPingWorkflow(args[1], true); return; }
        if (args.Length == 2 && args[0] == "--theme-preview-check") { ProductVisualChecks.CheckThemePreview(args[1]); return; }
        if (args.Length == 3 && args[0] == "--private-tun") { TunChecks.ProbeSaved(args[1], args[2]).GetAwaiter().GetResult(); return; }
        if (args.Length == 3 && args[0] == "--private-quality") { QualityChecks.ProbeSaved(args[1], args[2]).GetAwaiter().GetResult(); return; }
        if(args.Length==2 && args[0]=="--audit-check") {
            Directory.CreateDirectory(args[1]);Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",Path.GetFullPath(args[1]));
            AuditChecks.Run(Check);
            var sample=AuditChecks.Samples();
            File.WriteAllText(Path.Combine(args[1],"synthetic-configs.txt"),sample);
            BatchImportChecks.Run(Check,sample).GetAwaiter().GetResult();
            Console.WriteLine($"Passed {count} audit checks.");return;
        }
        if(args.Length==2 && args[0]=="--updates-ui-check") { ProductVisualChecks.CheckUpdates(args[1]); return; }
        if(args.Length==4 && args[0]=="--apply-release-check") { DeltaUpdateChecks.ApplyRelease(args[1],args[2],args[3]); return; }
        if(args.Length==2 && args[0]=="--bulk-input-check") {
            string temporary=Path.Combine(Path.GetTempPath(),"nexora-private-input-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporary);Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",temporary);
            try{BatchImportChecks.Run(Check,File.ReadAllText(args[1])).GetAwaiter().GetResult();}
            finally{Directory.Delete(temporary,true);}return;
        }
        if(args.Length==1 && args[0]=="--update-check") { DeltaUpdateChecks.Run(Check);return; }
        if(args.Length==2 && args[0]=="--teaser-studio") { TeaserStudio.Record(args[1]);return; }
        if(args.Length==1 && args[0]=="--metadata-check") { SubscriptionInfoChecks.Run(Check).GetAwaiter().GetResult();return; }
        if (args.Length == 2 && args[0] == "--theme-preview") { ThemeVisualChecks.Render(args[1]); return; }
        if (args.Length == 2 && args[0] == "--transfer-preview") { TransferVisualChecks.Render(args[1]); return; }
        if (args.Length == 2 && args[0] == "--product-preview") { ProductVisualChecks.Render(args[1]); return; }
        if (args.Length == 2 && args[0] == "--layout-preview") { ProductVisualChecks.Render(args[1],true); return; }
        if (args.Length == 2 && args[0] == "--layout-showcase") { ProductVisualChecks.Render(args[1],true,false); return; }
        if (args.Length >= 2 && args[0] == "--public-probes") {
            Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(args[1]));
            Directory.CreateDirectory(args[1]);
            PublicProtocolProbes.Run(args.Length > 2 ? args[2] : null).GetAwaiter().GetResult(); return;
        }
        // An explicit directory keeps a run isolated. Running the exe without an
        // argument (a double-click) used to die with an unhandled ArgumentException
        // and Windows error 0xe0434352, so fall back to a throw-away directory.
        string dataDirectory;
        bool ownsDataDirectory = false;
        if (args.Length > 0)
        {
            dataDirectory = args[0];
        }
        else
        {
            dataDirectory = Path.Combine(Path.GetTempPath(), "nexora-regression-" + Guid.NewGuid().ToString("N"));
            ownsDataDirectory = true;
        }
        Directory.CreateDirectory(dataDirectory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(dataDirectory));
        try
        {
            ServerNamingChecks.Run(Check);
            SelectionUiChecks.Run(Check);
            BatchImportChecks.Run(Check).GetAwaiter().GetResult();
            DeltaUpdateChecks.Run(Check);
            Run().GetAwaiter().GetResult();
        }
        finally
        {
            if (ownsDataDirectory)
            {
                try
                {
                    Directory.Delete(dataDirectory, recursive: true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
        Console.WriteLine($"Passed {count} regression checks.");
    }

    static async Task Run()
    {
        OpenVpnPrerequisiteChecks.Run(Check);
        SecurityHardeningChecks.Run(Check);
        ImportProtocolAuditChecks.Run(Check);
        await SubscriptionInfoChecks.Run(Check);
        await SubscriptionNamingChecks.Run(Check);

        Check(Nexora.Infrastructure.Update.UpdateService.RunningVersion == typeof(DashboardViewModel).Assembly.GetName().Version,
            "The updater version matches the installed application version");
        await ExitAddressChecks.Run(Check);
        await TrafficRecoveryChecks.Run(Check);
        await ConnectionRecoveryChecks.Run(Check);
        await UpdateDownloadFallbackChecks.Run(Check);
        await UpdateTransferChecks.Run(Check);
        var logger = new Logger();
        using var store = new JsonSettingsStore(logger);
        using var coordinator = new SettingsCoordinator(store);
        await coordinator.LoadAsync(default);
        var sources = new SubscriptionsViewModel(coordinator, logger);
        sources.Load(coordinator.Current);
        Check(coordinator.Current.Subscriptions.Count == 0, "Clean installs do not contain personal subscriptions or credentials");
        var reloaded = await new SettingsCoordinator(new JsonSettingsStore(logger)).LoadAsync(default);
        Check(reloaded.Subscriptions.Count == 0, "Loading settings does not inject sample accounts");
        await ReleaseRegressionChecks.Run(Check);
        await QualityChecks.Run(Check);
        TunChecks.Run(Check);
        await NetworkSafetyChecks.Run(Check);

        foreach (var theme in AppTheme.All)
        {
            Strings.Use(AppLanguage.English);
            string english = Strings.Get("Theme." + theme.Key);
            Strings.Use(AppLanguage.Persian);
            string persian = Strings.Get("Theme." + theme.Key);
            Check(!string.IsNullOrWhiteSpace(english) && english != "Theme." + theme.Key && !string.IsNullOrWhiteSpace(persian) && persian != "Theme." + theme.Key, "Theme label exists in both languages: " + theme.Key);
        }
        foreach (var alias in new[] { "default", "midnight", "slate", "graphite", "azure", "meadow", "emerald", "dandelion", "parvin", "saffron", "rose", "orchid", "neon" })
        {
            Strings.Use(AppLanguage.English);
            Check(Strings.Get("Theme." + alias) != "Theme." + alias, "Retired theme keeps a readable label: " + alias);
            Check(AppTheme.Resolve(alias).Key != alias || Array.IndexOf(new[] { "ocean", "chalk", "daylight", "cedar", "gold", "ember", "violet" }, alias) < 0, "Retired theme name resolves to an active theme: " + alias);
        }
        foreach (var navKey in new[] { "Nav.Menu", "Nav.Quit", "Nav.Servers", "Nav.Usage", "Nav.Look", "Nav.Settings" })
        {
            Strings.Use(AppLanguage.English);
            string english = Strings.Get(navKey);
            Strings.Use(AppLanguage.Persian);
            string persian = Strings.Get(navKey);
            Check(!string.IsNullOrWhiteSpace(english) && english != navKey && !string.IsNullOrWhiteSpace(persian) && persian != navKey, "Menu label exists in both languages: " + navKey);
        }
        Strings.Use(AppLanguage.English);
        const string first = "vless://11111111-1111-4111-8111-111111111111@example.invalid:443?security=tls#Test";
        const string second = "trojan://test-password@other.invalid:443?security=tls#Second";
        await sources.AddConfigurationAsync(first, null, "Personal");
        Check(coordinator.Current.Subscriptions.Count == 1, "Adding a personal configuration persists its group");
        string groupId = coordinator.Current.Subscriptions.Single().Id;
        await sources.AddConfigurationAsync(second, groupId, "Personal");
        await sources.AddConfigurationAsync(second, groupId, "Personal");
        Check(coordinator.Current.Subscriptions.Single().Value.Split('\n').Length == 2, "Appending configs preserves both entries and avoids duplicates");
        await sources.AddAsync("https://subscription.invalid/list", "Personal subscription");
        var disk = await store.LoadAsync(default);
        Check(disk.Subscriptions.Count == 2 && disk.Subscriptions.Single(s => s.Id == groupId).Value.Contains(second), "Saved configurations survive a disk reload");
        await sources.EditAsync(groupId, first, "Renamed");
        Check((await store.LoadAsync(default)).Subscriptions.Single(s => s.Id == groupId).Name == "Renamed", "Editing a saved group survives a disk reload");
        string clash = "proxies:\n  - name: \"Clash subscription\"\n    type: vless\n    server: clash.example.invalid\n    port: 443\n    uuid: 22222222-2222-4222-8222-222222222222\n    tls: true\n";
        var clashResult = Nexora.Core.Parsing.SubscriptionParser.Parse(clash);
        Check(clashResult.Servers.Count == 1 && clashResult.Servers[0].Host == "clash.example.invalid", "A Clash/proxies subscription body is read as a server list");
        string singBox = "{\"outbounds\":[{\"type\":\"trojan\",\"server\":\"json.example.invalid\",\"server_port\":443,\"password\":\"pw\"}]}";
        var singBoxResult = Nexora.Core.Parsing.SubscriptionParser.Parse(singBox);
        Check(singBoxResult.Servers.Count == 1 && singBoxResult.Servers[0].Port == 443, "A JSON/sing-box subscription body is read as a server list");
        const string xhttpLink = "vless://11111111-1111-4111-8111-111111111111@edge.example.invalid:443?security=tls&type=xhttp&host=cdn.example.invalid&path=%2F&mode=auto&extra=%7B%22xPaddingBytes%22%3A%22100-1000%22%2C%22xPaddingObfsMode%22%3Atrue%7D&sni=cdn.example.invalid&fp=chrome#xhttp";
        Check(Nexora.Core.Parsing.ShareLinkParser.TryParse(xhttpLink, out var xhttpServer, out var xhttpError), "An XHTTP VLESS link parses: " + xhttpError);
        Check(Nexora.Core.Vpn.CoreSelector.SelectFor(xhttpServer!) == Nexora.Core.Vpn.VpnCoreKind.Xray, "An XHTTP VLESS link is routed to the Xray core, not sing-box");
        var xhttpJson = System.Text.Json.Nodes.JsonNode.Parse(Nexora.Core.Vpn.XrayConfigBuilder.Build(xhttpServer!, new Nexora.Core.Configuration.VpnOptions()));
        var xhttpProxy = xhttpJson!["outbounds"]!.AsArray().First(o => (string?)o!["tag"] == "proxy")!;
        var xhttpStream = xhttpProxy["streamSettings"]!;
        Check((string?)xhttpStream["network"] == "xhttp" && (string?)xhttpStream["xhttpSettings"]!["path"] == "/" && (string?)xhttpStream["xhttpSettings"]!["host"] == "cdn.example.invalid", "The Xray config carries xhttpSettings for an XHTTP server");
        Check((string?)xhttpStream["xhttpSettings"]!["extra"]!["xPaddingBytes"] == "100-1000" && (bool?)xhttpStream["xhttpSettings"]!["extra"]!["xPaddingObfsMode"] == true, "The Xray config carries the XHTTP padding extra from the link");
        string xrayCorePath = Path.Combine(AppContext.BaseDirectory, "xray", "xray.exe");
        Check(File.Exists(xrayCorePath), "The bundled Xray core ships next to the app");
        string xrayCoreVersion = string.Empty;
        if (File.Exists(xrayCorePath))
        {
            using var coreRun = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo(xrayCorePath, "version")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            coreRun.Start();
            xrayCoreVersion = coreRun.StandardOutput.ReadToEnd() + coreRun.StandardError.ReadToEnd();
            coreRun.WaitForExit(15000);
        }
        var coreMatch = System.Text.RegularExpressions.Regex.Match(xrayCoreVersion, @"Xray (\d+)\.");
        Check(coreMatch.Success && int.Parse(coreMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) >= 26, "The bundled Xray core is 26 or newer, which sends XHTTP padding obfuscation in the request URI: " + xrayCoreVersion.Split('\n')[0]);
        var closeServices = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<AsyncOnlyService>(closeServices);
        var closeProvider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(closeServices);
        Check(Nexora.App.App.DisposeServices(closeProvider, TimeSpan.FromSeconds(10L)), "Closing the app disposes an IAsyncDisposable-only service without the shutdown error dialog");
        using (var tray = new Nexora.App.Services.TrayPresence(logger))
        {
            bool trayQuitRequested = false;
            tray.QuitRequested += (object? _, EventArgs _) => trayQuitRequested = true;
            var trayIcon = (System.Windows.Forms.NotifyIcon?)typeof(Nexora.App.Services.TrayPresence)
                .GetField("_icon", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(tray);
            var trayQuitItem = trayIcon!.ContextMenuStrip!.Items.OfType<System.Windows.Forms.ToolStripMenuItem>()
                .Last(item => item.Text == Strings.Get("Tray.Quit"));
            trayQuitItem.PerformClick();
            Check(trayQuitRequested, "Clicking Quit in the tray menu raises the quit request");
        }
        const string pqLink = "vless://11111111-1111-4111-8111-111111111111@pq.example.invalid:2087?security=none&type=tcp&headerType=http&path=%2F&encryption=mlkem768x25519plus.native.0rtt.TESTKEY#pq";
        Check(Nexora.Core.Parsing.ShareLinkParser.TryParse(pqLink, out var pqServer, out var pqError), "A VLESS-encryption link parses: " + pqError);
        Check(Nexora.Core.Vpn.CoreSelector.SelectFor(pqServer!) == Nexora.Core.Vpn.VpnCoreKind.Xray, "A VLESS-encryption link is routed to the Xray core");
        const string wgLink = "wireguard://YFFfDSR3CD3DWlO1RFAl2ZOO1jzlgd434YryZ2ko9ns%3D@wg.example.invalid:58855/?publickey=d1qdo2tRvHgNdWLQSs0%2F3EfczuepNGlneRdoFJTwSgU%3D&address=10.0.0.149%2F32&mtu=1280&allowedips=0.0.0.0%2F0&dns=1.1.1.2#Turkey";
        Check(Nexora.Core.Parsing.ShareLinkParser.TryParse(wgLink, out var wgLinkServer, out var wgLinkError) && wgLinkServer!.Port == 58855, "A WireGuard link with a trailing slash in the endpoint parses: " + wgLinkError);
        string wgConf = "[Interface]\nPrivateKey = aGVsbG8xMjM0NTY3ODkwMTIzNDU2Nzg5MDEyMzQ1Njc=\nAddress = 10.0.0.149/32\nDNS = 1.1.1.2\nMTU = 1280\n\n[Peer]\nPublicKey = d29ybGQxMjM0NTY3ODkwMTIzNDU2Nzg5MDEyMzQ1Njc=\nPresharedKey = cHJlc2hhcmVkMTIzNDU2Nzg5MDEyMzQ1Njc4OTAxMjM=\nAllowedIPs = 0.0.0.0/0, ::/0\nEndpoint = wg.example.invalid:58855\n";
        var wgConfResult = Nexora.Core.Parsing.SubscriptionParser.Parse(wgConf);
        Check(wgConfResult.Servers.Count == 1 && wgConfResult.Servers[0].Protocol == Nexora.Core.Models.VpnProtocol.WireGuard && wgConfResult.Servers[0].Host == "wg.example.invalid", "A WireGuard .conf file is imported as a server");
        var wgConfig = System.Text.Json.Nodes.JsonNode.Parse(Nexora.Core.Vpn.SingBoxConfigBuilder.Build(wgConfResult.Servers[0], new Nexora.Core.Configuration.VpnOptions()))!;
        Check(wgConfig["endpoints"] is System.Text.Json.Nodes.JsonArray && !wgConfig["outbounds"]!.AsArray().Any(o => (string?)o!["type"] == "wireguard"), "WireGuard uses the sing-box endpoint form instead of the removed outbound");

        var settings = coordinator.Current with { Edition = AppEdition.Free, Mode = TunnelMode.SystemProxy, KillSwitch = true };
        var proxy = new Proxy(); var dns = new Dns(); var firewall = new Firewall(); var engine = new Engine(); var verifier = new Verifier();
        await using var connection = new ConnectionManager(engine, proxy, verifier, logger, dns: dns, killSwitch: firewall);
        connection.UpdateSettings(settings);
        connection.UseTunnelPrograms(new[] { "mock-core.exe" });
        var server = new VpnServer { Id = "test", Name = "test", Host = "example.invalid", Port = 443, Protocol = VpnProtocol.Trojan, Credential = "test-password" };
        using (var canceled = new CancellationTokenSource())
        {
            canceled.Cancel();
            try { await connection.ConnectAsync(server, canceled.Token); } catch (OperationCanceledException) { }
            Check(connection.State == ConnectionState.Disconnected && !engine.IsRunning, "A pre-canceled connect leaves the state machine disconnected");
        }
        await connection.ConnectAsync(server, default);
        Check(connection.State == ConnectionState.Connected && engine.Mode == TunnelMode.SystemProxy, "Proxy selection reaches the engine as proxy mode");
        for (int i = 0; i < 40 && verifier.Port == 0; i++) await Task.Delay(10).ConfigureAwait(false);
        Check(proxy.Applied == settings.HttpPort && verifier.Port == settings.HttpPort, "Background proxy verification uses the local HTTP proxy");
        Check(dns.Applied == 0 && firewall.Engaged == 1, "Proxy connection engages the kill switch while leaving system DNS intact");
        await connection.DisconnectAsync(default);
        Check(!engine.IsRunning && proxy.Restored > 0, "Disconnect stops the core and restores proxy settings");

        var proxyConfig = JsonNode.Parse(SingBoxConfigBuilder.Build(server, settings.ToVpnOptions()))!;
        Check(proxyConfig["inbounds"]!.AsArray().All(n => n!["type"]!.GetValue<string>() != "tun"), "Proxy config creates no whole-system TUN interface");
        var tunConfig = JsonNode.Parse(SingBoxConfigBuilder.Build(server, settings.ToVpnOptions() with { Mode = TunnelMode.Tun }))!;
        Check(tunConfig["inbounds"]!.AsArray().Any(n => n!["type"]!.GetValue<string>() == "tun"), "Whole-system mode still creates its TUN interface");
        var nowUtc = DateTimeOffset.UtcNow;
        var slow = new VpnServer { Id = "aaa-slow", Name = "slow", Host = "slow.invalid", Port = 443, Protocol = VpnProtocol.VLess };
        var fast = new VpnServer { Id = "zzz-fast", Name = "fast", Host = "fast.invalid", Port = 443, Protocol = VpnProtocol.VLess };
        var health = new Dictionary<string, ServerHealth>
        {
            [slow.Id] = new ServerHealth { ServerId = slow.Id, Status = ServerHealthStatus.Healthy, Latency = TimeSpan.FromMilliseconds(180), TrafficVerified = true, DownloadBytesPerSecond = 80_000, LastCheckedUtc = nowUtc },
            [fast.Id] = new ServerHealth { ServerId = fast.Id, Status = ServerHealthStatus.Healthy, Latency = TimeSpan.FromMilliseconds(25), TrafficVerified = true, DownloadBytesPerSecond = 800_000, LastCheckedUtc = nowUtc }
        };
        var picked = Nexora.Core.Selection.FastestServer.Select(new[] { slow, fast }, id => health.TryGetValue(id, out var h) ? h : null, nowUtc);
        Check(picked?.Id == fast.Id, "Best server prefers lowest measured ping");
        Check(Nexora.Core.Selection.FastestServer.Select(new[] { slow, fast }, id => health[id] with { TrafficVerified = false, DownloadBytesPerSecond = null }, nowUtc)?.Id == fast.Id,
            "Ping-only results qualify a configuration for Best server");

        var sshServer = new VpnServer { Id = "ssh-1", Name = "ssh", Host = "ssh.invalid", Port = 22, Protocol = VpnProtocol.SSH, Credential = "demo:demo-pass" };
        var sshOutbound = JsonNode.Parse(SingBoxConfigBuilder.Build(sshServer, settings.ToVpnOptions()))!["outbounds"]!.AsArray()
            .First(n => n!["type"]!.GetValue<string>() != "direct" && n["type"]!.GetValue<string>() != "block");
        Check(sshOutbound["type"]!.GetValue<string>() == "ssh" && sshOutbound["server"]!.GetValue<string>() == "ssh.invalid" && sshOutbound["user"]!.GetValue<string>() == "demo", "SSH gets a native sing-box ssh outbound with server and user");

        var sshLink = Nexora.Core.Parsing.ShareLinkBuilder.Build(sshServer);
        Check(!string.IsNullOrWhiteSpace(sshLink) && sshLink.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase), "SSH share link is produced instead of an empty string");
        Check(!string.IsNullOrWhiteSpace(Nexora.Core.Parsing.ClientConfigExporter.Build(sshServer)), "SSH client config export is non-empty");

        foreach (var pair in new[]
        {
            ("openvpn://demo:secret@ovpn.invalid:1194?proto=udp#OpenVPN", VpnProtocol.OpenVPN),
            ("ikev2://demo:secret@ikev2.invalid:500#IKEv2", VpnProtocol.IKEv2),
            ("sstp://demo:secret@sstp.invalid:443#SSTP", VpnProtocol.SSTP),
            ("ssh://demo:secret@ssh.invalid:22#SSH", VpnProtocol.SSH),
            ("cisco://demo:secret@cisco.invalid:443#Cisco", VpnProtocol.Cisco)
        })
        {
            Check(Nexora.Core.Parsing.ShareLinkParser.TryParse(pair.Item1, out var parsed, out string parseError), "Extended protocol link parses: " + pair.Item2 + " (" + parseError + ")");
            string rebuilt = Nexora.Core.Parsing.ShareLinkBuilder.Build(parsed!);
            Check(!string.IsNullOrWhiteSpace(rebuilt), "Share link is rebuilt for " + pair.Item2);
            Check(Nexora.Core.Parsing.ShareLinkParser.TryParse(rebuilt, out var roundTripped, out _) && roundTripped!.Protocol == pair.Item2 && roundTripped.Host == parsed!.Host, "Share link round-trips for " + pair.Item2);
            if (Nexora.Core.Parsing.ClientConfigExporter.CanExport(parsed))
            {
                Check(!string.IsNullOrWhiteSpace(Nexora.Core.Parsing.ClientConfigExporter.Build(parsed)), "Client config file is produced for " + pair.Item2);
                Check(Nexora.Core.Parsing.ClientConfigExporter.RequiresExternalClient(parsed) == (pair.Item2 != VpnProtocol.SSH), "External-client flag matches whether the core can tunnel " + pair.Item2);
            }
        }

        ServerRowViewModel.Translate = true;
        foreach (var decoratedCase in new[]
        {
            ("\u293D\U0001F170\U0001F17B\u293C\U0001F1E6\U0001F1F1", "al"),
            ("\u293D\U0001F172\U0001F170\u293C\U0001F1E8\U0001F1E6", "ca"),
            ("\u293D\U0001F186\U0001F17A\u293C\U0001F1EC\U0001F1E7", "gb"),
            ("\u297D\U0001F170\U0001F17B\u297C\U0001F1E6\U0001F1F1", "al"),
            ("\u297D\U0001F172\U0001F170\u297C\U0001F1E8\U0001F1E6", "ca")
        })
        {
            var decoratedRow = new ServerRowViewModel(new VpnServer { Id = "decorated-" + decoratedCase.Item2, Name = decoratedCase.Item1, Host = "example.invalid", Port = 443, Protocol = VpnProtocol.VLess });
            Check(decoratedRow.Name == Countries.DisplayName(decoratedCase.Item2), "Translated decorated label shows only the country name: " + decoratedCase.Item1 + " -> " + decoratedRow.Name);
            Check(!decoratedRow.Name.Contains('\u293D') && !decoratedRow.Name.Contains('\u293C'), "Translated name keeps no decoration around the country: " + decoratedRow.Name);
        }

        Strings.Use(AppLanguage.Persian);
        foreach (var labelCase in new[]
        {
            ("⥽🅽🅾⥼🇳🇴 ایرانسل", "نروژ ایرانسل"),
            ("🇩🇪 Germany1 نیم بها", "آلمان 1 نیم بها"),
            ("🇩🇪 Germany2 نیم بها", "آلمان 2 نیم بها"),
            ("🇩🇪 Germany3 نیم بها", "آلمان 3 نیم بها"),
            ("Germany12 Irancell", "آلمان 12 ایرانسل"),
            ("⥽🅽🅾⥼🇳🇴 Irancell", "نروژ ایرانسل"),
            ("⚡【🅳🅴】🇩🇪 MCI 1.2 🚀", "آلمان همراه اول 1.2"),
            ("⥽🆄🆂⥼🇺🇸 Premium", "آمریکا ویژه"),
            ("⥽🅽🅾⥼ Irancell", "نروژ ایرانسل"),
            ("🇳🇴 NO no ads", "نروژ بدون تبلیغات"),
            ("🇩🇪 DE Germany ایرانسل", "آلمان ایرانسل"),
            ("🔥🅵🆁🔥 Rightel", "فرانسه رایتل")
        })
        {
            var originalServer = new VpnServer { Id = "readable", Name = labelCase.Item1, Host = "example.invalid", Port = 443, Protocol = VpnProtocol.VLess };
            var row = new ServerRowViewModel(originalServer);
            ServerRowViewModel.Translate = true;
            Check(row.Name == labelCase.Item2, "Persian translation removes badges and preserves the operator: " + row.Name);
            ServerRowViewModel.Translate = false;
            row.RefreshLanguage();
            Check(row.Name == labelCase.Item1 && originalServer.Name == labelCase.Item1, "Translation off restores the exact original label: " + labelCase.Item1);
        }
        ServerRowViewModel.Translate = true;
        foreach (var sample in new[] {
            ("Germany Arvan Shatel @Germany_support", "آروان"),
            ("France Hetzner @my_channel", "هتزنر"),
            ("Arvan @support", "آروان") })
        {
            var row = new ServerRowViewModel(new VpnServer { Id="handle", Name=sample.Item1, Host="example.invalid", Port=443, Protocol=VpnProtocol.VLess });
            string handle = sample.Item1.Substring(sample.Item1.IndexOf('@'));
            Check(row.IsLocation && row.Name.Contains(handle) && row.Name.Contains(sample.Item2) && row.Name.Contains("(ممکن هست ایدی یا چیزی باشد)"),
                "Provider labels translate and channel handles remain usable configs: " + row.Name);
        }
        var mixed = Nexora.Core.Parsing.SubscriptionParser.Parse("vless://11111111-1111-4111-8111-111111111111@first.invalid:443#First\nSecond: vless://11111111-1111-4111-8111-111111111111@second.invalid:443#Second");
        Check(mixed.Servers.Count == 2, "Embedded configs are imported even when another subscription line already parsed");

        var appAssembly = typeof(SubscriptionsViewModel).Assembly;
        Check(appAssembly.GetType("Nexora.App.ViewModels.AccountViewModel") == null && appAssembly.GetType("Nexora.App.Views.EditionWindow") == null, "Client binary contains no vendor account or edition chooser classes");
        Check(typeof(JsonSettingsStore).Assembly.GetType("Nexora.Infrastructure.Account.NexoraApiClient") == null, "Client binary contains no vendor billing API client");
    }

    sealed class Logger : IAppLogger { public void Log(LogLevel level, string message, Exception? exception = null) {} }
    sealed class Engine : IVpnEngine
    {
        public bool IsRunning { get; private set; }
        public TunnelMode Mode;
        public event EventHandler<string>? Crashed { add {} remove {} }
        public Task StartAsync(VpnServer server, VpnOptions options, CancellationToken ct) { Mode = options.Mode; IsRunning = true; return Task.CompletedTask; }
        public Task StopAsync(CancellationToken ct) { IsRunning = false; return Task.CompletedTask; }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
    sealed class Proxy : ISystemProxyManager
    {
        public int Applied, Restored;
        public bool HasOrphanedBackup => false;
        public Task ApplyAsync(int port, IReadOnlyList<string> bypass, CancellationToken ct) { Applied = port; return Task.CompletedTask; }
        public Task RestoreAsync(CancellationToken ct) { Restored++; return Task.CompletedTask; }
    }
    sealed class Dns : IDnsManager
    {
        public int Applied;
        public bool HasOrphanedBackup => false;
        public Task ApplyAsync(string dns, CancellationToken ct) { Applied++; return Task.CompletedTask; }
        public Task RestoreAsync(CancellationToken ct) => Task.CompletedTask;
    }
    sealed class Firewall : IKillSwitch
    {
        public int Engaged;
        public bool HasOrphanedBackup => false;
        public Task EngageAsync(IReadOnlyList<string> programs, TunnelMode mode, CancellationToken ct) { Engaged++; return Task.CompletedTask; }
        public Task ReleaseAsync(CancellationToken ct) => Task.CompletedTask;
    }
    sealed class Verifier : IConnectivityVerifier
    {
        public int Port;
        public Task<TimeSpan?> VerifyAsync(int port, CancellationToken ct) { Port = port; return Task.FromResult<TimeSpan?>(TimeSpan.FromMilliseconds(1)); }
    }

    sealed class AsyncOnlyService : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
