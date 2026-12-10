using System.IO;
using System.Net.Http;
using System.Reflection;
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
    public static void CheckReportedBugs(string directory)
    {
        Directory.CreateDirectory(directory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR",Path.GetFullPath(directory));
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source=new Uri("/nexora;component/theme/dark.xaml",UriKind.Relative) });
        Strings.Use(AppLanguage.Persian);
        var logger=new Logger();
        var manager=new ConnectionManager(new Engine(),new Proxy(),new Verifier(),logger);
        manager.UpdateSettings(AppSettings.Default with { Mode=TunnelMode.SystemProxy,AutoReconnect=false });
        using var coordinator=new SettingsCoordinator(new Store(AppSettings.Default with { Language=AppLanguage.Persian,SafetyPreferenceVersion=1 }));
        coordinator.LoadAsync(default).GetAwaiter().GetResult();
        using var http=new HttpClient();
        var settings=new SettingsViewModel(coordinator,manager,logger,new WindowsStartupRegistration(logger),new UpdateService(http,logger));
        settings.LoadAsync().GetAwaiter().GetResult();
        using var dashboard=new DashboardViewModel(manager,new SubscriptionServerProvider(http,logger),new QueueHealth(),coordinator,logger,settings,new SubscriptionsViewModel(coordinator,logger));
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var wgImported=ConfigTextExtractor.Extract(ImportProtocolAuditChecks.WireGuardProfile).Links.Single();
        ShareLinkParser.TryParse(wgImported,out var wgServer,out _);
        var editor=new Nexora.App.Views.ConfigEditorWindow(wgServer!);
        var alias=(System.Windows.Controls.TextBox)editor.FindName("AliasBox");
        string aliasBefore=alias.Text;
        ((System.Windows.Controls.TextBox)editor.FindName("LinkBox")).Text="trojan://different@example.invalid:443#DifferentProtocol";
        typeof(Nexora.App.Views.ConfigEditorWindow).GetMethod("OnReadLinkClicked",flags)!.Invoke(editor,new object[]{editor,new RoutedEventArgs()});
        if(alias.Text!=aliasBefore) throw new Exception("A different protocol was flattened into the original editor");
        Console.WriteLine("PASS The editor rejects a different protocol without changing the original configuration fields");
        ((System.Windows.Controls.TextBox)editor.FindName("CredentialBox")).Text="invalid-key";
        typeof(Nexora.App.Views.ConfigEditorWindow).GetMethod("OnSaveClicked",flags)!.Invoke(editor,new object[]{editor,new RoutedEventArgs()});
        if(editor.ResultLink.Length>0) throw new Exception("An invalid WireGuard key was saved from the editor");
        Console.WriteLine("PASS The editor validates rebuilt protocol links before reporting a successful save");
        editor.Close();
        typeof(DashboardViewModel).GetField("_exitCheckedFor",flags)!.SetValue(dashboard,ConnectionState.Disconnected);
        ((DispatcherTimer)typeof(DashboardViewModel).GetField("_proxyGuard",flags)!.GetValue(dashboard)!).Stop();
        void Assert(bool condition,string message) { if(!condition) throw new Exception(message);Console.WriteLine("PASS "+message); }
        void Lookup(Func<int,CancellationToken,Task<ExitAddress>> lookup) => typeof(DashboardViewModel).GetField("_exitLookup",flags)!.SetValue(dashboard,lookup);
        Task CheckExit(bool restart=false) => (Task)typeof(DashboardViewModel).GetMethod("CheckExitAddressAsync",flags)!.Invoke(dashboard,new object[]{restart})!;
        void Finish(Task task) {PumpUntil(()=>task.IsCompleted);task.GetAwaiter().GetResult();}
        Lookup((_,_)=>Task.FromResult(new ExitAddress("203.0.113.7","de")));
        dashboard.IsExitVisible=true;Finish(CheckExit());
        Assert(dashboard.ExitAddressText=="203.0.113.7","An initial successful lookup displays the IP");
        Lookup((_,_)=>Task.FromResult(new ExitAddress("","")));Finish(CheckExit());
        Assert(dashboard.ExitAddressText=="203.0.113.7" && dashboard.ExitCountry==Countries.DisplayName("de"),
            "An empty periodic IP response preserves the last confirmed IP and country");
        Lookup((_,_)=>Task.FromException<ExitAddress>(new HttpRequestException("Synthetic temporary outage")));Finish(CheckExit());
        Assert(dashboard.ExitAddressText=="203.0.113.7" && !dashboard.IsCheckingExit,
            "A temporary IP service failure does not alternate the display with unknown");
        var stale=new TaskCompletionSource<ExitAddress>(TaskCreationOptions.RunContinuationsAsynchronously);
        Lookup((_,_)=>stale.Task);var old=CheckExit();
        Assert(dashboard.ExitAddressText=="203.0.113.7","Background refresh preserves the visible IP while waiting");
        Lookup((_,_)=>Task.FromResult(new ExitAddress("203.0.113.8","de")));Finish(CheckExit(true));
        stale.SetResult(new ExitAddress("203.0.113.9","ir"));Finish(old);
        Assert(dashboard.ExitAddress=="203.0.113.8","A stale canceled IP request cannot overwrite the latest result");
        var uncooperative = new TaskCompletionSource<ExitAddress>(TaskCreationOptions.RunContinuationsAsynchronously);
        Lookup((_,_)=>uncooperative.Task);
        var bounded = CheckExit();
        Finish(bounded);
        Assert(!dashboard.IsCheckingExit && dashboard.ExitAddress == "203.0.113.8",
            "An IP provider that ignores cancellation releases checking within the request budget and preserves the confirmed IP");
        uncooperative.SetResult(new ExitAddress("203.0.113.99","ir"));
        int networkQueries=0;
        Lookup((_,_)=>{networkQueries++;return Task.FromResult(new ExitAddress("203.0.113.8","de"));});
        for(int i=0;i<20;i++) typeof(DashboardViewModel).GetMethod("OnNetworkAddressChanged",flags)!.Invoke(dashboard,new object?[]{null,EventArgs.Empty});
        PumpUntil(()=>networkQueries==1 && !(bool)typeof(DashboardViewModel).GetField("_exitNetworkRefreshPending",flags)!.GetValue(dashboard)!);
        Assert(networkQueries==1 && dashboard.ExitAddress=="203.0.113.8","A burst of network notifications triggers one lookup without blanking the IP");
        typeof(DashboardViewModel).GetMethod("RefreshExitAddressIfSettled",flags)!.Invoke(dashboard,new object[]{ConnectionState.Preparing});
        Assert(dashboard.ExitAddress.Length==0,"A real tunnel transition clears the previous route's IP");

        var server=new VpnServer { Id="remembered-working",Name="Saved working configuration",Host="example.invalid",Port=443,Protocol=VpnProtocol.Trojan,Credential="synthetic" };
        var rows=(List<ServerRowViewModel>)typeof(DashboardViewModel).GetField("_allRows",flags)!.GetValue(dashboard)!;
        var row=new ServerRowViewModel(server);rows.Add(row);dashboard.Servers.Add(row);dashboard.SelectedServer=row;
        Lookup((_,_)=>Task.FromResult(new ExitAddress("203.0.113.8","de")));
        Finish(manager.ConnectAsync(server,default));
        Finish(manager.DisconnectAsync(default));
        dashboard.SelectedServer=null;
        Finish(dashboard.ToggleConnectionCommand.ExecuteAsync(null));
        Assert(manager.State==ConnectionState.Connected && manager.Snapshot.Server?.Id==server.Id && dashboard.SelectedServer?.Server.Id==server.Id,
            "Connect after disconnect restores the last working configuration even if WPF cleared selection");
        typeof(DashboardViewModel).GetMethod("OnSnapshotChanged",flags)!.Invoke(dashboard,new object?[]{manager,manager.Snapshot with { TrafficVerified=false,IsCheckingTraffic=false }});
        Assert(dashboard.StatusText==Strings.Get("Status.Connected") && dashboard.StatusDetail==row.Name,
            "A ready connection does not show a proxy error or advise replacing a working subscription when probe sites fail");
        var window=new MainWindow { DataContext=dashboard,Width=1280,Height=800 };
        Draw((FrameworkElement)window.Content,1280,800,Path.Combine(directory,"connection-and-stable-ip.png"));
        Finish(manager.DisconnectAsync(default));
        Finish(manager.DisposeAsync().AsTask());
        window.Content=null;window.QuitNow();app.Shutdown();
    }
}
