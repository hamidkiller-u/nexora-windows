using System.Diagnostics;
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
using Nexora.App.Views;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Startup;
using Nexora.Infrastructure.Update;
using Application=System.Windows.Application;
using Window=System.Windows.Window;

internal static class TeaserStudio
{
    public static void Record(string directory)
    {
        Directory.CreateDirectory(directory);
        string ff=Environment.GetEnvironmentVariable("NEXORA_FFMPEG")??throw new Exception("Missing ffmpeg path");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/nexora;component/theme/dark.xaml",UriKind.Relative)});
        Strings.Use(AppLanguage.Persian);ServerRowViewModel.Translate=true;
        var saved=AppSettings.Default with {Language=AppLanguage.Persian,ThemeKey="android",ServerListLayout=ServerListLayout.Compact,SafetyPreferenceVersion=1,ConfirmBeforeDisconnect=false,
            Subscriptions=new[]{new SubscriptionSource{Id="studio",Name="اشتراک من",Value="https://example.invalid/sub",Kind=SubscriptionKind.Url,LastUpdatedUtc=DateTimeOffset.UtcNow,Info=new(){AccountName="اشتراک من",TotalBytes=50L*1024*1024*1024,UsedBytes=18L*1024*1024*1024,RemainingBytes=32L*1024*1024*1024,ExpiresUtc=DateTimeOffset.UtcNow.AddDays(22)}}}};
        var log=new Logger();var manager=new ConnectionManager(new Engine(),new Proxy(),new Verifier(),log);
        using var coordinator=new SettingsCoordinator(new Store(saved));coordinator.LoadAsync(default).GetAwaiter().GetResult();
        using var http=new HttpClient();
        var settings=new SettingsViewModel(coordinator,manager,log,new WindowsStartupRegistration(log),new UpdateService(http,log));settings.LoadAsync().GetAwaiter().GetResult();
        using var dashboard=new DashboardViewModel(manager,new SubscriptionServerProvider(http,log),new Health(),coordinator,log,settings,new SubscriptionsViewModel(coordinator,log));
        dashboard.ConnectShape=ConnectButtonShape.Ring;dashboard.ConnectSize=168;dashboard.StatusText="برای اتصال بزنید";dashboard.StatusDetail="سرور خود را انتخاب کنید";
        var all=(List<ServerRowViewModel>)typeof(DashboardViewModel).GetField("_allRows",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(dashboard)!;
        foreach(var (cc,name,proto,ping) in new[]{("de","🇩🇪 Germany1 نیم بها",VpnProtocol.VLess,84),("no","⥽🅽🅾⥼🇳🇴 ایرانسل",VpnProtocol.Trojan,132),("nl","🇳🇱 Netherlands2 همراه اول",VpnProtocol.VMess,118),("fr","🇫🇷 France Premium",VpnProtocol.Shadowsocks,96),("ch","🇨🇭 Switzerland WireGuard",VpnProtocol.WireGuard,154),("gb","🇬🇧 United Kingdom SSH",VpnProtocol.SSH,178)})
        {var row=new ServerRowViewModel(new VpnServer{Id=cc,Name=name,CountryCode=cc,Host="example.invalid",Port=443,Protocol=proto,Credential="synthetic"}){SourceId="studio"};row.ApplyHealth(new(){ServerId=cc,Latency=TimeSpan.FromMilliseconds(ping),Status=ServerHealthStatus.Healthy});all.Add(row);dashboard.Servers.Add(row);}
        dashboard.SelectedServer=dashboard.Servers[0];
        AppTheme.Apply("android",null);
        var window=new MainWindow{DataContext=dashboard,Title="Nexora Studio",Width=1280,Height=820,WindowStartupLocation=WindowStartupLocation.CenterScreen,FlowDirection=System.Windows.FlowDirection.RightToLeft};
        var root=(FrameworkElement)window.Content;
        Process? recorder=null;StreamWriter? recorderLog=null;Window? dialog=null;int step=-1;
        var clock=new Stopwatch();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
        void SettingsGroup(string key)
        {
            dashboard.NavIndex=3;root.UpdateLayout();
            var groups=(StackPanel)window.FindName("SettingsGroups");
            foreach(var exp in Children(groups).OfType<Expander>())exp.IsExpanded=exp.Header is TextBlock text && text.Text==Strings.Get(key);
            groups.BringIntoView();
            foreach(var scroll in Children(root).OfType<ScrollViewer>().Where(v=>v.Content==groups))scroll.ScrollToHome();
        }
        void Save(string name)
        {
            root.UpdateLayout();var bitmap=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);
        }
        window.Loaded+=(_,_)=>
        {
            var start=new ProcessStartInfo(ff){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
            foreach(var arg in new[]{"-y","-f","gdigrab","-framerate","30","-draw_mouse","0","-i","title=Nexora Studio","-t","48","-c:v","libx264","-preset","fast","-crf","18","-pix_fmt","yuv420p","-vf","pad=ceil(iw/2)*2:ceil(ih/2)*2","-threads","4",Path.Combine(directory,"app-recording.mp4")})start.ArgumentList.Add(arg);
            recorderLog=new StreamWriter(Path.Combine(directory,"recording.log"));recorder=Process.Start(start)!;
            recorder.ErrorDataReceived+=(_,e)=>{if(e.Data!=null){lock(recorderLog)recorderLog.WriteLine(e.Data);}};recorder.BeginErrorReadLine();
            clock.Start();timer.Start();
        };
        timer.Tick+=async(_,_)=>
        {
            double seconds=clock.Elapsed.TotalSeconds;
            int current=seconds switch{<5=>0,<9=>1,<16=>2,<22=>3,<28=>4,<33=>5,<37=>6,<43=>7,<47=>8,_=>9};
            if(current==step)return;step=current;
            if(dialog!=null){dialog.Close();dialog=null;}
            if(current==0){dashboard.NavIndex=0;Save("dashboard");}
            if(current==1){dialog=new AddSourceWindow{Owner=window};dialog.Show();Save("dashboard-add");}
            if(current==2){SettingsGroup("Group.Mode");Save("connection-settings");}
            if(current==3){SettingsGroup("Group.Blocking");Save("filter-settings");}
            if(current==4){SettingsGroup("Group.Split");Save("route-settings");}
            if(current==5){SettingsGroup("Group.Dns");Save("dns-settings");}
            if(current==6){SettingsGroup("Group.Startup");Save("startup-settings");}
            if(current==7){dashboard.NavIndex=2;root.UpdateLayout();((FrameworkElement)window.FindName("ServerLayoutPicker")).BringIntoView();Save("themes-settings");}
            if(current==8){dashboard.NavIndex=0;settings.ServerLayout=ServerListLayout.TwoColumns;await dashboard.RefreshServersCommand.ExecuteAsync(null);Save("dashboard-cards");}
            if(current==9){timer.Stop();if(recorder!=null){await recorder.WaitForExitAsync();recorderLog?.Dispose();if(recorder.ExitCode!=0)throw new Exception("Recording failed");}window.Content=null;window.Close();await manager.DisposeAsync();app.Shutdown();}
        };
        window.Show();app.Run();
        Console.WriteLine("PASS recorded actual Nexora window, settings sections and add dialog with synthetic subscription data; no network changes.");
    }
    static IEnumerable<DependencyObject> Children(DependencyObject root)
    {for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);yield return child;foreach(var nested in Children(child))yield return nested;}}
    private sealed class Store(AppSettings value):ISettingsStore{AppSettings settings=value;public Task<AppSettings>LoadAsync(CancellationToken ct)=>Task.FromResult(settings);public Task SaveAsync(AppSettings value,CancellationToken ct){settings=value;return Task.CompletedTask;}}
    private sealed class Logger:IAppLogger{public void Log(LogLevel l,string m,Exception?e=null){}}
    private sealed class Engine:IVpnEngine{public bool IsRunning=>false;public event EventHandler<string>?Crashed{add{}remove{}}public Task StartAsync(VpnServer s,VpnOptions o,CancellationToken ct)=>Task.CompletedTask;public Task StopAsync(CancellationToken ct)=>Task.CompletedTask;public ValueTask DisposeAsync()=>ValueTask.CompletedTask;}
    private sealed class Proxy:ISystemProxyManager{public bool HasOrphanedBackup=>false;public Task ApplyAsync(int p,IReadOnlyList<string>b,CancellationToken ct)=>Task.CompletedTask;public Task RestoreAsync(CancellationToken ct)=>Task.CompletedTask;}
    private sealed class Verifier:IConnectivityVerifier{public Task<TimeSpan?>VerifyAsync(int p,CancellationToken ct)=>Task.FromResult<TimeSpan?>(null);}
    private sealed class Health:IHealthChecker{public Task<ServerHealth>CheckAsync(VpnServer s,CancellationToken ct)=>Task.FromResult(new ServerHealth{ServerId=s.Id,Latency=TimeSpan.FromMilliseconds(84),Status=ServerHealthStatus.Healthy});public async Task<IReadOnlyList<ServerHealth>>CheckManyAsync(IEnumerable<VpnServer>s,int max,CancellationToken ct){var list=new List<ServerHealth>();foreach(var item in s)list.Add(await CheckAsync(item,ct));return list;}}
}
