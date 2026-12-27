using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows.Threading;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Network;
using Nexora.Infrastructure.Startup;
using Nexora.Infrastructure.Update;

internal static class BatchImportChecks
{
    internal static async Task Run(Action<bool,string> check, string? privateSample = null)
    {
        var links = Enumerable.Range(0, 1000).Select(i => $"vless://11111111-1111-4111-8111-111111111111@batch-{i}.example.invalid:443?security=tls#Server-{i}").ToArray();
        var log = new Logger(); var store = new Store();
        using var coordinator = new SettingsCoordinator(store);
        await coordinator.LoadAsync(default);
        var sources = new SubscriptionsViewModel(coordinator, log);
        int notifications = 0; sources.SourcesChanged += (_,_) => notifications++;
        int saves = store.Saves;
        var imported = await sources.AddConfigurationsAsync(links.Concat(links.Take(20)), null, null);
        check(coordinator.Current.Subscriptions.Count == 1 && imported.AddedCount == 1000 &&
            sources.Items.Count == 1 && store.Saves == saves + 1 && notifications == 1,
            "1000 pasted configurations create one group, one settings write and one notification");
        check(SubscriptionParser.Parse(coordinator.Current.Subscriptions.Single().Value).Servers.Count == 1000,
            "All configurations remain readable from the persisted batch group");
        var duplicate = await sources.AddConfigurationsAsync(links, imported.SourceId, imported.Name);
        check(duplicate.AddedCount == 0 && notifications == 1, "Reimporting an existing batch avoids duplicates and refresh storms");
        await Task.WhenAll(sources.AddConfigurationsAsync(new[] { links[0] + "a" }, imported.SourceId, null),
            sources.AddConfigurationsAsync(new[] { links[0] + "b" }, imported.SourceId, null));
        check(coordinator.Current.Subscriptions.Single().ServerCount == 1002, "Concurrent appends use the latest group inside the settings lock");
        var next = await sources.AddConfigurationsAsync(links.Take(2), null, null);
        check(next.SourceId != imported.SourceId && next.Name != imported.Name, "Each new batch gets one uniquely named automatic group");
        string defaultName = "کانفیگ\u200cهای من";
        var first = new SubscriptionSource { Name = defaultName, Kind = SubscriptionKind.Manual, Value = links[0] };
        var second = new SubscriptionSource { Name = defaultName, Kind = SubscriptionKind.Manual, Value = links[1] };
        var custom = first with { Id = "custom", Name = "My named group" };
        var sub = new SubscriptionSource { Kind = SubscriptionKind.Url, Name = defaultName, Value = "https://example.invalid/sub" };
        var old = AppSettings.Default with { Subscriptions = new[] { first, second, custom, sub },
            FavouriteServerIds = new[] { "server@" + second.Id }, LastServerId = "server@" + second.Id };
        var repaired = old.WithConsolidatedManualGroups();
        check(repaired.Subscriptions.Count == 3 && repaired.Subscriptions[0].Id == first.Id && repaired.Subscriptions[0].ServerCount == 2 &&
            repaired.Subscriptions.Contains(custom) && repaired.Subscriptions.Contains(sub),
            "Upgrade consolidates legacy duplicate default groups while retaining custom groups and real subscriptions");
        check(ReferenceEquals(repaired, repaired.WithConsolidatedManualGroups()), "Legacy group repair runs only once");
        check(repaired.FavouriteServerIds.Single() == "server@" + first.Id && repaired.LastServerId == "server@" + first.Id,
            "Group repair retains favourite and selected server identities");
        string value = privateSample ?? string.Join("\r\n", links.Take(20));
        var extracted = ConfigTextExtractor.Extract(value);
        check(extracted.Links.Count > 1 && extracted.Rejected.Count == 0, "The bulk input is parsed without losing valid configuration links");
        await OnDispatcher(() => VerifyUi(check, value, extracted.Links.Count, privateSample == null, links));
    }

    private static async Task VerifyUi(Action<bool,string> check, string value, int expectedCount, bool checkBase64, string[] links)
    {
        var log = new Logger();
        using var handler = new NoNetwork(); using var http = new HttpClient(handler);
        var manager = new ConnectionManager(new Engine(), new Proxy(), new Verifier(), log);
        using var uiCoordinator = new SettingsCoordinator(new Store()); await uiCoordinator.LoadAsync(default);
        var settings = new SettingsViewModel(uiCoordinator, manager, log, new WindowsStartupRegistration(log), new UpdateService(http,log));
        await settings.LoadAsync();
        var uiSources = new SubscriptionsViewModel(uiCoordinator,log);
        using var dashboard = new DashboardViewModel(manager,new SubscriptionServerProvider(http,log),new TcpHealthChecker(log),uiCoordinator,log,settings,uiSources);
        await (Task)typeof(DashboardViewModel).GetMethod("AddTextAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dashboard,new object?[]{value,null})!;
        check(uiCoordinator.Current.Subscriptions.Count == 1 && dashboard.Servers.Count == expectedCount && handler.Requests == 0,
            "The actual paste route creates and displays one group and every server offline");
        if (checkBase64)
        {
            string encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", links.Take(3))));
            await (Task)typeof(DashboardViewModel).GetMethod("AddTextAsync",BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dashboard,new object?[]{encoded,null})!;
            check(uiCoordinator.Current.Subscriptions.Count == 2 && dashboard.Servers.Count == 3,
                "Base64 batches without newlines follow the same grouped import and selected-group display route");
        }
        await uiCoordinator.UpdateAsync(current => current with { Subscriptions = current.Subscriptions.Concat(new[] {
            new SubscriptionSource { Id="offline-url", Name="unavailable", Kind=SubscriptionKind.Url, Value="https://example.invalid/slow" } }).ToArray() });
        var providerField = typeof(DashboardViewModel).GetField("_servers", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((SubscriptionServerProvider)providerField.GetValue(dashboard)!).Sources = uiCoordinator.Current.Subscriptions;
        int beforeRequests = handler.Requests;
        var single = await uiSources.AddConfigurationsAsync(new[] { links[999] }, null, "Immediate config");
        for (int i=0; i<100 && !dashboard.Servers.Any(r => r.SourceId == single.SourceId); i++) await Task.Delay(10);
        check(dashboard.Servers.Any(r => r.SourceId == single.SourceId) && handler.Requests == beforeRequests,
            "Adding a manual config is immediately visible and never refetches existing subscriptions");
        handler.Pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var refresh = dashboard.UpdateOneSubscriptionCommand.ExecuteAsync("offline-url");
        var concurrent = await uiSources.AddConfigurationsAsync(new[] { links[998] }, null, "Added during refresh");
        for(int i=0;i<100 && !dashboard.Servers.Any(r=>r.SourceId==concurrent.SourceId);i++) await Task.Delay(10);
        handler.Pending.SetResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content=new StringContent(links[997]) });
        await refresh;
        check(dashboard.Servers.Any(r=>r.SourceId==concurrent.SourceId),
            "A subscription response cannot erase a manual group added while it was downloading");
        handler.Pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        refresh = dashboard.UpdateOneSubscriptionCommand.ExecuteAsync("offline-url");
        await uiSources.RemoveAsync("offline-url");
        handler.Pending.SetResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content=new StringContent(links[997]) });
        await refresh;
        var allRows=(List<ServerRowViewModel>)typeof(DashboardViewModel).GetField("_allRows", BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(dashboard)!;
        check(allRows.All(r=>r.SourceId!="offline-url") && dashboard.SourceFilters.All(f=>f.SourceId!="offline-url"),
            "A delayed subscription response cannot resurrect a removed subscription");
        handler.Pending=null;
        int networkBefore = handler.Requests;
        await (Task)typeof(DashboardViewModel).GetMethod("AddTextAsync",BindingFlags.Instance|BindingFlags.NonPublic)!
            .Invoke(dashboard,new object?[]{ImportProtocolAuditChecks.WireGuardProfile,"WireGuard single"})!;
        var wgSource=uiCoordinator.Current.Subscriptions.Single(s=>s.Name=="WireGuard single");
        check(wgSource.Kind==SubscriptionKind.Manual && dashboard.Servers.Count==1 && dashboard.Servers.Single().Server.Protocol==VpnProtocol.WireGuard &&
            dashboard.Servers.Single().Server.Source==ServerSource.Manual && !dashboard.HasSubscriptionCards && handler.Requests==networkBefore,
            "Actual WireGuard paste is manual, immediately visible and has no subscription usage card or network requests");
        var diskProfile=Path.Combine(AppPaths.DataDirectory,"wireguard-import.conf");
        await File.WriteAllTextAsync(diskProfile,ImportProtocolAuditChecks.WireGuardProfile);
        await dashboard.ImportDroppedFileAsync(diskProfile);
        var dropped=uiCoordinator.Current.Subscriptions.Single(s=>s.Name=="wireguard-import");
        check(dropped.Kind==SubscriptionKind.Manual && dashboard.Servers.Single().Server.Protocol==VpnProtocol.WireGuard && !dashboard.HasSubscriptionCards && handler.Requests==networkBefore,
            "Dropping a WireGuard conf file uses the same manual import path and never designs a subscription");
        int countBefore=uiCoordinator.Current.Subscriptions.Count;
        foreach(string bad in new[]{"[Interface]\nPrivateKey = invalid\n[Peer]\nPublicKey = invalid\nEndpoint = invalid", "not a configuration", "https://"})
            await (Task)typeof(DashboardViewModel).GetMethod("AddTextAsync",BindingFlags.Instance|BindingFlags.NonPublic)!
                .Invoke(dashboard,new object?[]{bad,null})!;
        check(uiCoordinator.Current.Subscriptions.Count==countBefore && handler.Requests==networkBefore,
            "Invalid WireGuard, plain text and incomplete HTTP do not save a source or fetch an existing subscription");
        foreach(var link in AuditChecks.Samples().Split('\n'))
        {
            check(ShareLinkParser.TryParse(link,out var parsed,out _),"Protocol matrix fixture is valid");
            var result=await uiSources.AddConfigurationsAsync(new[]{link},null,"Protocol "+parsed!.Protocol,notify:false);
            var stored=uiCoordinator.Current.Subscriptions.Single(s=>s.Id==result.SourceId);
            var savedProvider=new SubscriptionServerProvider(http,log){Sources=new[]{stored}};
            var loaded=await savedProvider.GetCachedServersAsync(default);
            check(stored.Kind==SubscriptionKind.Manual && loaded.Single().Protocol==parsed.Protocol && loaded.Single().Source==ServerSource.Manual && handler.Requests==networkBefore,
                "Persisted standalone protocol stays manual and offline: "+parsed.Protocol);
        }
        var beforeEdit=uiCoordinator.Current.Subscriptions.Single(s=>s.Id==wgSource.Id);
        await uiSources.EditAsync(wgSource.Id,"invalid input","Should not save");
        check(uiCoordinator.Current.Subscriptions.Single(s=>s.Id==wgSource.Id)==beforeEdit,"An invalid source edit preserves the previous configuration and name");
        await uiSources.AddAsync("https://case.example.invalid/sub?token=AbC","Case one");
        await uiSources.AddAsync("https://case.example.invalid/sub?token=abc","Case two");
        check(uiCoordinator.Current.Subscriptions.Any(s=>s.Name=="Case one") && uiCoordinator.Current.Subscriptions.Any(s=>s.Name=="Case two"),
            "Subscription tokens and paths remain case-sensitive during duplicate detection");
        var usage=new SubscriptionInfo{AccountName="Saved account",RemainingBytes=1024};
        var stamp=DateTimeOffset.UtcNow;
        await uiCoordinator.UpdateAsync(current=>current with{Subscriptions=current.Subscriptions.Select(s=>s.Id==wgSource.Id?s with{Info=usage,LastUpdatedUtc=stamp,ServerCount=1}:s).ToArray()});
        var unchanged=uiCoordinator.Current.Subscriptions.Single(s=>s.Id==wgSource.Id);
        await uiSources.EditAsync(wgSource.Id,unchanged.Value,"Only renamed");
        var renamed=uiCoordinator.Current.Subscriptions.Single(s=>s.Id==wgSource.Id);
        check(renamed.Info==usage && renamed.LastUpdatedUtc==stamp && renamed.ServerCount==1,
            "Renaming a source preserves its existing usage, count and refresh timestamp");
        await uiSources.EditAsync(wgSource.Id,links[999],"Changed protocol");
        var changed=uiCoordinator.Current.Subscriptions.Single(s=>s.Id==wgSource.Id);
        check(changed.Kind==SubscriptionKind.Manual && changed.Info==null && changed.LastUpdatedUtc==null && changed.ServerCount==1,
            "Changing source contents clears stale subscription usage without losing the correct manual count");
        var removeMethod = typeof(DashboardViewModel).GetMethod("ReloadImportedGroupAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)removeMethod.Invoke(dashboard, new object[] { wgSource.Id })!;
        // Filtering is dispatched asynchronously. Wait for the selected source
        // rather than accidentally connecting a row from the previous filter.
        for (int i = 0; i < 200 && (dashboard.Servers.Count == 0 || dashboard.Servers.Any(r => r.SourceId != wgSource.Id)); i++)
            await Task.Delay(10);
        var deleting = dashboard.Servers.First(r => r.SourceId == wgSource.Id);
        await manager.ConnectAsync(deleting.Server, default);
        dashboard.ConfirmSourceRemoval = _ => false;
        var sourceFilter = dashboard.SourceFilters.Single(f => f.SourceId == wgSource.Id);
        await dashboard.RemoveSourceCommand.ExecuteAsync(sourceFilter);
        check(uiSources.Find(wgSource.Id) != null && manager.Snapshot.Server?.Id == deleting.Server.Id &&
            manager.State == ConnectionState.Connected, "Canceling source deletion preserves the source and its active connection");
        dashboard.ConfirmSourceRemoval = _ => true;
        await dashboard.RemoveSourceCommand.ExecuteAsync(sourceFilter);
        check(uiSources.Find(wgSource.Id) == null && manager.State == ConnectionState.Disconnected,
            "Confirmed deletion disconnects the active configuration before removing its source");
        for (int i = 0; i < 200 && dashboard.Servers.Any(r => r.SourceId == wgSource.Id); i++) await Task.Delay(10);
        check(dashboard.SelectedSourceId == null && dashboard.SourceFilters.Single(f => f.SourceId == null).IsSelected &&
            dashboard.Servers.Count == 0 && !dashboard.HasSubscriptionCards &&
            allRows.Any(row => row.IsLocation) && allRows.All(row => row.SourceId != wgSource.Id),
            "Deleting the selected source returns to an empty All view while preserving the other groups");
        var remainingGroup = dashboard.SourceFilters.First(f => f.SourceId != null && f.Count > 0);
        dashboard.SelectSourceCommand.Execute(remainingGroup.SourceId);
        var survivor = dashboard.Servers.First();
        await manager.ConnectAsync(survivor.Server, default);
        var otherFilter = dashboard.SourceFilters.First(f => f.SourceId != null && f.SourceId != survivor.SourceId);
        await dashboard.RemoveSourceCommand.ExecuteAsync(otherFilter);
        check(manager.State == ConnectionState.Connected && manager.Snapshot.Server?.Id == survivor.Server.Id,
            "Deleting an unrelated source preserves the active connection");
        await manager.DisconnectAsync(default);
        foreach (var remaining in dashboard.SourceFilters.Where(f => f.SourceId != null).ToArray())
            await dashboard.RemoveSourceCommand.ExecuteAsync(remaining);
        check(dashboard.SelectedSourceId == null && dashboard.Servers.Count == 0 && dashboard.SourceFilters.Single().IsSelected,
            "Deleting the last source leaves All selected with a valid empty list");
        await manager.DisposeAsync();
    }

    private static Task OnDispatcher(Func<Task> action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() => {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async () => {
                try { await action(); completion.SetResult(); }
                catch (Exception ex) { completion.SetException(ex); }
                finally { dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
            }));
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
        return completion.Task;
    }
    private sealed class Store : ISettingsStore { public AppSettings Settings = AppSettings.Default; public int Saves;
        public Task<AppSettings> LoadAsync(CancellationToken ct) => Task.FromResult(Settings);
        public Task SaveAsync(AppSettings value,CancellationToken ct) { Settings=value;Saves++;return Task.CompletedTask; } }
    private sealed class Logger : IAppLogger { public void Log(LogLevel l,string m,Exception? e=null) {} }
    private sealed class NoNetwork : HttpMessageHandler { public int Requests; public TaskCompletionSource<HttpResponseMessage>? Pending; protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct) { Requests++; if(Pending != null) return Pending.Task.WaitAsync(ct); throw new InvalidOperationException("Batch import must be offline."); } }
    private sealed class Engine:IVpnEngine {public bool IsRunning=>false;public event EventHandler<string>?Crashed{add{}remove{}}public Task StartAsync(VpnServer s,VpnOptions o,CancellationToken ct)=>Task.CompletedTask;public Task StopAsync(CancellationToken ct)=>Task.CompletedTask;public ValueTask DisposeAsync()=>ValueTask.CompletedTask;}
    private sealed class Proxy:ISystemProxyManager {public bool HasOrphanedBackup=>false;public Task ApplyAsync(int p,IReadOnlyList<string>b,CancellationToken ct)=>Task.CompletedTask;public Task RestoreAsync(CancellationToken ct)=>Task.CompletedTask;}
    private sealed class Verifier:IConnectivityVerifier {public Task<TimeSpan?>VerifyAsync(int p,CancellationToken ct)=>Task.FromResult<TimeSpan?>(null);}
}
