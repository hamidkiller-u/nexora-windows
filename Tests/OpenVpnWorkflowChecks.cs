using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Nexora.App;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Startup;
using Nexora.Infrastructure.Update;
using Application = System.Windows.Application;

internal static partial class ProductVisualChecks
{
    public static void CheckOpenVpnWorkflow(string directory, bool interactive = false)
    {
        Directory.CreateDirectory(directory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(directory));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        Strings.Use(AppLanguage.English);
        var logger = new Logger();
        var manager = new ConnectionManager(new Engine(), new Proxy(), new Verifier(), logger);
        using var coordinator = new SettingsCoordinator(new Store(AppSettings.Default with { Language = AppLanguage.English,
            Mode = TunnelMode.SystemProxy, SafetyPreferenceVersion = 1, ConfirmBeforeDisconnect = false, CloseBehaviour = CloseBehaviour.Quit }));
        coordinator.LoadAsync(default).GetAwaiter().GetResult();
        using var http = new HttpClient();
        var settings = new SettingsViewModel(coordinator, manager, logger, new WindowsStartupRegistration(logger), new UpdateService(http, logger));
        settings.LoadAsync().GetAwaiter().GetResult();
        using var dashboard = new DashboardViewModel(manager, new SubscriptionServerProvider(http, logger),
            new HttpPingHealthChecker(logger, () => coordinator.Current.ToVpnOptions()), coordinator, logger, settings, new SubscriptionsViewModel(coordinator, logger));
        var window = new MainWindow { DataContext = dashboard, Title = "Nexora file import test", Width = 1000, Height = 720, Left = 880, Top = 140, WindowStartupLocation = WindowStartupLocation.Manual };
        app.MainWindow = window;
        void Assert(bool value, string label) { if (!value) throw new Exception(label); Console.WriteLine("PASS " + label); }
        void Complete(Task task) { PumpUntil(() => task.IsCompleted); task.GetAwaiter().GetResult(); }
        if (interactive)
        {
            window.Show();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += (_, _) => File.WriteAllText(Path.Combine(directory, "imports.json"), JsonSerializer.Serialize(coordinator.Current.Subscriptions.Select(s => new { s.Name, s.Kind })));
            timer.Start();
            window.Closed += (_, _) => app.Shutdown();
            app.Run(); return;
        }
        using var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string profile = "client\ndev tun\nproto tcp-client\nremote 127.0.0.1 " + port + "\nnobind\n";
        string file = Path.Combine(directory, "OpenVPN test.ovpn"); File.WriteAllText(file, profile);
        Complete(dashboard.ImportDroppedFileAsync(file));
        var row = dashboard.Servers.Single(r => r.Server.Protocol == VpnProtocol.OpenVPN);
        Assert(row.Server.Name == "OpenVPN test", "OpenVPN import preserves the file name instead of displaying its IP address");
        dashboard.SelectedServer = row;
        Complete(dashboard.PingOneCommand.ExecuteAsync(row));
        Assert(!row.IsPinging && !dashboard.IsRefreshing && row.LatencyText.StartsWith("Host") && row.LatencyTip.Contains("TCP") && !row.TrafficVerified,
            "Imported OpenVPN per-row ping completes through TCP without a VPN engine, driver installation or false traffic verification");
        dashboard.SetPingSelection(new[] { row });
        Complete(dashboard.RefreshServersCommand.ExecuteAsync(null));
        Assert(!dashboard.IsRefreshing && !dashboard.IsBusy && row.LatencyMilliseconds.HasValue && coordinator.Current.Mode == TunnelMode.SystemProxy,
            "Single-selection OpenVPN toolbar ping completes and preserves connection mode");
        var originalSnapshot = manager.Snapshot;
        dashboard.ConfirmOpenVpnModeChange = () => false;
        Complete(dashboard.ToggleConnectionCommand.ExecuteAsync(null));
        Assert(coordinator.Current.Mode == TunnelMode.SystemProxy && manager.Snapshot == originalSnapshot,
            "Declining the OpenVPN whole-system prompt leaves the connection and mode unchanged");
        dashboard.ConfirmOpenVpnModeChange = () => true;
        Complete(dashboard.ToggleConnectionCommand.ExecuteAsync(null));
        Assert(coordinator.Current.Mode == TunnelMode.Tun && settings.IsTunMode && manager.Snapshot.Mode == TunnelMode.Tun,
            "Accepting the OpenVPN prompt persists whole-system mode and sends TUN options to the test connection engine");
        var udp = row.Server with { Transport = new Dictionary<string, string> { ["proto"] = "udp" } };
        var udpCheck = OpenVpnEndpointProbe.CheckAsync(udp, logger, default); Complete(udpCheck);
        Assert(udpCheck.Result.ProbeKind == "ICMP" && !udpCheck.Result.TrafficVerified,
            "UDP OpenVPN endpoint ping uses bounded ICMP and never claims tunnel traffic");
        Complete(manager.DisconnectAsync(default));
        foreach (string label in new[] { "Germany 192.0.2.10:1194", "192.0.2.10 | Germany", "Germany [2001:db8::1]:443" })
            Assert(ServerLabel.Display(label) == "Germany", "IP decoration removed from provider label: " + label);
        Assert(ServerLabel.Display("Germany https://192.0.2.1/path").Contains("https://192.0.2.1/path"), "Provider URLs remain intact while cleaning IP decorations");
        const string backup = "client\ndev tun\nremote primary.example.invalid 1194 udp\nremote backup.example.invalid 443 tcp\n<ca>\nremote keep-certificate-data\n</ca>\n";
        Assert(OpenVpnProfileParser.TrySetRemote(backup, "2001:db8::2", 443, out var changed, out _) &&
            changed.Contains("remote 2001:db8::2 443 udp") && changed.Contains("remote backup.example.invalid 443 tcp") && changed.Contains("remote keep-certificate-data"),
            "Manual OpenVPN endpoint edits preserve backup endpoints, transport and inline certificate contents");
        Assert(!OpenVpnProfileParser.TrySetRemote(backup, "https://invalid/path", 443, out _, out _), "Manual endpoint editing rejects URLs and accepts only IP or hostname");
        Assert(OpenVpnProfileParser.TryParse("client\ndev tun\n<ca>\nremote invalid-certificate.example 80\n</ca>\nremote localhost 443 tcp-client\nproto udp", out var parsed, out _) && parsed.Host == "localhost" && parsed.Transport["proto"] == "tcp-client",
            "Probe endpoint ignores inline certificate contents and respects per-remote transport over global proto");
        var feed = new UpdateManifest { Version = "0.9.25", MinimumVersion = "0.9.24" };
        Assert(feed.ForRunningVersion(new Version(0,9,23)).Mandatory && !feed.ForRunningVersion(new Version(0,9,24)).Mandatory,
            "Minimum supported version requires old clients to upgrade while subsequent releases remain optional");
        window.QuitNow(); app.Shutdown();
    }
}
