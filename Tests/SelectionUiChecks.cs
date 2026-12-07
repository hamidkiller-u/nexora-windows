using System.Net.Http;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Startup;
using Nexora.Infrastructure.Update;

internal static class SelectionUiChecks
{
    // Runs on Main's STA thread. Timers are disposed without starting the application's event loop.
    internal static void Run(Action<bool,string> check)
    {
        var logger = new Logger();
        var engine = new Engine(); var proxy = new Proxy();
        var manager = new ConnectionManager(engine, proxy, new Verifier(), logger);
        manager.UpdateSettings(AppSettings.Default with { AutoReconnect = false, Mode = TunnelMode.SystemProxy });
        using var coordinator = new SettingsCoordinator(new Store());
        coordinator.LoadAsync(default).GetAwaiter().GetResult();
        using var http = new HttpClient();
        var settings = new SettingsViewModel(coordinator, manager, logger, new WindowsStartupRegistration(logger), new UpdateService(http,logger));
        var subscriptions = new SubscriptionsViewModel(coordinator,logger);
        settings.LoadAsync().GetAwaiter().GetResult();
        check(settings.IsThemeUnchanged("ocean"), "Clicking the unchanged active theme is a no-op");
        settings.Appearance.ButtonShape = ConnectButtonShape.Square;
        check(!settings.IsThemeUnchanged("ocean"), "An active theme can restore a customised shape");
        settings.ChooseThemeCommand.Execute("android");
        check(settings.IsPreviewingTheme && settings.Appearance.ButtonShape == ConnectButtonShape.Ring, "Android theme previews its distinct ring layout");
        settings.ThemeShapesToo = false;
        check(settings.Appearance.ButtonShape == ConnectButtonShape.Square, "Colour-only preview preserves the shape before preview");
        settings.ThemeShapesToo = true; settings.ThemeShapesToo = false; settings.ThemeShapesToo = true;
        check(settings.Appearance.ButtonShape == ConnectButtonShape.Ring && settings.ServerLayout == ServerListLayout.SingleColumn, "Repeated scope toggles consistently apply the candidate theme's shape and layout");
        settings.CancelThemeCommand.Execute(null);
        check(settings.Appearance.ButtonShape == ConnectButtonShape.Square && settings.ThemeKey == "ocean", "Cancel restores the original theme and customised shape");
        settings.ChooseThemeCommand.Execute("android"); settings.AcceptThemeCommand.Execute(null);
        check(settings.IsThemeUnchanged("android") && coordinator.Current.ThemeKey == "android" && coordinator.Current.ServerListLayout == ServerListLayout.SingleColumn,
            "Accept saves theme, shape, spacing and layout together");
        var healthChecker=new Health();
        using var dashboard = new DashboardViewModel(manager, new SubscriptionServerProvider(http,logger), healthChecker, coordinator,logger,settings,subscriptions);
        foreach(var layout in Enum.GetValues<ServerListLayout>())
        {
            settings.ServerLayout=layout;
            check(coordinator.Current.ServerListLayout==layout,"Server layout applies and persists immediately: "+layout);
        }
        var a = new VpnServer { Id="select-a",Name="A",Host="192.0.2.1",Port=443,Protocol=VpnProtocol.Trojan,Credential="synthetic" };
        var b = a with { Id="select-b",Name="B" };
        var rows=(List<ServerRowViewModel>)typeof(DashboardViewModel).GetField("_allRows",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(dashboard)!;
        var pingRow=new ServerRowViewModel(a);rows.Add(pingRow); dashboard.Servers.Add(pingRow);
        dashboard.PingOneCommand.ExecuteAsync(pingRow).GetAwaiter().GetResult();
        check(healthChecker.Calls==1 && pingRow.LatencyText.StartsWith("42 ") && engine.Started==0,"Single ping command displays latency using only the health checker");
        dashboard.RefreshServersCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        check(healthChecker.Calls==2 && pingRow.LatencyMilliseconds==42 && engine.Started==0,"Bulk ping checks saved configurations without fetching subscriptions or starting a VPN");
        var source=new SubscriptionSource {Id="card-sub",Name="subscription",Kind=SubscriptionKind.Url,Value="https://example.invalid/sub",Info=new(){AccountName="demo-account",RemainingBytes=1024*1024*1024,ExpiresUtc=DateTimeOffset.UtcNow.AddDays(83)}};
        var manual=new SubscriptionSource {Id="card-manual",Name="manual",Kind=SubscriptionKind.Manual,Value=""};
        coordinator.UpdateAsync(current=>current with {Subscriptions=new[]{source,manual}}).GetAwaiter().GetResult();
        var summary=new ServerRowViewModel(a with {Id="summary",Name="🧍🏻: demo-account | ⏳: 83 𝐃𝐀𝐘 | 🔋: 41.11 GB"}){SourceId=source.Id};
        var subRow=new ServerRowViewModel(a with {Id="actual-sub",Name="Germany1"}){SourceId=source.Id};
        rows.Add(summary);rows.Add(subRow);
        int restarts = 0;
        settings.RestartRequested += (_, _) => { restarts++; check(coordinator.Current.TranslateServerNames == settings.TranslateServerNames, "Translation preference is persisted before mandatory restart"); };
        settings.TranslateServerNames=!settings.TranslateServerNames;
        check(restarts == 1, "Changing name translation requests a mandatory restart");
        var notice = new ServerRowViewModel(a with { Id="disabled", Name="سرویس شما غیرفعال شده است، به پشتیبانی پیام دهید." }) {SourceId=source.Id};
        rows.Add(notice);
        dashboard.SelectSourceCommand.Execute(source.Id);
        check(dashboard.SubscriptionCards.Count==1 && dashboard.SubscriptionCards[0].Title=="demo-account" && dashboard.Servers.Any(r=>r.Server.Id==subRow.Server.Id) && !dashboard.Servers.Contains(summary),"Subscription card shows account metadata while retaining only real configs in the server list");
        check(dashboard.Servers.Contains(notice) && !notice.IsLocation, "Disabled-service configuration stays visible without being treated as a usable location");
        check(dashboard.SourceFilters.Single(f => f.SourceId == source.Id).Count == 1,
            "Subscription chips count usable configs and exclude account counters and service notices");
        dashboard.SelectSourceCommand.Execute(manual.Id);
        check(!dashboard.HasSubscriptionCards,"Manual configuration groups hide the subscription card");
        dashboard.SelectSourceCommand.Execute(null);
        settings.TranslateServerNames=true;
        int beforeLanguage = restarts;
        var languageBefore = Nexora.App.Localization.Strings.Current.Language;
        settings.IsPersian = !settings.IsPersian;
        check(restarts == beforeLanguage + 1 && coordinator.Current.Language == (settings.IsPersian ? AppLanguage.Persian : AppLanguage.English)
            && Nexora.App.Localization.Strings.Current.Language == languageBefore, "Language is saved and requires restart without mutating the live translation tree");
        ServerRowViewModel.Translate=true;
        dashboard.SelectedServer = new ServerRowViewModel(a);
        check(engine.Started == 0, "Selecting a disconnected server starts no engine");
        manager.ConnectAsync(a,default).GetAwaiter().GetResult();
        dashboard.State = ConnectionState.Connected;
        dashboard.SelectedServer = new ServerRowViewModel(b);
        check(engine.Started == 1 && manager.Snapshot.Server?.Id == a.Id && engine.IsRunning, "Selecting a different server preserves the active tunnel");
        check(dashboard.SelectedServer.Server.Id == b.Id && dashboard.ConnectButtonText == Nexora.App.Localization.Strings.Get("Transfer.ConnectSelected"), "Selected server and connected server stay separate with an explicit connection action");
        manager.DisconnectAsync(default).GetAwaiter().GetResult();
        manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
    private sealed class Store : ISettingsStore { public Task<AppSettings> LoadAsync(CancellationToken ct)=>Task.FromResult(AppSettings.Default); public Task SaveAsync(AppSettings settings,CancellationToken ct)=>Task.CompletedTask; }
    private sealed class Logger : IAppLogger { public void Log(LogLevel level,string message,Exception? e=null){} }
    private sealed class Engine : IVpnEngine {
        public int Started; public bool IsRunning {get;private set;}
        public event EventHandler<string>? Crashed { add{} remove{} }
        public Task StartAsync(VpnServer server,VpnOptions options,CancellationToken ct){Started++;IsRunning=true;return Task.CompletedTask;}
        public Task StopAsync(CancellationToken ct){IsRunning=false;return Task.CompletedTask;}
        public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
    }
    private sealed class Proxy : ISystemProxyManager { public bool HasOrphanedBackup=>false; public Task ApplyAsync(int port,IReadOnlyList<string> bypass,CancellationToken ct)=>Task.CompletedTask; public Task RestoreAsync(CancellationToken ct)=>Task.CompletedTask; }
    private sealed class Verifier : IConnectivityVerifier { public Task<TimeSpan?> VerifyAsync(int port,CancellationToken ct)=>Task.FromResult<TimeSpan?>(TimeSpan.FromMilliseconds(1)); }
    private sealed class Health:IHealthChecker
    {
        public int Calls;
        public Task<ServerHealth> CheckAsync(VpnServer server,CancellationToken token){Calls++;return Task.FromResult(new ServerHealth{ServerId=server.Id,Latency=TimeSpan.FromMilliseconds(42),Status=ServerHealthStatus.Healthy,LastCheckedUtc=DateTimeOffset.UtcNow});}
        public async Task<IReadOnlyList<ServerHealth>> CheckManyAsync(IEnumerable<VpnServer> servers,int concurrency,CancellationToken token){var list=new List<ServerHealth>();foreach(var server in servers)list.Add(await CheckAsync(server,token));return list;}
    }
}
