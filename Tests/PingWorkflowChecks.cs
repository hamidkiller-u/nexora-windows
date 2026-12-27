using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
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
using TextBox = System.Windows.Controls.TextBox;
using FlowDirection = System.Windows.FlowDirection;

internal static partial class ProductVisualChecks
{
    public static void CheckPingWorkflow(string directory, bool live, AppLanguage language = AppLanguage.Persian)
    {
        Directory.CreateDirectory(directory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(directory));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        Strings.Use(language);
        var logger = new Logger();
        var manager = new ConnectionManager(new Engine(), new Proxy(), new Verifier(), logger);
        using var coordinator = new SettingsCoordinator(new Store(AppSettings.Default with { Language = language,
            ThemeKey = "ocean", SafetyPreferenceVersion = 1, CloseBehaviour = CloseBehaviour.Quit, ServerListLayout = ServerListLayout.TwoColumns }));
        coordinator.LoadAsync(default).GetAwaiter().GetResult();
        var subscriptionHttp = new PingSubscriptionHandler();
        using var http = new HttpClient(subscriptionHttp);
        var settings = new SettingsViewModel(coordinator, manager, logger, new WindowsStartupRegistration(logger), new UpdateService(http, logger));
        settings.LoadAsync().GetAwaiter().GetResult();
        var health = new QueueHealth { Automatic = live };
        using var dashboard = new DashboardViewModel(manager, new SubscriptionServerProvider(http, logger), health, coordinator, logger,
            settings, new SubscriptionsViewModel(coordinator, logger));
        var all = (List<ServerRowViewModel>)typeof(DashboardViewModel).GetField("_allRows", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dashboard)!;
        var testGroup = new SubscriptionSource { Id = "ping-fixtures", Name = "Ping fixtures", Kind = SubscriptionKind.Manual, FromSubscription = dashboard.IsSubscription };
        coordinator.UpdateAsync(current => current with { Subscriptions = new[] { testGroup } }).GetAwaiter().GetResult();
        var rows = Enumerable.Range(1, 40).Select(i => new ServerRowViewModel(new VpnServer {
            Id = "ping-" + i.ToString("00"), Name = "آلمان " + i.ToString("00"), Host = "example.invalid", Port = 443,
            Protocol = VpnProtocol.VLess, Credential = "synthetic", CountryCode = "de" }) { SourceId = testGroup.Id }).ToArray();
        all.AddRange(rows);
        dashboard.SelectSourceCommand.Execute(testGroup.Id);
        int slots = HttpPingHealthChecker.MaxConcurrency;
        AppTheme.Apply("ocean", null);
        var window = new MainWindow { DataContext = dashboard, FlowDirection = language == AppLanguage.Persian ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Width = 1280, Height = 800,
            Title = live ? "Nexora 0.9.10 — UI test" : "Nexora" };
        if (live) { app.Run(window); return; }
        var root = (FrameworkElement)window.Content;
        var list = (ListBox)window.FindName("ServerList");
        void Assert(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS " + message); }
        void SelectRows(int count)
        {
            list.SelectedItems.Clear();
            foreach (var row in dashboard.ServerView.Cast<ServerRowViewModel>().Take(count).ToArray()) list.SelectedItems.Add(row);
            dashboard.SetPingSelection(list.SelectedItems.Cast<ServerRowViewModel>());
        }
        Assert(window.FindName("PingCountInput") == null && window.FindName("SelectTopPingButton") == null && window.FindName("ClearPingSelectionButton") == null,
            "The toolbar has no numeric, top-selection or all-servers controls");
        Draw(root, 1280, 800, Path.Combine(directory, "ping-ready.png"));
        SelectRows(20);
        Assert(list.SelectedItems.Count == 20 && dashboard.PingButtonText.Contains("20"), "Selection shows the exact ping scope");
        var firstRun = dashboard.RefreshServersCommand.ExecuteAsync(null);
        Assert(health.Starts.SequenceEqual(rows.Take(slots).Select(r => r.Server.Id)) && rows.Count(r => r.IsPinging) == 20 &&
            rows.Take(20).All(r=>r.LatencyText==Strings.Get("Servers.Pinging")),
            "The available workers start together and every selected row immediately shows testing");
        health.Complete(42, rows[1].Server.Id);
        PumpUntil(() => health.Starts.Count == slots + 1);
        Assert(rows[1].LatencyMilliseconds == 42 && !rows[1].IsPinging && rows[0].IsPinging && !firstRun.IsCompleted &&
            dashboard.ServerView.Cast<ServerRowViewModel>().First() == rows[1],
            "A fast second response is ranked immediately while the first server is still stalled");
        health.Complete(420, rows[0].Server.Id);
        PumpUntil(() => health.Starts.Count == slots + 2);
        Assert(health.MaximumActive == slots, "Completed probes refill available slots within the worker limit");
        Draw(root, 1280, 800, Path.Combine(directory, "ping-progress.png"));
        dashboard.CancelPingCommand.Execute(null);
        PumpUntil(() => firstRun.IsCompleted);
        Assert(!dashboard.IsRefreshing && !dashboard.IsBusy && rows.All(r => !r.IsPinging) && health.Starts.Count == slots + 2,
            "Cancel stops all active probes and prevents queued servers from starting");
        Assert(rows[0].LatencyMilliseconds == 420 && rows[1].LatencyMilliseconds == 42 && !rows[2].HasBeenTested,
            "Cancel preserves completed results and leaves untested rows untested");
        Draw(root, 1280, 800, Path.Combine(directory, "ping-canceled.png"));
        SelectRows(15);
        var expected = dashboard.ServerView.Cast<ServerRowViewModel>().Take(15).Select(r => r.Server.Id).ToArray();
        int before = health.Starts.Count;
        var secondRun = dashboard.RefreshServersCommand.ExecuteAsync(null);
        Assert(health.Starts.Skip(before).SequenceEqual(expected.Take(slots)), "The first workers start in captured visible order");
        for (int i = 0; i < 15; i++)
        {
            int index = i;
            PumpUntil(() => health.Starts.Skip(before).Contains(expected[index]));
            health.Complete(100 + i, expected[i]);
            int ms = 100 + i;
            PumpUntil(() => rows.Single(r => r.Server.Id == expected[i]).LatencyMilliseconds == ms);
        }
        PumpUntil(() => secondRun.IsCompleted);
        secondRun.GetAwaiter().GetResult();
        Assert(health.Starts.Skip(before).SequenceEqual(expected) && rows.Where(r => !expected.Contains(r.Server.Id)).All(r => !r.HasBeenTested),
            "Selecting fifteen tests exactly those fifteen, in the visible order captured at start");
        Assert(list.SelectedItems.Count == 15, "Multi-selection survives incremental ranking moves");
        Assert(dashboard.SelectedSortIndex == 0 && window.FindName("ServerSortOrder") is System.Windows.Controls.ComboBox,
            "The bordered toolbar exposes display order with lowest ping selected by default");
        int queuedBefore = health.Starts.Count;
        var manualFirst = dashboard.PingOneCommand.ExecuteAsync(rows[0]);
        var manualSecond = dashboard.PingOneCommand.ExecuteAsync(rows[15]);
        Assert(rows[0].IsPinging && rows[15].IsPinging && !manualSecond.IsCompleted,
            "A second manual ping joins the active queue immediately");
        PumpUntil(() => health.Starts.Count == queuedBefore + 2);
        health.Complete(200);
        health.Complete(201); PumpUntil(() => manualFirst.IsCompleted && manualSecond.IsCompleted);
        manualFirst.GetAwaiter().GetResult(); manualSecond.GetAwaiter().GetResult();
        Assert(health.Starts.Skip(queuedBefore).SequenceEqual(new[] { rows[0].Server.Id, rows[15].Server.Id }),
            "Several manual ping clicks execute once each instead of being ignored");
        var cachedPings = Nexora.Infrastructure.Storage.PingCache.LoadAsync(logger).GetAwaiter().GetResult();
        Assert(cachedPings.Any(h => h.ServerId == rows[15].Server.Id && h.Latency?.TotalMilliseconds == 201),
            "Latest manual ping is saved to disk");
        Assert(cachedPings.Any(h => Nexora.Infrastructure.Storage.PingCache.Matches(h, rows[15].Server)) &&
            !cachedPings.Any(h => h.ServerId == rows[15].Server.Id && Nexora.Infrastructure.Storage.PingCache.Matches(h, rows[15].Server with { Port = 444 })),
            "Persisted ping is bound to connection parameters and invalidates on a configuration edit");
        var retested = dashboard.ServerView.Cast<ServerRowViewModel>().First();
        retested.IsFavourite = true;
        dashboard.SelectedServer = retested;
        var one = dashboard.PingOneCommand.ExecuteAsync(retested);
        Assert(retested.IsPinging, "A single retest immediately displays testing");
        health.Complete(999);
        PumpUntil(() => one.IsCompleted); one.GetAwaiter().GetResult();
        var measured = dashboard.ServerView.Cast<ServerRowViewModel>().Where(r => r.LatencyMilliseconds.HasValue).ToArray();
        Assert(measured.Last() == retested && measured.Select(r => r.LatencyMilliseconds!.Value).SequenceEqual(measured.Select(r => r.LatencyMilliseconds!.Value).Order()),
            "A slower single retest moves below every faster ping even when favorited and selected");
        Assert(dashboard.SelectedServer == retested && list.SelectedItems.Count == 15,
            "A single retest preserves selected rows and the chosen configuration");
        void Sort(string mode)
        {
            var task = dashboard.SortByCommand.ExecuteAsync(mode);
            PumpUntil(() => task.IsCompleted); task.GetAwaiter().GetResult();
        }
        Sort("ping-desc");
        Assert(dashboard.ServerView.Cast<ServerRowViewModel>().First() == retested,
            "Descending ping keeps numeric order");
        Sort("name-asc");
        Assert(dashboard.ServerView.Cast<ServerRowViewModel>().Select(r => r.Name).SequenceEqual(rows.Select(r => r.Name).Order(StringComparer.CurrentCulture)),
            "Explicit name sorting ignores favorites and previous ping rank");
        one = dashboard.PingOneCommand.ExecuteAsync(retested);
        health.Complete(5); PumpUntil(() => one.IsCompleted); one.GetAwaiter().GetResult();
        Assert(dashboard.SelectedSortIndex == 2 && dashboard.ServerView.Cast<ServerRowViewModel>().Select(r => r.Name).SequenceEqual(rows.Select(r => r.Name).Order(StringComparer.CurrentCulture)),
            "Retesting preserves the user's explicit name order");
        Sort("original");
        Assert(dashboard.ServerView.Cast<ServerRowViewModel>().SequenceEqual(all), "Server order restores the original import order");
        Sort("ping-asc");
        Assert(coordinator.Current.SortServersByName == false && !coordinator.Current.SortDescending && !coordinator.Current.UseCustomOrder && !coordinator.Current.UseOriginalServerOrder,
            "The explicit ascending ping choice persists in settings");
        list.UnselectAll(); dashboard.SetPingSelection(Array.Empty<ServerRowViewModel>());
        Assert(dashboard.PingButtonText == Strings.Get("Servers.Ping"), "Clear selection restores testing the whole visible list");
        SelectRows(3);
        var resilient = dashboard.ServerView.Cast<ServerRowViewModel>().Take(3).ToArray();
        before = health.Starts.Count;
        var thirdRun = dashboard.RefreshServersCommand.ExecuteAsync(null);
        Assert(health.Starts.Count == before + Math.Min(3, slots), "Independent failure tests start in parallel");
        health.Fail(new IOException("Synthetic probe failure"));
        PumpUntil(() => !resilient[0].IsPinging);
        Assert(dashboard.ServerView.Cast<ServerRowViewModel>().Last() == resilient[0],
            "A failed server immediately moves below untested servers while other probes are still running");
        health.Fail(new OperationCanceledException("Synthetic per-server timeout"));
        PumpUntil(() => !resilient[1].IsPinging);
        health.Complete(55);
        PumpUntil(() => thirdRun.IsCompleted);
        thirdRun.GetAwaiter().GetResult();
        Assert(!resilient[0].IsReachable && !resilient[1].IsReachable && resilient[0].HasBeenTested && resilient[1].HasBeenTested &&
            resilient[2].LatencyMilliseconds == 55 && !dashboard.IsRefreshing,
            "A failed probe and a per-server timeout mark only those servers offline and the queue finishes");
        var unanswered = rows[39];
        unanswered.ApplyHealth(new ServerHealth { ServerId = unanswered.Server.Id, Status = ServerHealthStatus.Unknown, ProbeKind = "ICMP" });
        Sort("ping-asc");
        Assert(dashboard.ServerView.Cast<ServerRowViewModel>().TakeWhile(r => r != unanswered).Any(r => !r.HasBeenTested),
            "An OpenVPN host with no ICMP reply ranks below untested configurations without claiming it is offline");
        health.IgnoreCancellation = true;
        SelectRows(1);
        var canceledRow = dashboard.ServerView.Cast<ServerRowViewModel>().First();
        var stalled = dashboard.RefreshServersCommand.ExecuteAsync(null);
        dashboard.CancelPingCommand.Execute(null);
        PumpUntil(() => stalled.IsCompleted);
        Assert(!dashboard.IsRefreshing && !canceledRow.IsPinging, "Cancel releases the UI even when a probe ignores its cancellation token");
        health.Complete(999);
        PumpUntil(() => stalled.IsCompleted);
        Assert(canceledRow.LatencyMilliseconds != 999, "A late result from a canceled probe cannot overwrite a completed result");
        health.IgnoreCancellation = false;
        var source = new SubscriptionSource { Id="ping-sub", Name="Local group", Kind=SubscriptionKind.Url,
            Value="https://example.invalid/sub", FromSubscription=dashboard.IsSubscription };
        var adopt = coordinator.UpdateAsync(current => current with { Subscriptions=new[] { source } });
        PumpUntil(() => adopt.IsCompleted); adopt.GetAwaiter().GetResult();
        typeof(DashboardViewModel).GetField("_settings", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dashboard, coordinator.Current);
        var initialLoad = dashboard.UpdateOneSubscriptionCommand.ExecuteAsync(source.Id);
        PumpUntil(() => initialLoad.IsCompleted); initialLoad.GetAwaiter().GetResult();
        dashboard.SelectSourceCommand.Execute(source.Id);
        list.UnselectAll(); dashboard.SetPingSelection(Array.Empty<ServerRowViewModel>());
        var subscriptionRows = dashboard.ServerView.Cast<ServerRowViewModel>().ToArray();
        Assert(subscriptionRows.Length == 3 && dashboard.SubscriptionCards.Single().Tag == source.Name,
            "A refreshed subscription shows its saved name on the usage card");
        before = health.Starts.Count;
        var protectedPing = dashboard.RefreshServersCommand.ExecuteAsync(null);
        var queuedUpdate = dashboard.UpdateOneSubscriptionCommand.ExecuteAsync(source.Id);
        Assert(!queuedUpdate.IsCompleted && subscriptionHttp.Requests == 1 && dashboard.IsRefreshing &&
            dashboard.ServerView.Cast<ServerRowViewModel>().SequenceEqual(subscriptionRows),
            "Subscription refresh waits without replacing rows or interrupting an active ping");
        for (int i = 0; i < 3; i++)
        {
            health.Complete(70 + i);
            int ms = 70 + i;
            PumpUntil(() => subscriptionRows[i].LatencyMilliseconds == ms);
        }
        PumpUntil(() => protectedPing.IsCompleted && queuedUpdate.IsCompleted);
        protectedPing.GetAwaiter().GetResult(); queuedUpdate.GetAwaiter().GetResult();
        Assert(subscriptionHttp.Requests == 2 && dashboard.ServerView.Cast<ServerRowViewModel>().All(r => r.HasBeenTested) &&
            !dashboard.IsBusy && !dashboard.IsRefreshing && !dashboard.IsUpdatingSubscriptions,
            "The entire ping queue completes before refresh and results survive row replacement");
        var canceledPing = dashboard.RefreshServersCommand.ExecuteAsync(null);
        var afterCancel = dashboard.UpdateOneSubscriptionCommand.ExecuteAsync(source.Id);
        dashboard.CancelPingCommand.Execute(null);
        PumpUntil(() => canceledPing.IsCompleted && afterCancel.IsCompleted);
        canceledPing.GetAwaiter().GetResult(); afterCancel.GetAwaiter().GetResult();
        Assert(subscriptionHttp.Requests == 3 && !dashboard.IsBusy,
            "Canceling ping releases the queued subscription refresh without canceling that refresh");
        subscriptionHttp.Stall = true;
        var beforeCancelRows = dashboard.ServerView.Cast<ServerRowViewModel>().ToArray();
        var beforeCancelTimestamp = coordinator.Current.Subscriptions.Single().LastUpdatedUtc;
        var cancelUpdate = dashboard.UpdateOneSubscriptionCommand.ExecuteAsync(source.Id);
        PumpUntil(() => dashboard.IsUpdatingSubscriptions);
        Assert(dashboard.IsBusy, "Subscription update exposes its cancellation state");
        dashboard.CancelSubscriptionUpdateCommand.Execute(null);
        PumpUntil(() => cancelUpdate.IsCompleted);
        cancelUpdate.GetAwaiter().GetResult();
        Assert(!dashboard.IsBusy && !dashboard.IsUpdatingSubscriptions &&
            dashboard.ServerView.Cast<ServerRowViewModel>().SequenceEqual(beforeCancelRows) &&
            coordinator.Current.Subscriptions.Single().LastUpdatedUtc == beforeCancelTimestamp,
            "Canceling subscription refresh preserves rows, ping results and last successful update");
        subscriptionHttp.Stall = false;
        subscriptionHttp.Fail = true;
        var lastSuccessfulRefresh = coordinator.Current.Subscriptions.Single().LastUpdatedUtc;
        var failedPing = dashboard.RefreshServersCommand.ExecuteAsync(null);
        var failedUpdate = dashboard.UpdateOneSubscriptionCommand.ExecuteAsync(source.Id);
        dashboard.CancelPingCommand.Execute(null);
        PumpUntil(() => failedPing.IsCompleted && failedUpdate.IsCompleted);
        failedPing.GetAwaiter().GetResult(); failedUpdate.GetAwaiter().GetResult();
        Assert(dashboard.ServerView.Cast<ServerRowViewModel>().Count() == 3 && !dashboard.IsBusy &&
            dashboard.SubscriptionCards.Single().Tag == source.Name && coordinator.Current.Subscriptions.Single().Name == "Local group" &&
            coordinator.Current.Subscriptions.Single().LastUpdatedUtc == lastSuccessfulRefresh,
            "Failed queued refresh retains saved servers, the visible tag and the saved group name");
        Assert(dashboard.ErrorMessage != null && dashboard.ErrorMessage.Contains("Local group") && dashboard.ErrorMessage.Contains("503"),
            "Subscription failure names the subscription and gives the provider HTTP status");
        var now = DateTimeOffset.UtcNow;
        Assert(UpdateTime.Format(now.AddHours(-2), now).Contains("2") && UpdateTime.Format(now.AddDays(-2), now).Contains("2") &&
            !UpdateTime.Format(now.AddDays(-2), now).Contains(now.ToLocalTime().ToString("HH:mm:ss")),
            "Subscription timestamp includes hours and elapsed minutes, hours or days, without seconds");
        Draw(root, 1280, 800, Path.Combine(directory, "subscription-after-ping.png"));
        subscriptionHttp.Fail = false;
        var fresh = source with { Id = "fresh", Value = "https://example.invalid/fresh",
            LastUpdatedUtc = DateTimeOffset.UtcNow.AddHours(-2) };
        var expired = source with { Id = "expired", Value = "https://example.invalid/expired",
            AccountStatus = SubscriptionAccountStatus.Expired };
        var retryAfter = (Dictionary<string, DateTimeOffset>)typeof(DashboardViewModel).GetField("_subscriptionRetryAfter",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dashboard)!;
        retryAfter[source.Id] = DateTimeOffset.UtcNow.AddMinutes(-1);
        var stale = coordinator.Current.Subscriptions.Single() with { LastUpdatedUtc = DateTimeOffset.UtcNow.AddHours(-7) };
        var schedule = coordinator.UpdateAsync(current => current with { Subscriptions = new[] { stale, fresh, expired },
            AutoUpdateIntervalHours = 6, AutoUpdateSubscriptions = true });
        PumpUntil(() => schedule.IsCompleted); schedule.GetAwaiter().GetResult();
        int requests = subscriptionHttp.Requests;
        var scheduled = (Task)typeof(DashboardViewModel).GetMethod("AutoUpdateAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dashboard, null)!;
        PumpUntil(() => scheduled.IsCompleted); scheduled.GetAwaiter().GetResult();
        Assert(subscriptionHttp.Requests == requests + 1 &&
            coordinator.Current.Subscriptions.Single(s => s.Id == stale.Id).LastUpdatedUtc > stale.LastUpdatedUtc &&
            coordinator.Current.Subscriptions.Single(s => s.Id == fresh.Id).LastUpdatedUtc == fresh.LastUpdatedUtc &&
            coordinator.Current.Subscriptions.Single(s => s.Id == expired.Id).LastUpdatedUtc == null,
            "The schedule refreshes only subscriptions past their individual interval and skips inactive accounts");
        dashboard.SelectSourceCommand.Execute(null);
        Assert(dashboard.Servers.Count == 0 && !dashboard.HasSubscriptionCards, "All hides subscription cards and configuration rows");
        dashboard.SelectSourceCommand.Execute(source.Id);
        var connectedRow = dashboard.ServerView.Cast<ServerRowViewModel>().First();
        connectedRow.ApplyHealth(new ServerHealth { ServerId = connectedRow.Server.Id, Status = ServerHealthStatus.Offline });
        var adoptLatency = typeof(DashboardViewModel).GetMethod("AdoptConnectedLatency", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var connectedAt = DateTimeOffset.UtcNow.AddMinutes(1);
        var verified = new ConnectionSnapshot { State = ConnectionState.Connected, Server = connectedRow.Server,
            TrafficVerified = true, Latency = TimeSpan.FromMilliseconds(226), TrafficCheckedAtUtc = connectedAt };
        adoptLatency.Invoke(dashboard, new object[] { verified });
        Assert(connectedRow.TrafficVerified && connectedRow.LatencyMilliseconds == 226 && connectedRow.IsReachable,
            "A successful connected ping replaces the stale failed list result for the same server");
        adoptLatency.Invoke(dashboard, new object[] { verified with { TrafficVerified = false, Latency = TimeSpan.FromMilliseconds(9) } });
        adoptLatency.Invoke(dashboard, new object[] { verified with { TrafficCheckedAtUtc = connectedAt.AddSeconds(-1), Latency = TimeSpan.FromMilliseconds(10) } });
        Assert(connectedRow.LatencyMilliseconds == 226, "Unverified or older connection samples cannot overwrite the latest list ping");
        dashboard.ExitAddress = "91.107.249.7";
        dashboard.ExitCountry = Countries.DisplayName(IpCountryLookup.Resolve(dashboard.ExitAddress));
        settings.ServerLayout = ServerListLayout.Compact;
        Draw(root, 980, 800, Path.Combine(directory, "ping-compact.png"));
        Strings.Use(AppLanguage.English); window.FlowDirection = FlowDirection.LeftToRight;
        dashboard.ExitCountry = Countries.DisplayName("de");
        Draw(root, 980, 800, Path.Combine(directory, "ping-english.png"));
        window.QuitNow(); app.Shutdown();
    }

    private sealed class PingSubscriptionHandler : HttpMessageHandler
    {
        public int Requests;
        public bool Fail;
        public bool Stall;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests++;
            if (Stall) return WaitForCancel(token);
            if (Fail) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(string.Join("\n",
                Enumerable.Range(1, 3).Select(i => $"vless://11111111-1111-4111-8111-111111111111@server{i}.invalid:443#Germany{i}"))) };
            response.Headers.TryAddWithoutValidation("profile-title", "base64:aGFtaWQy");
            response.Headers.TryAddWithoutValidation("subscription-userinfo", "upload=0;download=1073741824;total=53687091200");
            return Task.FromResult(response);
        }
        private static async Task<HttpResponseMessage> WaitForCancel(CancellationToken token)
        {
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException();
        }
    }

    private sealed class QueueHealth : IHealthChecker
    {
        public readonly List<string> Starts = new();
        private readonly List<(string Id, TaskCompletionSource<int> Completion)> _pending = new();
        public int MaximumActive;
        public bool Automatic;
        public bool IgnoreCancellation;
        public void Complete(int ms, string? id = null) => _pending.First(p => !p.Completion.Task.IsCompleted && (id == null || p.Id == id)).Completion.SetResult(ms);
        public void Fail(Exception error) => _pending.First(p => !p.Completion.Task.IsCompleted).Completion.SetException(error);
        public async Task<ServerHealth> CheckAsync(VpnServer server, CancellationToken token)
        {
            Starts.Add(server.Id);
            int latency;
            if (Automatic) { await Task.Delay(1500, token); latency = 100 + Starts.Count * 7; }
            else {
                var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pending.Add((server.Id, pending));
                MaximumActive = Math.Max(MaximumActive, _pending.Count);
                try { latency = await (IgnoreCancellation ? pending.Task : pending.Task.WaitAsync(token)); }
                finally { _pending.RemoveAll(p => p.Id == server.Id); }
            }
            return new() { ServerId = server.Id, TrafficVerified = true, Status = ServerHealthStatus.Healthy,
                Latency = TimeSpan.FromMilliseconds(latency), LastCheckedUtc = DateTimeOffset.UtcNow };
        }
        public Task<IReadOnlyList<ServerHealth>> CheckManyAsync(IEnumerable<VpnServer> servers, int concurrency, CancellationToken token)
            => throw new Exception("Ping UI must publish each result instead of waiting for a bulk result");
    }
}

internal static class ExitAddressChecks
{
    internal static async Task Run(Action<bool, string> check)
    {
        Console.WriteLine("GeoIP sample results: " + string.Join(", ", new[] { "91.107.249.7", "91.107.127.255", "91.107.128.0" }.Select(ip => ip + "=" + (IpCountryLookup.Resolve(ip) ?? "unknown"))));
        check(IpCountryLookup.Resolve("91.107.249.7") == "de" && IpCountryLookup.Resolve("91.107.127.255") == "ru" &&
            IpCountryLookup.Resolve("91.107.128.0") == "de", "Offline GeoIP distinguishes countries within the same /16, including 91.107.249.7");
        check(IpCountryLookup.Resolve("2.144.0.1") == "ir" && IpCountryLookup.Resolve("5.160.255.254") == "ir" &&
            IpCountryLookup.Resolve("::ffff:91.107.249.7") == "de", "Iranian IPs and IPv4-mapped addresses resolve offline");
        check(IpCountryLookup.Resolve("127.0.0.1") == null && IpCountryLookup.Resolve("192.168.1.1") == null &&
            IpCountryLookup.Resolve("invalid") == null, "Local and malformed IPs never show a public country");
        Strings.Use(AppLanguage.Persian);
        check(Countries.DisplayName("DE") == "آلمان" && Countries.DisplayName("IR") == "ایران", "IP country badges show Persian country names in Persian");
        Strings.Use(AppLanguage.English);
        check(Countries.DisplayName("DE") == "Germany" && Countries.DisplayName("IR") == "Iran", "IP country badges show English country names in English");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 10000; i++) IpCountryLookup.Resolve("91.107.249.7");
        check(watch.Elapsed < TimeSpan.FromSeconds(2), "Ten thousand country lookups finish locally within two seconds");
        var handler = new LookupHandler();
        using var client = new HttpClient(handler);
        var lookup = new ExitAddressCheck(new QuietLogger());
        var result = await lookup.QueryWithClientAsync(client, default);
        check(result.Address == "203.0.113.7" && handler.BlockedCanceled,
            "IP lookup returns the first valid address and cancels a blocked provider");
        handler.Address = "203.0.113.8";
        result = await lookup.QueryWithClientAsync(client, default);
        check(result.Address == handler.Address, "IP lookup rechecks the network rather than returning a cached address");
        handler.Address = "invalid";
        result = await lookup.QueryWithClientAsync(client, default);
        check(!result.IsKnown, "Malformed IP responses and unavailable providers resolve to unknown");
        using var stop = new CancellationTokenSource(); stop.Cancel();
        bool canceled = false;
        try { await lookup.QueryWithClientAsync(client, stop.Token); } catch (OperationCanceledException) { canceled = true; }
        check(canceled, "A connection change cancels the previous IP request");
    }
    private sealed class QuietLogger : IAppLogger { public void Log(LogLevel l, string m, Exception? e = null) { } }
    private sealed class LookupHandler : HttpMessageHandler
    {
        public string Address = "203.0.113.7";
        public bool BlockedCanceled;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.RequestUri!.Host == "www.cloudflare.com")
            {
                if (Address == "invalid") return new(HttpStatusCode.ServiceUnavailable);
                try { await Task.Delay(Timeout.Infinite, token); }
                catch (OperationCanceledException) { BlockedCanceled = true; throw; }
            }
            if (request.RequestUri.Host == "ipinfo.io") return new(HttpStatusCode.ServiceUnavailable);
            return new(HttpStatusCode.OK) { Content = new StringContent("{\"ip\":\"" + Address + "\"}") };
        }
    }
}
