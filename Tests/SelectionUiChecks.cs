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
        var effective = AppSettings.Default with { Mode=TunnelMode.SystemProxy, SplitTunnelEnabled=false };
        check(effective.ToVpnOptions().EquivalentForConnection((effective with {FakeDns=true,
            SplitTunnelBypassApps=new[]{"inactive.exe"}}).ToVpnOptions()),
            "Disabled TUN features and disabled split-tunnel lists do not create a false reconnect warning in proxy mode");
        check(!(effective with {Mode=TunnelMode.Tun}).ToVpnOptions().EquivalentForConnection((effective with {Mode=TunnelMode.Tun,KillSwitch=!effective.KillSwitch}).ToVpnOptions()),
            "Disabling an active TUN safety option still requires reconnection");
        check(effective.ToVpnOptions().KillSwitch && !effective.ToVpnOptions()
                .EquivalentForConnection((effective with { KillSwitch = false }).ToVpnOptions()),
            "The default kill switch works in proxy mode and changing it requires reconnection");
        check(AppSettings.Default.CloseBehaviour==CloseBehaviour.MinimiseToTray, "Fresh settings close to the tray by default");
        foreach(var layout in Enum.GetValues<ServerListLayout>())
        {
            settings.ServerLayout=layout;
            check(coordinator.Current.ServerListLayout==layout,"Server layout applies and persists immediately: "+layout);
        }
        var a = new VpnServer { Id="select-a",Name="A",Host="192.0.2.1",Port=443,Protocol=VpnProtocol.Trojan,Credential="synthetic" };
        var b = a with { Id="select-b",Name="B" };
        var rows=(List<ServerRowViewModel>)typeof(DashboardViewModel).GetField("_allRows",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(dashboard)!;
        var manual = new SubscriptionSource { Id = "card-manual", Name = "manual", Kind = SubscriptionKind.Manual, Value = "", FromSubscription = dashboard.IsSubscription };
        coordinator.UpdateAsync(current => current with { Subscriptions = new[] { manual } }).GetAwaiter().GetResult();
        var pingRow = new ServerRowViewModel(a) { SourceId = manual.Id };
        rows.Add(pingRow);
        dashboard.SelectSourceCommand.Execute(manual.Id);
        dashboard.PingOneCommand.ExecuteAsync(pingRow).GetAwaiter().GetResult();
        check(healthChecker.Calls==1 && pingRow.LatencyText.StartsWith("42 ") && engine.Started==0,"Single ping command displays latency using only the health checker");
        dashboard.RefreshServersCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        check(healthChecker.Calls==2 && pingRow.LatencyMilliseconds==42 && engine.Started==0,"Bulk ping checks saved configurations without fetching subscriptions or starting a VPN");
        var source=new SubscriptionSource {Id="card-sub",Name="subscription",Kind=SubscriptionKind.Url,FromSubscription=dashboard.IsSubscription,Value="https://example.invalid/sub",Info=new(){AccountName="demo-account",RemainingBytes=1024*1024*1024,ExpiresUtc=DateTimeOffset.UtcNow.AddDays(83)}};
        coordinator.UpdateAsync(current=>current with {Subscriptions=new[]{source,manual}}).GetAwaiter().GetResult();
        var summary=new ServerRowViewModel(a with {Id="summary",Name="🧍🏻: demo-account | ⏳: 83 𝐃𝐀𝐘 | 🔋: 41.11 GB"}){SourceId=source.Id};
        var subRow=new ServerRowViewModel(a with {Id="actual-sub",Name="Germany1"}){SourceId=source.Id};
        rows.Add(summary);rows.Add(subRow);
        int restarts = 0;
        settings.RestartRequested += (_, _) => { restarts++; check(coordinator.Current.TranslateServerNames == settings.TranslateServerNames, "Translation preference is persisted before mandatory restart"); };
        settings.TranslateServerNames=!settings.TranslateServerNames;
        check(restarts == 0 && coordinator.Current.TranslateServerNames == settings.TranslateServerNames, "Changing name translation persists without restarting");
        var notice = new ServerRowViewModel(a with { Id="disabled", Name="سرویس شما غیرفعال شده است، به پشتیبانی پیام دهید." }) {SourceId=source.Id};
        rows.Add(notice);
        dashboard.SelectSourceCommand.Execute(source.Id);
        check(dashboard.SubscriptionCards.Count==1 && dashboard.SubscriptionCards[0].Tag == "demo-account" && dashboard.Servers.Any(r=>r.Server.Id==subRow.Server.Id) && !dashboard.Servers.Contains(summary),"Subscription card uses the provider title when the source has a generated name");
        check(dashboard.Servers.Contains(notice) && !notice.IsLocation, "Disabled-service configuration stays visible without being treated as a usable location");
        check(dashboard.SourceFilters.Single(f => f.SourceId == source.Id).Count == 1,
            "Subscription chips count usable configs and exclude account counters and service notices");
        dashboard.SelectSourceCommand.Execute(manual.Id);
        check(!dashboard.HasSubscriptionCards,"Manual configuration groups hide the subscription card");
        var tray = dashboard.TrayState();
        check(tray.Groups.Any(g => g.Name == "demo-account" && g.Servers.Any(s => s.Id == subRow.Server.Id)) &&
            tray.Groups.Any(g => g.Name == manual.Name) && tray.Groups.SelectMany(g => g.Servers).Any(s => s.Id == a.Id),
            "Tray includes every subscription and personal configs regardless of the visible source filter");
        check(!tray.Groups.SelectMany(g => g.Servers).Any(s => s.Id == notice.Server.Id || s.Id == summary.Server.Id),
            "Tray excludes subscription metadata and service notices from connectable servers");
        for (int i = 1; i <= 65; i++) rows.Add(new ServerRowViewModel(a with { Id = "tray-page-" + i, Name = "Server " + i }) { SourceId = manual.Id });
        var previousContext = SynchronizationContext.Current;
        using (var presence = new TrayPresence(logger) { StateProvider = dashboard.TrayState })
        {
            string? requestedServer = null, requestedMode = null;
            presence.ServerRequested += (_, id) => requestedServer = id;
            presence.ModeRequested += (_, mode) => requestedMode = mode;
            typeof(TrayPresence).GetMethod("Populate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(presence, null);
            var menu = (System.Windows.Forms.ToolStripMenuItem)typeof(TrayPresence).GetField("_serversItem", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(presence)!;
            var group = menu.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().Single(i => i.Text == manual.Name);
            var pages = group.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().ToArray();
            var last = pages[2].DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().Last();
            check(last.Text.StartsWith(Nexora.App.Localization.Strings.Format("Tray.ConfigTag", 66)) &&
                !last.ToolTipText.Contains("Server 65"), "Tray entries show a numbered tag and keep the provider name out of the tooltip");
            last.PerformClick();
            check(pages.Length == 3 && requestedServer == "tray-page-65", "Tray pages preserve access to configurations beyond the first thirty");
            var modes = (System.Windows.Forms.ToolStripMenuItem)typeof(TrayPresence).GetField("_modeItem", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(presence)!;
            var choices = modes.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().ToArray();
            choices[1].PerformClick();
            check(choices.Length == 2 && choices[0].Checked && !choices[1].Checked && requestedMode == "tun",
                "Tray exposes checked proxy/whole-system choices and sends the selected mode");
        }
        SynchronizationContext.SetSynchronizationContext(previousContext);
        dashboard.SelectSourceCommand.Execute(null);
        check(dashboard.Servers.Count == 0 && !dashboard.HasSubscriptionCards,
            "All hides both the subscription cards and configuration rows");
        settings.TranslateServerNames=true;
        settings.ConfirmPresentationChange = _ => false;
        var originalTranslation = settings.TranslateServerNames;
        settings.TranslateServerNames = !originalTranslation;
        check(settings.TranslateServerNames == originalTranslation && coordinator.Current.TranslateServerNames == originalTranslation,
            "Rejecting translation confirmation restores the toggle without changing saved settings");
        bool originalPersian = settings.IsPersian;
        settings.IsPersian = !originalPersian;
        check(settings.IsPersian == originalPersian, "Rejecting language confirmation preserves the live language");
        settings.ConfirmPresentationChange = _ => true;
        int beforeLanguage = restarts;
        var languageBefore = Nexora.App.Localization.Strings.Current.Language;
        settings.IsPersian = !settings.IsPersian;
        check(restarts == beforeLanguage && coordinator.Current.Language == (settings.IsPersian ? AppLanguage.Persian : AppLanguage.English)
            && Nexora.App.Localization.Strings.Current.Language == coordinator.Current.Language, "Language is saved and applied to the live interface without restart");
        ServerRowViewModel.Translate=true;
        dashboard.SelectedServer = new ServerRowViewModel(a);
        check(engine.Started == 0, "Selecting a disconnected server starts no engine");
        manager.UpdateSettings(coordinator.Current);
        manager.ConnectAsync(a,default).GetAwaiter().GetResult();
        dashboard.State = ConnectionState.Connected;
        var activeSettings = coordinator.Current;
        coordinator.UpdateAsync(current=>current with {FragmentTls=!activeSettings.FragmentTls}).GetAwaiter().GetResult();
        typeof(DashboardViewModel).GetMethod("RefreshReconnectRequirement",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(dashboard,null);
        check(dashboard.NeedsReconnect,"Changing an active connection option displays the reconnect banner");
        coordinator.UpdateAsync(current=>current with {FragmentTls=activeSettings.FragmentTls}).GetAwaiter().GetResult();
        typeof(DashboardViewModel).GetMethod("RefreshReconnectRequirement",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(dashboard,null);
        check(!dashboard.NeedsReconnect,"Returning an option to the active session value clears the reconnect banner");
        dashboard.SelectedServer = new ServerRowViewModel(b);
        check(engine.Started == 1 && manager.Snapshot.Server?.Id == a.Id && engine.IsRunning, "Selecting a different server preserves the active tunnel");
        check(dashboard.SelectedServer.Server.Id == b.Id && dashboard.ConnectButtonText == Nexora.App.Localization.Strings.Get("Transfer.ConnectSelected"), "Selected server and connected server stay separate with an explicit connection action");
        dashboard.ToggleFromTrayAsync().GetAwaiter().GetResult();
        check(manager.State == ConnectionState.Disconnected && engine.Started == 1,
            "Tray Disconnect stops the active server even when a different server is selected");
        dashboard.State = ConnectionState.Disconnected;
        dashboard.ConnectFromTrayAsync(subRow.Server.Id).GetAwaiter().GetResult();
        check(manager.Snapshot.Server?.Id == subRow.Server.Id && dashboard.SelectedSourceId == source.Id,
            "Tray connects a server from a different subscription and selects that subscription");
        int beforeTrayConnect = engine.Started;
        dashboard.State = ConnectionState.Connected;
        dashboard.ConnectFromTrayAsync(subRow.Server.Id).GetAwaiter().GetResult();
        check(engine.Started == beforeTrayConnect, "Choosing the already connected tray server does not reconnect");
        dashboard.SelectedServer = new ServerRowViewModel(b);
        dashboard.ReconnectCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        check(engine.Started == beforeTrayConnect + 1 && manager.Snapshot.Server?.Id == subRow.Server.Id &&
            dashboard.SelectedServer.Server.Id == b.Id,
            "Applying settings reconnects the active server and preserves the pending server selection");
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
