using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Models;

internal static class SubscriptionNamingChecks
{
    internal static async Task Run(Action<bool, string> check)
    {
        var previous = Strings.Current.Language;
        try
        {
            Strings.Use(AppLanguage.Persian);
            string prefix = Strings.Get("Subs.DefaultName");
            var original = Enumerable.Range(1, 5).Select(i => new SubscriptionSource {
                Id = "name-" + i, Name = prefix + " " + i, Kind = SubscriptionKind.Url,
                Value = "https://example.invalid/sub/" + i }).ToArray();
            var settings = AppSettings.Default with { Subscriptions = original };
            check((settings with { Subscriptions = original.Where(s => s.Id != "name-5").ToArray() }).NextSubscriptionName(prefix) == prefix + " 5",
                "Deleting the final subscription reuses its number");
            check((settings with { Subscriptions = original.Where(s => s.Id != "name-4").ToArray() }).NextSubscriptionName(prefix) == prefix + " 4",
                "Deleting a middle subscription fills the gap without renaming retained subscriptions");
            check((settings with { Subscriptions = new[] { original[0] with { Name = prefix + " ۱" }, original[1] with { Name = prefix + " ٢" } } }).NextSubscriptionName(prefix) == prefix + " 3",
                "Persian and Arabic digits reserve existing automatic subscription names");
            using var coordinator = new SettingsCoordinator(new Store());
            await coordinator.UpdateAsync(_ => settings with { Subscriptions = original.Where(s => s.Id != "name-4").ToArray() });
            var subscriptions = new SubscriptionsViewModel(coordinator, new Logger());
            await Task.WhenAll(subscriptions.AddAsync("https://example.invalid/new-a", null), subscriptions.AddAsync("https://example.invalid/new-b", null));
            check(coordinator.Current.Subscriptions.Select(s => s.Name).Distinct().Count() == 6 &&
                coordinator.Current.Subscriptions.Take(4).SequenceEqual(original.Where(s => s.Id != "name-4")) &&
                coordinator.Current.Subscriptions.Skip(4).Select(s => s.Name).SequenceEqual(new[] { prefix + " 4", prefix + " 6" }),
                "Concurrent subscription imports allocate different free names inside the settings lock and retain source identities");
            await Task.WhenAll(subscriptions.AddAsync("https://example.invalid/duplicate", null), subscriptions.AddAsync("https://example.invalid/duplicate", null));
            check(coordinator.Current.Subscriptions.Count(s => s.Value == "https://example.invalid/duplicate") == 1,
                "Concurrent imports of the same subscription create only one saved source");
            await subscriptions.ImportSyncAsync(new[] {
                new MobileSyncEntry("https://example.invalid/sync-a", null, true),
                new MobileSyncEntry("https://example.invalid/sync-b", null, true) }, notify: false);
            check(coordinator.Current.Subscriptions.Select(s => s.Name).Distinct().Count() == coordinator.Current.Subscriptions.Count,
                "Unnamed transferred subscriptions use the same unique numbering policy");

            var wireguard = new ServerRowViewModel(new VpnServer { Id = "wg", Name = "Germany", CountryCode = "de", Host = "example.invalid", Port = 51820, Protocol = VpnProtocol.WireGuard });
            var other = new ServerRowViewModel(wireguard.Server with { Id = "vless", Name = "France", CountryCode = "fr", Protocol = VpnProtocol.VLess });
            var card = new SubscriptionCardViewModel(original[0], new SubscriptionInfo(), 3, new[] { wireguard, wireguard, other });
            check(card.Protocols.Contains("WireGuard") && card.Protocols.Contains("VLESS") && card.Countries.Contains("آلمان") && card.Countries.Contains("فرانسه") && card.Tag == Strings.Get("Subs.DefaultName"),
                "Subscription details show all actual protocols and countries with a generic subscription tag");
            check(SourceSummary.Protocols(original[0], new[] { wireguard }) == "اشتراک WireGuard" &&
                SourceSummary.Protocols(original[0] with { Kind = SubscriptionKind.Manual }, new[] { wireguard }).Contains("کانفیگ"),
                "A WireGuard subscription is labelled explicitly and manual configurations have their own label");
        }
        finally { Strings.Use(previous); }
    }
    private sealed class Store : ISettingsStore
    {
        public Task<AppSettings> LoadAsync(CancellationToken token) => Task.FromResult(AppSettings.Default);
        public async Task SaveAsync(AppSettings settings, CancellationToken token) => await Task.Delay(10, token);
    }
    private sealed class Logger : IAppLogger { public void Log(LogLevel level, string message, Exception? error = null) { } }
}
