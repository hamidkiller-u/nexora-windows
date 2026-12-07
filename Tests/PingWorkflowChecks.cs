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
    public static void CheckPingWorkflow(string directory, bool live)
    {
        Directory.CreateDirectory(directory);
        Environment.SetEnvironmentVariable("NEXORA_DATA_DIR", Path.GetFullPath(directory));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/nexora;component/theme/dark.xaml", UriKind.Relative) });
        Strings.Use(AppLanguage.Persian);
        var logger = new Logger();
        var manager = new ConnectionManager(new Engine(), new Proxy(), new Verifier(), logger);
        using var coordinator = new SettingsCoordinator(new Store(AppSettings.Default with { Language = AppLanguage.Persian,
            ThemeKey = "ocean", SafetyPreferenceVersion = 1, CloseBehaviour = CloseBehaviour.Quit, ServerListLayout = ServerListLayout.TwoColumns }));
        coordinator.LoadAsync(default).GetAwaiter().GetResult();
        using var http = new HttpClient();
        var settings = new SettingsViewModel(coordinator, manager, logger, new WindowsStartupRegistration(logger), new UpdateService(http, logger));
        settings.LoadAsync().GetAwaiter().GetResult();
        var health = new QueueHealth { Automatic = live };
        using var dashboard = new DashboardViewModel(manager, new SubscriptionServerProvider(http, logger), health, coordinator, logger,
            settings, new SubscriptionsViewModel(coordinator, logger));
        var all = (List<ServerRowViewModel>)typeof(DashboardViewModel).GetField("_allRows", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dashboard)!;
        var rows = Enumerable.Range(1, 16).Select(i => new ServerRowViewModel(new VpnServer {
            Id = "ping-" + i.ToString("00"), Name = "آلمان " + i.ToString("00"), Host = "example.invalid", Port = 443,
            Protocol = VpnProtocol.VLess, Credential = "synthetic", CountryCode = "de" })).ToArray();
        all.AddRange(rows.Reverse());
        foreach (var row in rows) dashboard.Servers.Add(row);
        AppTheme.Apply("ocean", null);
        var window = new MainWindow { DataContext = dashboard, FlowDirection = FlowDirection.RightToLeft, Width = 1280, Height = 800,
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
        SelectRows(10);
        Assert(list.SelectedItems.Count == 10 && dashboard.PingButtonText.Contains("10"), "Top ten selection shows the exact ping scope");
        var firstRun = dashboard.RefreshServersCommand.ExecuteAsync(null);
        Assert(health.Starts.SequenceEqual(new[] { rows[0].Server.Id }) && rows.Count(r => r.IsPinging) == 1,
            "Ping starts with the first visible row, rather than subscription storage order");
        health.Complete(420);
        PumpUntil(() => health.Starts.Count == 2);
        Assert(rows[0].LatencyMilliseconds == 420 && rows[1].IsPinging && !firstRun.IsCompleted,
            "First result appears while the second server is still testing");
        health.Complete(42);
        PumpUntil(() => health.Starts.Count == 3);
        Assert(dashboard.ServerView.Cast<ServerRowViewModel>().First() == rows[1], "Ping ranking updates before the full test completes");
        Draw(root, 1280, 800, Path.Combine(directory, "ping-progress.png"));
        dashboard.CancelPingCommand.Execute(null);
        PumpUntil(() => firstRun.IsCompleted);
        Assert(!dashboard.IsRefreshing && !dashboard.IsBusy && rows.All(r => !r.IsPinging) && health.Starts.Count == 3,
            "Cancel stops the current probe and prevents queued servers from starting");
        Assert(rows[0].LatencyMilliseconds == 420 && rows[1].LatencyMilliseconds == 42 && !rows[2].HasBeenTested,
            "Cancel preserves completed results and leaves untested rows untested");
        Draw(root, 1280, 800, Path.Combine(directory, "ping-canceled.png"));
        SelectRows(15);
        var expected = dashboard.ServerView.Cast<ServerRowViewModel>().Take(15).Select(r => r.Server.Id).ToArray();
        int before = health.Starts.Count;
        var secondRun = dashboard.RefreshServersCommand.ExecuteAsync(null);
        for (int i = 0; i < 15; i++)
        {
            int target = before + i + 1;
            PumpUntil(() => health.Starts.Count == target);
            health.Complete(100 + i);
            PumpUntil(() => i == 14 ? secondRun.IsCompleted : health.Starts.Count > target);
        }
        Assert(health.Starts.Skip(before).SequenceEqual(expected) && !rows[15].HasBeenTested,
            "Selecting fifteen tests exactly those fifteen, in the visible order captured at start");
        Assert(list.SelectedItems.Count == 15, "Multi-selection survives incremental ranking moves");
        list.UnselectAll(); dashboard.SetPingSelection(Array.Empty<ServerRowViewModel>());
        Assert(dashboard.PingButtonText == Strings.Get("Servers.Ping"), "Clear selection restores testing the whole visible list");
        settings.ServerLayout = ServerListLayout.Compact;
        Draw(root, 980, 800, Path.Combine(directory, "ping-compact.png"));
        Strings.Use(AppLanguage.English); window.FlowDirection = FlowDirection.LeftToRight;
        Draw(root, 980, 800, Path.Combine(directory, "ping-english.png"));
        window.QuitNow(); app.Shutdown();
    }

    private sealed class QueueHealth : IHealthChecker
    {
        public readonly List<string> Starts = new();
        private TaskCompletionSource<int>? _pending;
        public bool Automatic;
        public void Complete(int ms) => _pending!.SetResult(ms);
        public async Task<ServerHealth> CheckAsync(VpnServer server, CancellationToken token)
        {
            Starts.Add(server.Id);
            int latency;
            if (Automatic) { await Task.Delay(1500, token); latency = 100 + Starts.Count * 7; }
            else { _pending = new(TaskCreationOptions.RunContinuationsAsynchronously); latency = await _pending.Task.WaitAsync(token); }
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
