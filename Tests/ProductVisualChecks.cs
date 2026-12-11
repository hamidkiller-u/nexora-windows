using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Nexora.App;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Startup;
using Nexora.Infrastructure.Update;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;
using ListBox = System.Windows.Controls.ListBox;

internal static partial class ProductVisualChecks
{
    public static void CheckThemePreview(string directory)
    {
        Directory.CreateDirectory(directory);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        var logger = new Logger();
        var manager = new ConnectionManager(new Engine(), new Proxy(), new Verifier(), logger);
        using var coordinator = new SettingsCoordinator(new Store(AppSettings.Default with { ThemeKey="ocean", Language=AppLanguage.English, SafetyPreferenceVersion=1 }));
        coordinator.LoadAsync(default).GetAwaiter().GetResult();
        using var http = new HttpClient();
        var settings = new SettingsViewModel(coordinator, manager, logger, new WindowsStartupRegistration(logger), new UpdateService(http,logger));
        settings.LoadAsync().GetAwaiter().GetResult();
        using var dashboard = new DashboardViewModel(manager, new SubscriptionServerProvider(http,logger),new TcpHealthChecker(logger),coordinator,logger,settings,new SubscriptionsViewModel(coordinator,logger));
        var window = new MainWindow { DataContext=dashboard };
        var root = (FrameworkElement)window.Content;
        var button = (System.Windows.Controls.Button)window.FindName("ConnectPowerButton");
        void AssertMark(bool visible,string label)
        {
            Draw(root,1280,800,Path.Combine(directory,label+".png"));
            var mark = (FrameworkElement)button.Template.FindName("NexoraMark",button);
            if ((mark.Visibility==Visibility.Visible)!=visible) throw new Exception("Theme preview icon mismatch: "+label);
            Console.WriteLine("PASS compiled theme preview "+label);
        }
        settings.ChooseThemeCommand.Execute("android");
        AssertMark(true,"android-before-apply");
        double previewSize = button.ActualWidth;
        settings.ThemeShapesToo=false;
        AssertMark(false,"android-colours-only");
        settings.ThemeShapesToo=true;
        AssertMark(true,"android-shapes-preview");
        settings.CancelThemeCommand.Execute(null);
        AssertMark(false,"cancel-restores-ocean");
        settings.ChooseThemeCommand.Execute("android");
        settings.AcceptThemeCommand.Execute(null);
        AssertMark(true,"android-after-apply");
        if (button.ActualWidth!=previewSize) throw new Exception("Theme size changes only after Apply.");
        settings.ChooseThemeCommand.Execute("ocean");
        AssertMark(false,"ocean-before-apply");
        window.Close(); app.Shutdown();
    }

    public static void CheckUpdates(string directory)
    {
        Directory.CreateDirectory(directory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",Path.GetFullPath(directory));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        var logger = new Logger();
        var manager = new ConnectionManager(new Engine(), new Proxy(), new Verifier(), logger);
        using var coordinator = new SettingsCoordinator(new Store(AppSettings.Default with { Language = AppLanguage.Persian, SafetyPreferenceVersion = 1 }));
        coordinator.LoadAsync(default).GetAwaiter().GetResult();
        using var handler = new UpdateHandler();
        using var http = new HttpClient(handler);
        var settings = new SettingsViewModel(coordinator, manager, logger, new WindowsStartupRegistration(logger), new UpdateService(http, logger));
        settings.LoadAsync().GetAwaiter().GetResult();
        using var dashboard = new DashboardViewModel(manager, new SubscriptionServerProvider(http, logger), new TcpHealthChecker(logger), coordinator, logger, settings, new SubscriptionsViewModel(coordinator, logger));
        foreach (var language in new[] { AppLanguage.Persian, AppLanguage.English })
        {
            Strings.Use(language);
            AppTheme.Apply("ocean", null);
            dashboard.NavIndex = 3;
            var window = new MainWindow { DataContext = dashboard, FlowDirection = language == AppLanguage.Persian ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight };
            var root = (FrameworkElement)window.Content;
            var group = (Expander)window.FindName("AppUpdatesGroup");
            var button = (System.Windows.Controls.Button)window.FindName("CheckForUpdatesButton");
            var status = (TextBlock)window.FindName("AppUpdateStatus");
            Draw(root, 1280, 800, Path.Combine(directory, $"updates-{language}-collapsed.png"));
            if (group.ActualHeight < 30 || ((StackPanel)window.FindName("SettingsGroups")).Children.OfType<Expander>().First() != group)
                throw new Exception("Update group must be visible first in Settings.");
            group.IsExpanded = true;
            root.UpdateLayout();
            if (button.Command != settings.CheckForUpdateCommand || !button.IsEnabled)
                throw new Exception("Visible check button must bind the settings update command.");
            foreach (var scenario in new[] { "current", "newer", "offline" })
            {
                bool offered = false;
                EventHandler<UpdateManifest> listener = (_, _) => offered = true;
                settings.UpdateAvailable += listener;
                handler.Pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
                button.Command.Execute(null);
                PumpUntil(() => settings.IsCheckingForUpdate);
                root.UpdateLayout();
                if (button.IsEnabled || status.Text != Strings.Get("AppUpdate.Checking"))
                    throw new Exception("Update progress must be visible and prevent duplicate requests.");
                if (scenario == "offline") handler.Pending.SetException(new HttpRequestException("Synthetic offline response"));
                else handler.Pending.SetResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) {
                    Content = System.Net.Http.Json.JsonContent.Create(new UpdateManifest { Version = scenario == "newer" ? "99.0.0" : settings.Version, Url = "https://example.invalid/setup.exe", Sha256 = new string('a', 64), Size = 1024 })
                });
                PumpUntil(() => !settings.IsCheckingForUpdate && !settings.CheckForUpdateCommand.IsRunning);
                root.UpdateLayout();
                if (!button.IsEnabled || offered != (scenario == "newer")) throw new Exception("Update completion did not restore the button or offer the new version.");
                string expected = scenario == "current" ? Strings.Get("AppUpdate.UpToDate") : scenario == "offline" ? Strings.Get("AppUpdate.NoAnswer") : string.Empty;
                if (status.Text != expected) throw new Exception("Update status is not visible in the settings view.");
                settings.UpdateAvailable -= listener;
                if (scenario == "current") Draw(root, 1280, 800, Path.Combine(directory, $"updates-{language}-expanded.png"));
                Console.WriteLine($"PASS visible update control: {language}/{scenario}");
            }
            window.Content = null;
            using var stalledHandler = new StalledUpdateHandler();
            using var stalledClient = new HttpClient(stalledHandler);
            var dialog = new Nexora.App.Views.UpdateWindow(new UpdateService(stalledClient,logger),
                new UpdateManifest { Version="99.0.0",Url="https://example.invalid/setup.exe",Sha256=new string('a',64),Size=1024 });
            var install=(Button)dialog.FindName("InstallButton");
            var cancel=(Button)dialog.FindName("CancelDownloadButton");
            var area=(StackPanel)dialog.FindName("ProgressArea");
            var answers=(StackPanel)dialog.FindName("Answers");
            install.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(()=>stalledHandler.Requests==1);
            if(area.Visibility!=Visibility.Visible || cancel.Content?.ToString()!=Strings.Get("Common.Cancel"))
                throw new Exception("The active download needs a translated visible Cancel control.");
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(()=>answers.Visibility==Visibility.Visible);
            if(dialog.InstallNow || dialog.DownloadedPath!=null || area.Visibility!=Visibility.Collapsed)
                throw new Exception("Canceling must restore the update choices without scheduling an installation.");
            install.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(()=>stalledHandler.Requests==2);
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(()=>answers.Visibility==Visibility.Visible);
            dialog.Close();
            Console.WriteLine($"PASS stalled download dialog cancellation and retry: {language}");
        }
        if (handler.Requests != 6) throw new Exception("Checking must request only the manifest, with no duplicate requests or automatic downloads.");
        manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
        app.Shutdown();
    }

    static void PumpUntil(Func<bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!done())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Update UI did not settle.");
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            Thread.Sleep(5);
        }
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Render);
    }

    sealed class UpdateHandler : HttpMessageHandler
    {
        public TaskCompletionSource<HttpResponseMessage> Pending = new();
        public int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri?.AbsolutePath != "/windows-update.json") throw new Exception("Unexpected download during check.");
            Requests++;
            return Pending.Task;
        }
    }

    sealed class StalledUpdateHandler : HttpMessageHandler
    {
        public int Requests;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            Requests++;
            await Task.Delay(Timeout.Infinite,token);
            throw new InvalidOperationException("A stalled request cannot complete without cancellation.");
        }
    }

    public static void Render(string directory, bool layoutChecks = false, bool stressNames = true)
    {
        Directory.CreateDirectory(directory);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml",UriKind.Relative) });
        Strings.Use(AppLanguage.Persian);
        foreach (string theme in new[] {"ocean","android"})
        {
            var definition=AppTheme.Resolve(theme);
            var saved=AppSettings.Default with {Language=AppLanguage.Persian,ThemeKey=theme,ConnectButtonShape=definition.Shape,ConnectButtonSize=168*definition.ButtonScale,ServerListLayout=theme == "android" ? ServerListLayout.SingleColumn : ServerListLayout.TwoColumns,SafetyPreferenceVersion=1,
                Subscriptions=new[]{new SubscriptionSource{Id="visual-sub",Name="اشتراک حامد",Value="https://example.invalid/sub",Kind=SubscriptionKind.Url,LastUpdatedUtc=DateTimeOffset.UtcNow,Info=new(){AccountName="اشتراک حامد",TotalBytes=50L*1024*1024*1024,UsedBytes=18L*1024*1024*1024,RemainingBytes=32L*1024*1024*1024,ExpiresUtc=DateTimeOffset.UtcNow.AddDays(22)}}}};
            var log=new Logger();
            var manager=new ConnectionManager(new Engine(),new Proxy(),new Verifier(),log);
            using var coordinator=new SettingsCoordinator(new Store(saved));coordinator.LoadAsync(default).GetAwaiter().GetResult();
            using var http=new HttpClient();
            var settings=new SettingsViewModel(coordinator,manager,log,new WindowsStartupRegistration(log),new UpdateService(http,log));
            settings.LoadAsync().GetAwaiter().GetResult();
            using var dashboard=new DashboardViewModel(manager,new SubscriptionServerProvider(http,log),new TcpHealthChecker(log),coordinator,log,settings,new SubscriptionsViewModel(coordinator,log));
            dashboard.StatusText="آماده اتصال"; dashboard.StatusDetail="سرور خود را انتخاب کنید";
            dashboard.ConnectShape=definition.Shape;dashboard.ConnectSize=168*definition.ButtonScale;
            var all=(List<ServerRowViewModel>)typeof(DashboardViewModel).GetField("_allRows",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(dashboard)!;
            foreach (var (country,name) in new[]{("de","آلمان · نیم بها 1.2"),("us","آمریکا · Premium"),("ch","سوئیس · پایدار"),("nl","هلند · Reality"),("gb","انگلستان · فرگمنت"),("fr","فرانسه · Backup")})
            {
                var row=new ServerRowViewModel(new VpnServer{Id=country,Name=name,CountryCode=country,Host="example.invalid",Port=443,Protocol=VpnProtocol.VLess,Credential="synthetic"}){SourceId="visual-sub"};
                row.ApplyHealth(new ServerHealth{ServerId=country,Status=ServerHealthStatus.Healthy,Latency=TimeSpan.FromMilliseconds(184),TrafficVerified=true,DownloadBytesPerSecond=850000,LastCheckedUtc=DateTimeOffset.UtcNow});
                all.Add(row);dashboard.Servers.Add(row);
            }
            if (layoutChecks && stressNames)
            {
                foreach (var (country,name) in new[] { ("no","⥽🅽🅾⥼🇳🇴 ایرانسل"), ("de","DE"), ("us","A"), ("ca",new string('W',400)),
                    ("gb",string.Concat(Enumerable.Repeat("عنوان بسیار طولانی برای بررسی نام سرور و همراه اول 1.2 ",12))),
                    ("fr","🔥🅵🆁🔥 Irancell Premium 1.3"), ("nl","Test-123_ABC/Long/provider/label") })
                {
                    var row = new ServerRowViewModel(new VpnServer { Id="stress-"+country, Name=name,CountryCode=country,Host="example.invalid",Port=443,Protocol=VpnProtocol.Trojan });
                    all.Add(row); dashboard.Servers.Add(row);
                }
                var connected = dashboard.Servers[0];
                connected.ApplyConnection(new ConnectionSnapshot {State=ConnectionState.Connected,Server=connected.Server,Mode=TunnelMode.SystemProxy});
                dashboard.Servers[1].ApplyConnection(new ConnectionSnapshot {State=ConnectionState.Connecting,Server=dashboard.Servers[1].Server,Mode=TunnelMode.SystemProxy});
            }
            dashboard.SelectedServer=dashboard.Servers[0];
            AppTheme.Apply(theme,null);
            var window=new MainWindow {DataContext=dashboard,FlowDirection=System.Windows.FlowDirection.RightToLeft};
            var root=(FrameworkElement)window.Content;
            if (layoutChecks)
            {
                dashboard.NavIndex=0;
                foreach(var layout in Enum.GetValues<ServerListLayout>())
                foreach(bool translated in stressNames ? new[]{true,false} : new[]{true})
                foreach(int width in stressNames ? new[]{980,1280,1920} : new[]{1280})
                {
                    settings.ServerLayout=layout;
                    ServerRowViewModel.Translate=translated;
                    foreach(var row in dashboard.Servers)row.RefreshLanguage();
                    string file=Path.Combine(directory,$"{theme}-{layout}-{width}-{(translated?"translated":"original")}.png");
                    Draw(root,width,800,file);
                    var list=(ListBox)window.FindName("ServerList");
                    var names=Descendants(list).OfType<TextBlock>().Where(t=>t.Name is "ServerName" or "ServerCardName" && t.ActualWidth>0 && AncestorsVisible(t,list)).ToList();
                    if(names.Count != dashboard.Servers.Count || names.Any(t=>t.ActualWidth<32 || t.ActualHeight>42 || t.ToolTip?.ToString()!=t.Text))
                        throw new Exception($"Invalid name layout {theme}/{layout}/{width}/{translated}: {names.Count} names, width min {names.Select(n=>n.ActualWidth).DefaultIfEmpty().Min()}");
                    var items=Descendants(list).OfType<ListBoxItem>().ToList();
                    double limit=layout is ServerListLayout.Compact ? 65 : layout is ServerListLayout.SingleColumn ? 85 : 120;
                    if(items.Any(item=>item.ActualHeight>limit))throw new Exception($"Unbounded row height: {layout}, {items.Max(i=>i.ActualHeight)}");
                    foreach(var item in items)
                    foreach(var button in Descendants(item).OfType<System.Windows.Controls.Button>().Where(b=>AncestorsVisible(b,item)))
                    {
                        var rect=button.TransformToAncestor(item).TransformBounds(new Rect(0,0,button.ActualWidth,button.ActualHeight));
                        if(rect.Left < -1 || rect.Right > item.ActualWidth+1 || rect.Top < -1 || rect.Bottom > item.ActualHeight+1)
                            throw new Exception($"Clipped row action {layout}/{width}: {rect}");
                    }
                    Console.WriteLine($"PASS bounded names/actions {theme}/{layout}/{width}/{translated}; {items.Count} rows, height {items.Max(i=>i.ActualHeight):0.0}");
                }
                ServerRowViewModel.Translate=true;
                settings.ServerLayout=ServerListLayout.Compact;
                dashboard.NavIndex=2;
                root.Measure(new System.Windows.Size(1280,1100));root.Arrange(new Rect(0,0,1280,1100));root.UpdateLayout();
                var picker=(ListBox)window.FindName("ServerLayoutPicker");
                foreach(var layout in Enum.GetValues<ServerListLayout>())
                {
                    picker.SelectedItem=layout;root.UpdateLayout();
                    if(settings.ServerLayout!=layout || coordinator.Current.ServerListLayout!=layout)throw new Exception("Layout picker did not persist "+layout);
                }
                picker.SelectedItem=ServerListLayout.Compact;
                Strings.Use(AppLanguage.English);root.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.DataBind);
                if(!Descendants(picker).OfType<TextBlock>().Any(t=>t.Name=="LayoutChoiceName" && t.Text=="Compact list"))throw new Exception("Layout choices did not translate immediately.");
                Strings.Use(AppLanguage.Persian);
                Draw(root,1280,1600,Path.Combine(directory,theme+"-layout-picker.png"));
                window.Content=null; manager.DisposeAsync().AsTask().GetAwaiter().GetResult(); continue;
            }
            foreach(var (width,height,label) in new[]{(1040,700,"normal-small"),(1280,760,"normal"),(1920,1000,"max")})
            {
                dashboard.NavIndex=0;
                Draw(root,width,height,Path.Combine(directory,theme+"-"+label+".png"));
            }
            if (theme == "android")
            {
                var active = dashboard.SelectedServer!;
                active.ApplyConnection(new ConnectionSnapshot { State=ConnectionState.Connected, Server=active.Server, Mode=TunnelMode.SystemProxy });
                dashboard.State = ConnectionState.Connected;
                dashboard.StatusText = Strings.Get("Status.Connected");
                dashboard.CurrentServerText = active.Name;
                dashboard.StatusDetail = active.Name;
                dashboard.LatencyText = "—";
                typeof(DashboardViewModel).GetMethod("RaiseLanguageDependent",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(dashboard,null);
                Draw(root,1040,700,Path.Combine(directory,"android-connected.png"));
            }
            dashboard.NavIndex=2; Draw(root,1280,800,Path.Combine(directory,theme+"-themes.png"));
            dashboard.NavIndex=3; Draw(root,1280,800,Path.Combine(directory,theme+"-settings.png"));
            window.Content=null;
            manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        app.Shutdown();
    }
    static void Draw(FrameworkElement root,int width,int height,string path)
    {
        root.Measure(new System.Windows.Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.Render);
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(300)};
        timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);
        Console.WriteLine("PASS product layout "+Path.GetFileName(path));
    }
    static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        { var child=VisualTreeHelper.GetChild(root,i);yield return child;foreach(var nested in Descendants(child))yield return nested; }
    }
    static bool AncestorsVisible(DependencyObject child,DependencyObject stop)
    {
        for(var current=child;current!=null && current!=stop;current=VisualTreeHelper.GetParent(current))
            if(current is UIElement element && element.Visibility!=Visibility.Visible)return false;
        return true;
    }
    private sealed class Store(AppSettings value):ISettingsStore {AppSettings settings=value;public Task<AppSettings>LoadAsync(CancellationToken ct)=>Task.FromResult(settings);public Task SaveAsync(AppSettings value,CancellationToken ct){settings=value;return Task.CompletedTask;}}
    private sealed class Logger:IAppLogger {public void Log(LogLevel l,string m,Exception? e=null){}}
    private sealed class Engine:IVpnEngine {public bool IsRunning=>false;public event EventHandler<string>?Crashed{add{}remove{}}public Task StartAsync(VpnServer s,VpnOptions o,CancellationToken ct)=>Task.CompletedTask;public Task StopAsync(CancellationToken ct)=>Task.CompletedTask;public ValueTask DisposeAsync()=>ValueTask.CompletedTask;}
    private sealed class Proxy:ISystemProxyManager {public bool HasOrphanedBackup=>false;public Task ApplyAsync(int p,IReadOnlyList<string>b,CancellationToken ct)=>Task.CompletedTask;public Task RestoreAsync(CancellationToken ct)=>Task.CompletedTask;}
    private sealed class Verifier:IConnectivityVerifier {public Task<TimeSpan?>VerifyAsync(int p,CancellationToken ct)=>Task.FromResult<TimeSpan?>(null);}
}
