using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Nexora.App;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Startup;
using Nexora.Infrastructure.Update;
using Application = System.Windows.Application;
using Clipboard = System.Windows.Clipboard;

internal static partial class ProductVisualChecks
{
    public static void CheckPresentationFiles(string directory)
    {
        Directory.CreateDirectory(directory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(directory));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        var logger = new Logger();
        var manager = new ConnectionManager(new Engine(), new Proxy(), new Verifier(), logger);
        using var coordinator = new SettingsCoordinator(new Store(AppSettings.Default with { Language=AppLanguage.English, SafetyPreferenceVersion=1 }));
        coordinator.LoadAsync(default).GetAwaiter().GetResult();
        using var http = new HttpClient();
        var settings = new SettingsViewModel(coordinator, manager, logger, new WindowsStartupRegistration(logger), new UpdateService(http,logger));
        settings.LoadAsync().GetAwaiter().GetResult(); settings.ConfirmPresentationChange = _ => true;
        using var dashboard = new DashboardViewModel(manager, new SubscriptionServerProvider(http,logger), new QueueHealth(),coordinator,logger,settings,new SubscriptionsViewModel(coordinator,logger));
        var window = new MainWindow { DataContext=dashboard };
        app.MainWindow = window;
        var root = (FrameworkElement)window.Content;
        var handle = new WindowInteropHelper(window).EnsureHandle();
        void Assert(bool value, string message) { if (!value) throw new Exception(message); Console.WriteLine("PASS " + message); }
        window.Show();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        if (ShellFileDrop.RequiresShellDrop)
            Assert(GetProp(handle, "OleDropTargetInterface") == IntPtr.Zero,
                "Elevated window removes the OLE target so Explorer can use native file drop");
        int restarts = 0; settings.RestartRequested += (_,_) => restarts++;
        settings.IsPersian = true;
        PumpUntil(() => coordinator.Current.Language == AppLanguage.Persian && Strings.Current.Language == AppLanguage.Persian);
        Assert(root.FlowDirection == System.Windows.FlowDirection.RightToLeft && restarts==0, "Persian applies to the existing WPF window without closing");
        Draw(root,1280,800,Path.Combine(directory,"persian-live.png"));
        settings.IsPersian = false;
        PumpUntil(() => coordinator.Current.Language == AppLanguage.English && Strings.Current.Language == AppLanguage.English);
        Assert(root.FlowDirection == System.Windows.FlowDirection.LeftToRight && restarts==0, "English applies to the same WPF window without closing");
        string wg = Path.Combine(directory,"native-wireguard.conf"), ovpn = Path.Combine(directory,"native-openvpn.ovpn");
        File.WriteAllText(wg,ImportProtocolAuditChecks.WireGuardProfile);
        File.WriteAllText(ovpn,"client\ndev tun\nproto udp\nremote openvpn.example.invalid 1194\nnobind\nremote-cert-tls server\n");
        byte[] files = Encoding.Unicode.GetBytes(wg + "\0" + ovpn + "\0\0");
        var memory = GlobalAlloc(0x42, (nuint)(20+files.Length));
        var address = GlobalLock(memory);
        Marshal.WriteInt32(address,0,20); Marshal.WriteInt32(address,16,1); Marshal.Copy(files,0,address+20,files.Length);
        GlobalUnlock(memory);
        SendMessage(handle,0x0233,memory,IntPtr.Zero);
        PumpUntil(() => coordinator.Current.Subscriptions.Count==2);
        Assert(coordinator.Current.Subscriptions.All(s=>s.Kind==SubscriptionKind.Manual), "Native Explorer file-drop message imports both files as manual configurations");
        var provider = new SubscriptionServerProvider(http,logger) { Sources=coordinator.Current.Subscriptions };
        var loaded = provider.GetCachedServersAsync(default);
        PumpUntil(() => loaded.IsCompleted);
        var servers = loaded.GetAwaiter().GetResult();
        Assert(servers.Any(s=>s.Protocol==VpnProtocol.WireGuard) && servers.Any(s=>s.Protocol==VpnProtocol.OpenVPN), "WireGuard conf and OpenVPN ovpn survive native file-drop detection and parsing");
        var previousClipboard = Clipboard.GetDataObject();
        try
        {
            string pasteFile = Path.Combine(directory, "copied-file.ovpn");
            File.WriteAllText(pasteFile, File.ReadAllText(ovpn));
            Clipboard.SetFileDropList(new StringCollection { pasteFile });
            var mainPaste = (Task<bool>)typeof(MainWindow).GetMethod("ImportClipboardFilesAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(window, null)!;
            PumpUntil(() => mainPaste.IsCompleted);
            Assert(mainPaste.GetAwaiter().GetResult() && coordinator.Current.Subscriptions.Any(s => s.Name == "copied-file"),
                "Main window imports a copied Explorer file through the Ctrl+V path");
            // The routed paste command is also available in the Add dialog;
            // this verifies real CF_HDROP clipboard contents without changing routes.
            var add = new Nexora.App.Views.AddSourceWindow();
            // PasteInto is shared by the paste button and the routed command.
            typeof(Nexora.App.Views.AddSourceWindow).GetMethod("PasteInto", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(add, new object[] { add.FindName("SourceBox") });
            Assert(add.SourceName == "copied-file" && add.SourceText.Contains("remote openvpn.example.invalid"),
                "A copied Explorer file imports through Paste with its original name");
            add.Close();
        }
        finally { if (previousClipboard != null) Clipboard.SetDataObject(previousClipboard); else Clipboard.Clear(); }
        settings.TranslateServerNames = false;
        PumpUntil(() => !coordinator.Current.TranslateServerNames);
        Draw(root,1280,800,Path.Combine(directory,"english-no-translation.png"));
        settings.TranslateServerNames = true;
        PumpUntil(() => coordinator.Current.TranslateServerNames);
        Draw(root,1280,800,Path.Combine(directory,"english-with-translation.png"));
        Assert(restarts==0 && new WindowInteropHelper(window).Handle==handle, "Translation toggles preserve the same native window");
        var savedPing = new ServerHealth { ServerId=servers[0].Id, Latency=TimeSpan.FromMilliseconds(123), TrafficVerified=true,
            LastCheckedUtc=DateTimeOffset.UtcNow, Status=ServerHealthStatus.Healthy,
            ConfigurationHash=Nexora.Infrastructure.Storage.PingCache.ConfigurationHash(servers[0]) };
        Nexora.Infrastructure.Storage.PingCache.SaveAsync(new[] { savedPing }, logger).GetAwaiter().GetResult();
        var reloadedSettings = new SettingsViewModel(coordinator,manager,logger,new WindowsStartupRegistration(logger),new UpdateService(http,logger));
        using var reloaded = new DashboardViewModel(manager,new SubscriptionServerProvider(http,logger),new QueueHealth(),coordinator,logger,
            reloadedSettings,new SubscriptionsViewModel(coordinator,logger));
        var startup = reloaded.InitialiseAsync(); PumpUntil(() => startup.IsCompleted); startup.GetAwaiter().GetResult();
        Assert(reloaded.Servers.Any(row=>row.Server.Id==savedPing.ServerId && row.LatencyMilliseconds==123),
            "A fresh dashboard restores the previous ping from disk while showing saved configurations");
        window.Close(); app.Shutdown();
    }
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags,nuint bytes);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr memory);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr memory);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window,uint message,IntPtr data,IntPtr extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetProp(IntPtr window, string name);
}

