using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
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

internal static partial class ProductVisualChecks
{
    public static void CheckUsageDesign(string directory)
    {
        Directory.CreateDirectory(directory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(directory));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        var log = new Logger();
        var manager = new ConnectionManager(new Engine(), new Proxy(), new Verifier(), log);
        var now = DateTimeOffset.Now;
        const long mb = 1024 * 1024;
        var usage = new UsageHistory {
            Days = Enumerable.Range(0,30).Select(i => new UsageDay(UsageHistory.Key(now.AddDays(-i)), (300 + (i * 173 % 1300)) * mb, (40 + i * 13 % 180) * mb)).ToArray(),
            HoursToday = Enumerable.Range(0,now.Hour+1).Select(i => new UsageDay(UsageHistory.HourKey(now.Date.AddHours(i)), (i * 43 % 300) * mb, (i * 7 % 55) * mb)).ToArray()
        };
        var source = new SubscriptionSource { Id="usage-test-source", Name="اشتراک ۳", Kind=SubscriptionKind.Url, Value="https://example.invalid/sub" };
        var servers = Enumerable.Range(0,13).Select(i => new VpnServer {
            Id="usage-test-"+i,Name=i==0 ? "Germany · Frankfurt" : i==1 ? "Netherlands · Amsterdam" : "Germany · Server "+(i+1),
            CountryCode=i==1?"nl":"de",Host="192.0.2."+(i+1),Port=443,Protocol=i<2?VpnProtocol.WireGuard:VpnProtocol.VLess
        }).ToArray();
        var history = new ConnectionHistory { Sessions=servers.Select((s,i) => new ConnectionRecord(now.AddHours(-2).ToUniversalTime(),now.AddHours(-1).ToUniversalTime(),s.Name,ConnectionEnding.ByRequest,"",100*mb,20*mb)).ToArray() };
        var appUsage = new AppUsageHistory { Days=new[] { new AppUsageDay { Date=AppUsageHistory.Key(now), Apps=new[] {
            new AppUsage("chrome.exe",900*mb,80*mb,900),new AppUsage("telegram.exe",420*mb,70*mb,600),new AppUsage("Code.exe",80*mb,12*mb,300)
        } } } };
        using var coordinator = new SettingsCoordinator(new Store(AppSettings.Default with {
            Usage=usage, AppUsage=appUsage, History=history, Subscriptions=new[]{source}, Language=AppLanguage.Persian, SafetyPreferenceVersion=1
        }));
        coordinator.LoadAsync(default).GetAwaiter().GetResult();
        using var http = new HttpClient();
        var settings = new SettingsViewModel(coordinator,manager,log,new WindowsStartupRegistration(log),new UpdateService(http,log));
        settings.LoadAsync().GetAwaiter().GetResult();
        using var dashboard = new DashboardViewModel(manager,new SubscriptionServerProvider(http,log),new QueueHealth(),coordinator,log,settings,new SubscriptionsViewModel(coordinator,log));
        typeof(DashboardViewModel).GetField("_settings",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(dashboard,coordinator.Current);
        var rows = (List<ServerRowViewModel>)typeof(DashboardViewModel).GetField("_allRows",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(dashboard)!;
        rows.AddRange(servers.Select(s=>new ServerRowViewModel(s){SourceId=source.Id}));
        void Call(string method, params object[] args) => typeof(DashboardViewModel).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(dashboard,args);
        void Check(bool value,string message) { if(!value)throw new Exception(message);Console.WriteLine("PASS "+message); }
        void Populate() { Call("ShowUsage",usage,now);Call("ShowServerUsage",history,now);Call("ShowAppUsage",appUsage,now); }
        string Format(long bytes)=>ByteSize.Number(bytes)+" "+ByteSize.Unit(bytes);
        Strings.Use(AppLanguage.Persian);
        Populate();
        Check(dashboard.UsageBars.All(b=>b.DownloadedText.Length>0 && b.UploadedText.Length>0 && b.TotalText.Length>0),"Every chart bar exposes real download, upload and total values");
        Check(dashboard.UsageBars.All(b=>Math.Abs(b.DownloadHeight+b.UploadHeight-b.Height)<0.001),"Stacked chart preserves measured download/upload proportions");
        Check(dashboard.TopServers.Count==12 && dashboard.TopServers.All(r=>r.PercentText==Strings.Format("Usage.Percent","8")),"Server shares include all thirteen recorded configurations, beyond the twelve visible rows");
        Check(dashboard.TopServers.First().Protocol=="WG" && dashboard.TopServers.First().Country.Length>0,"Usage configuration rows expose WG tags and actual countries");
        var empty = new ServerUsageRowViewModel("zero",0,TimeSpan.FromMinutes(1),1,100,100,1,null);
        Check(empty.Share==0 && empty.PercentText==Strings.Format("Usage.Percent","0"),"Zero-byte sessions have zero share and no invented traffic bar");
        dashboard.SetAppUsageDaysCommand.Execute("0");
        Check(dashboard.AppUsageDays==7,"Invalid usage range is ignored");
        dashboard.SetAppUsageDaysCommand.Execute("30");
        Check(dashboard.UsagePeriodTotal==Format(usage.OverLast(30,now).Total) && dashboard.UsageAverage==Format(usage.OverLast(30,now).Total/30),"Period summary and daily average include every day in the selected range");
        dashboard.SetAppUsageDaysCommand.Execute("1");
        Check(dashboard.UsageBars.Count==24 && dashboard.UsagePeakLabel==Strings.Get("Usage.BusiestHour") && dashboard.UsageAverageLabel==Strings.Get("Usage.HourlyAverage"),"Today switches to hourly bars and correct hourly labels");
        Check(dashboard.UsageBars.Count(b=>b.ShowLabel)<=7,"Dense hourly chart keeps date labels readable");
        var state = dashboard.TrayState();
        Check(state.Groups.Single().Protocols=="VLESS / WG" && state.Groups.Single().Countries.Length>0 && state.Groups.SelectMany(g=>g.Servers).All(s=>s.Protocol.Length>0),"Tray groups and configurations carry protocol tags and countries without changing subscription names");
        var previousContext=SynchronizationContext.Current;
        using(var tray=new TrayPresence(log){StateProvider=()=>state})
        {
            typeof(TrayPresence).GetMethod("Populate",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(tray,null);
            var menu=(System.Windows.Forms.ToolStripMenuItem)typeof(TrayPresence).GetField("_serversItem",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(tray)!;
            var group=menu.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().Single();
            string? requested=null;tray.ServerRequested+=(_,id)=>requested=id;
            group.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().First().PerformClick();
            Check(requested==servers[0].Id,"Tagged tray menu retains the exact configuration identifier on click");
            void Snapshot(System.Windows.Forms.ToolStripDropDown drop,string file)
            {
                drop.CreateControl();drop.PerformLayout();drop.Size=drop.GetPreferredSize(System.Drawing.Size.Empty);
                using var bmp=new System.Drawing.Bitmap(drop.Width,drop.Height);
                drop.DrawToBitmap(bmp,new System.Drawing.Rectangle(0,0,bmp.Width,bmp.Height));
                bmp.Save(Path.Combine(directory,file),System.Drawing.Imaging.ImageFormat.Png);
            }
            Snapshot(menu.DropDown,"tray-groups.png");Snapshot(group.DropDown,"tray-configurations.png");
        }
        SynchronizationContext.SetSynchronizationContext(previousContext);
        dashboard.NavIndex=1;
        AppTheme.Apply("ocean",null);
        var window=new MainWindow { DataContext=dashboard };
        var root=(FrameworkElement)window.Content;
        var scroll=(ScrollViewer)window.FindName("UsageScroll");
        var bindingMessages=new StringWriter();
        var bindingListener=new System.Diagnostics.TextWriterTraceListener(bindingMessages);
        System.Diagnostics.PresentationTraceSources.DataBindingSource.Switch.Level=System.Diagnostics.SourceLevels.Error;
        System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Add(bindingListener);
        foreach(var language in new[]{AppLanguage.Persian,AppLanguage.English})
        {
            Strings.Use(language);
            CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(language==AppLanguage.Persian?"fa-IR":"en-US");
            root.FlowDirection=language==AppLanguage.Persian?System.Windows.FlowDirection.RightToLeft:System.Windows.FlowDirection.LeftToRight;
            dashboard.SetAppUsageDaysCommand.Execute("7");Populate();
            scroll.ScrollToTop();
            Draw(root,1280,860,Path.Combine(directory,$"usage-{language}.png"));
            Check(((TextBlock)window.FindName("UsagePeriodValue")).Text==dashboard.UsagePeriodTotal,"Visible summary uses measured usage in "+language);
            Draw(root,980,720,Path.Combine(directory,$"usage-{language}-narrow.png"));
            var page=(FrameworkElement)window.FindName("UsagePage");
            Check(page.ActualWidth<=scroll.ViewportWidth+1,"Usage layout fits the minimum window width in "+language);
            scroll.ScrollToVerticalOffset(620);Draw(root,1280,860,Path.Combine(directory,$"usage-{language}-configurations.png"));
            scroll.ScrollToBottom();Draw(root,1280,860,Path.Combine(directory,$"usage-{language}-apps.png"));
            dashboard.SetAppUsageDaysCommand.Execute("30");scroll.ScrollToTop();Draw(root,1280,860,Path.Combine(directory,$"usage-{language}-month.png"));
            dashboard.SetAppUsageDaysCommand.Execute("1");Draw(root,1280,860,Path.Combine(directory,$"usage-{language}-hours.png"));
        }
        usage=UsageHistory.Empty;history=ConnectionHistory.Empty;appUsage=AppUsageHistory.Empty;Populate();scroll.ScrollToTop();
        Draw(root,980,720,Path.Combine(directory,"usage-empty.png"));
        Check(!dashboard.HasUsage && !dashboard.HasServerUsage && !dashboard.HasAppUsage,"Empty usage shows an honest empty state for all sections");
        System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Remove(bindingListener);
        File.WriteAllText(Path.Combine(directory,"binding-errors.log"),bindingMessages.ToString());
        Check(!bindingMessages.ToString().Contains("property not found",StringComparison.OrdinalIgnoreCase),"Compiled usage page has no missing view-model binding properties");
        window.Content=null;window.Close();app.Shutdown();
    }
}
