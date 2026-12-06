using System;
using System.Collections.Generic;
using System.Linq;
using Nexora.Core.Parsing;

namespace Nexora.Core.Configuration;

public static class ManualGroupMigration
{
    // Only the unnumbered automatic labels produced by the old bulk-import loop.
    // Custom groups, subscriptions, disabled/enabled boundaries and invalid text stay intact.
    public static AppSettings WithConsolidatedManualGroups(this AppSettings settings)
    {
        if (settings.ManualBatchGroupsMigrated) return settings;
        var replacements = new Dictionary<string, SubscriptionSource>(StringComparer.Ordinal);
        var removed = new HashSet<string>(StringComparer.Ordinal);
        var movedSources = new Dictionary<string,string>(StringComparer.Ordinal);
        var candidates = settings.Subscriptions.Where(s => s.Kind == SubscriptionKind.Manual && !s.FromSubscription &&
            s.Name is "My configurations" or "کانفیگ\u200cهای من");
        foreach (var group in candidates.GroupBy(s => (s.Name, s.IsEnabled)))
        {
            var parsed = group.Select(s => (Source: s, Configs: ConfigTextExtractor.Extract(s.Value))).ToArray();
            if (parsed.Length < 2 || parsed.Any(p => p.Configs.Rejected.Count > 0 ||
                (!string.IsNullOrWhiteSpace(p.Source.Value) && p.Configs.Links.Count == 0))) continue;
            var first = parsed[0].Source;
            var links = parsed.SelectMany(p => p.Configs.Links).Distinct(StringComparer.Ordinal).ToArray();
            replacements[first.Id] = first with { Value = string.Join(Environment.NewLine, links), ServerCount = links.Length };
            foreach (var item in parsed.Skip(1)) { removed.Add(item.Source.Id); movedSources[item.Source.Id] = first.Id; }
        }
        string Remap(string id) {
            int separator = id.LastIndexOf('@');
            return separator >= 0 && movedSources.TryGetValue(id.Substring(separator + 1), out var owner)
                ? id.Substring(0, separator + 1) + owner : id;
        }
        return settings with { ManualBatchGroupsMigrated = true,
            Subscriptions = settings.Subscriptions.Where(s => !removed.Contains(s.Id))
                .Select(s => replacements.GetValueOrDefault(s.Id, s)).ToArray(),
            LastServerId = settings.LastServerId == null ? null : Remap(settings.LastServerId),
            FavouriteServerIds = settings.FavouriteServerIds.Select(Remap).Distinct(StringComparer.Ordinal).ToArray(),
            RecentServerIds = settings.RecentServerIds.Select(Remap).Distinct(StringComparer.Ordinal).ToArray(),
            ServerOrder = settings.ServerOrder.Select(Remap).Distinct(StringComparer.Ordinal).ToArray(),
            ServerOverrides = settings.ServerOverrides.Select(o => o with { ServerId = Remap(o.ServerId) })
                .GroupBy(o => o.ServerId, StringComparer.Ordinal).Select(g => g.Last()).ToArray() };
    }
}
