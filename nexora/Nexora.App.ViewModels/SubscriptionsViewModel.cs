using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Parsing;
using Nexora.Core.Vpn;

namespace Nexora.App.ViewModels;

public sealed record ManualGroupImportResult(string SourceId, string Name, int AddedCount);

public sealed class SubscriptionsViewModel(SettingsCoordinator settings, IAppLogger logger) : ObservableObject
{
	private readonly SettingsCoordinator _settingsCoordinator = settings;

	private readonly IAppLogger _logger = logger;

	[ObservableProperty]
	private string? _message;

	[ObservableProperty]
	private bool _isEmpty = true;

	public ObservableCollection<SubscriptionRowViewModel> Items { get; } = new ObservableCollection<SubscriptionRowViewModel>();

	public IReadOnlyList<SubscriptionSource> ManualGroups
	{
		get
		{
			List<SubscriptionSource> list = new List<SubscriptionSource>();
			list.AddRange(_settingsCoordinator.Current.Subscriptions.Where((SubscriptionSource s) => s.Kind == SubscriptionKind.Manual));
			return new _003C_003Ez__ReadOnlyList<SubscriptionSource>(list);
		}
	}

	public AppSettings CurrentSettings => _settingsCoordinator.Current;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public string? Message
	{
		get
		{
			return _message;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_message, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Message);
				_message = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Message);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.4.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsEmpty
	{
		get
		{
			return _isEmpty;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isEmpty, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsEmpty);
				_isEmpty = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsEmpty);
			}
		}
	}

	public event EventHandler? SourcesChanged;

    /// <summary>Import one transfer in a single settings update and refresh, preserving named groups.</summary>
    public async Task<int> ImportSyncAsync(IReadOnlyList<MobileSyncEntry> entries, MobileSyncFeatures? features = null, bool notify = true)
    {
        var validated = entries.Select(entry => {
            string value = entry.Value.Trim();
            if (entry.IsSubscription)
            {
                if (!QrImportService.IsSubscriptionUrl(value)) throw new FormatException("Invalid subscription URL.");
                return entry with { Value = value };
            }
            var configs = ConfigTextExtractor.Extract(value);
            if (configs.Links.Count == 0 || configs.Rejected.Count > 0) throw new FormatException("Invalid configuration group.");
            return entry with { Value = string.Join(Environment.NewLine, configs.Links) };
        }).ToArray();
        int added = 0;
        var updated = await _settingsCoordinator.UpdateAsync(current => {
            var sources = current.Subscriptions.ToList();
            foreach (var entry in validated)
            {
                string value = entry.Value.Trim();
                if (entry.IsSubscription)
                {
                    if (sources.Any(s => s.Kind == SubscriptionKind.Url && s.Value.Trim().Equals(value, StringComparison.Ordinal))) continue;
                    string subscriptionName = string.IsNullOrWhiteSpace(entry.Name)
                        ? (current with { Subscriptions = sources }).NextSubscriptionName(Strings.Get("Subs.DefaultName")) : entry.Name.Trim();
                    sources.Add(new SubscriptionSource { Name = subscriptionName, Value = value, Kind = SubscriptionKind.Url });
                    added++;
                    continue;
                }
                string name = string.IsNullOrWhiteSpace(entry.Name)
                    ? (current with { Subscriptions = sources }).NextSubscriptionName(Strings.Get("Group.DefaultName")) : entry.Name.Trim();
                int index = sources.FindIndex(s => s.Kind == SubscriptionKind.Manual && s.Name.Equals(name, StringComparison.Ordinal));
                var target = index < 0 ? new SubscriptionSource { Name = name, Kind = SubscriptionKind.Manual } : sources[index];
                var lines = target.Value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
                var seen = new HashSet<string>(lines, StringComparer.Ordinal);
                foreach (string link in value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    if (seen.Add(link.Trim())) { lines.Add(link.Trim()); added++; }
                if (lines.Count == 0) continue;
                target = target with { Value = string.Join(Environment.NewLine, lines), ServerCount = lines.Count };
                if (index < 0) sources.Add(target); else sources[index] = target;
            }
            var filter = current.ContentFilter;
            if (features != null)
                foreach (var item in new[] { (features.BlockAds, ContentFilterCategories.Ads), (features.BlockMalware, ContentFilterCategories.Malware), (features.BlockAdultContent, ContentFilterCategories.AdultContent) })
                    if (item.Item1.HasValue) filter = item.Item1.Value ? filter | item.Item2 : filter & ~item.Item2;
            return current with { Subscriptions = sources, ContentFilter = filter,
                FragmentTls = features?.FragmentTls ?? current.FragmentTls, RouteIranDirect = features?.RouteIranDirect ?? current.RouteIranDirect };
        }).ConfigureAwait(true);
        Load(updated);
        if (notify) SourcesChanged?.Invoke(this, EventArgs.Empty);
        return added;
    }

	public void Load(AppSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings, "settings");
		Items.Clear();
		foreach (SubscriptionSource subscription in settings.Subscriptions)
		{
			Items.Add(new SubscriptionRowViewModel(subscription));
		}
		IsEmpty = Items.Count == 0;
	}

	public async Task<string> AddAsync(string value, string? name)
	{
		string text = (value ?? string.Empty).Trim();
		if (text.Length == 0)
		{
			return Strings.Get("Subs.Empty");
		}
		if (_settingsCoordinator.Current.Subscriptions.Any((SubscriptionSource s) => string.Equals(s.Value.Trim(), text, StringComparison.Ordinal)))
		{
			return Strings.Get("Subs.Duplicate");
		}
		SubscriptionKind kind = SubscriptionSource.Classify(text);
        if (kind == SubscriptionKind.Manual)
        {
            var configs = ConfigTextExtractor.Extract(text);
            if (configs.Links.Count == 0 || configs.Rejected.Count > 0) return Strings.Get("Subs.ImportUnknown");
            text = string.Join(Environment.NewLine, configs.Links);
        }
        SubscriptionSource? source = null;
        var updated = await _settingsCoordinator.UpdateAsync(current => {
            if (current.Subscriptions.Any(s => string.Equals(s.Value.Trim(), text, StringComparison.Ordinal))) return current;
            source = new SubscriptionSource {
                Name = string.IsNullOrWhiteSpace(name)
                    ? current.NextSubscriptionName(Strings.Get(kind == SubscriptionKind.Url ? "Subs.DefaultName" : "Group.DefaultName")) : name.Trim(),
                Value = text, Kind = kind,
                ServerCount = kind == SubscriptionKind.Manual ? ConfigTextExtractor.Extract(text).Links.Count : 0
            };
            return current with { Subscriptions = current.Subscriptions.Append(source).ToArray() };
        }).ConfigureAwait(true);
        if (source == null) return Strings.Get("Subs.Duplicate");
        Load(updated);
		_logger.Log(LogLevel.Information, $"Added a {kind} source named {source.Name}.");
		SourcesChanged?.Invoke(this, EventArgs.Empty);
		return Strings.Format("Subs.Added", source.Name);
	}

	public async Task<string> EditAsync(string sourceId, string value, string name)
	{
		string text = (value ?? string.Empty).Trim();
		if (text.Length == 0)
		{
			return Strings.Get("Subs.Empty");
		}
        var kind = SubscriptionSource.Classify(text);
        if (kind == SubscriptionKind.Manual)
        {
            var configs = ConfigTextExtractor.Extract(text);
            if (configs.Links.Count == 0 || configs.Rejected.Count > 0) return Strings.Get("Subs.ImportUnknown");
            text = string.Join(Environment.NewLine, configs.Links);
        }
		string chosenName = ((!string.IsNullOrWhiteSpace(name)) ? name.Trim() : (_settingsCoordinator.Current.Subscriptions.FirstOrDefault((SubscriptionSource x) => string.Equals(x.Id, sourceId, StringComparison.Ordinal))?.Name ?? Strings.Get("Subs.DefaultName")));
		SubscriptionSource subscriptionSource = (await _settingsCoordinator.UpdateAsync((AppSettings current) =>
		{
			AppSettings appSettings = current with { };
			List<SubscriptionSource> list = new List<SubscriptionSource>();
			list.AddRange(current.Subscriptions.Select((SubscriptionSource x) => (!string.Equals(x.Id, sourceId, StringComparison.Ordinal)) ? x : x with
			{
				Value = text,
				Name = chosenName,
				Kind = kind,
                Info = x.Value == text && x.Kind == kind ? x.Info : null,
                LastUpdatedUtc = x.Value == text && x.Kind == kind ? x.LastUpdatedUtc : null,
                AccountStatus = x.Value == text && x.Kind == kind ? x.AccountStatus : Nexora.Core.Models.SubscriptionAccountStatus.ActiveOrUnknown,
                WeakPingSinceUtc = x.Value == text && x.Kind == kind ? x.WeakPingSinceUtc : null,
                WeakPingPrompted = x.Value == text && x.Kind == kind && x.WeakPingPrompted,
                ServerCount = x.Value == text && x.Kind == kind ? x.ServerCount : kind == SubscriptionKind.Manual ? ConfigTextExtractor.Extract(text).Links.Count : 0
			}));
			appSettings = appSettings with { Subscriptions = new _003C_003Ez__ReadOnlyList<SubscriptionSource>(list) };
			return appSettings;
		}).ConfigureAwait(continueOnCapturedContext: true)).Subscriptions.FirstOrDefault((SubscriptionSource x) => string.Equals(x.Id, sourceId, StringComparison.Ordinal));
		if ((object)subscriptionSource != null)
		{
			Items.FirstOrDefault((SubscriptionRowViewModel i) => i.Id == sourceId)?.Update(subscriptionSource);
		}
		SourcesChanged?.Invoke(this, EventArgs.Empty);
		return Strings.Format("Subs.Updated", chosenName);
	}

	public async Task<string> AddConfigurationAsync(string link, string? groupId, string? groupName)
	{
		if (string.IsNullOrWhiteSpace(link)) return Strings.Get("Subs.Empty");
		var result = await AddConfigurationsAsync(new[] { link }, groupId, groupName);
		return Strings.Format(result.AddedCount == 0 ? "Group.Duplicate" : "Group.Added", result.Name);
	}

    /// <summary>A pasted/file batch is one group, one settings write and one refresh.</summary>
    public async Task<ManualGroupImportResult> AddConfigurationsAsync(IEnumerable<string> links, string? groupId,
        string? groupName, bool notify = true)
    {
        var incoming = links.Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
        if (incoming.Length == 0) throw new ArgumentException("The batch contains no configurations.", nameof(links));
        if (incoming.Any(link => link.Contains('\n') || link.Contains('\r') || !ShareLinkParser.TryParse(link, out _, out _)))
            throw new FormatException("The batch contains an invalid configuration.");
        ManualGroupImportResult? result = null;
        var updated = await _settingsCoordinator.UpdateAsync(current => {
            var sources = current.Subscriptions.ToList();
            int index = sources.FindIndex(s => s.Id == groupId && s.Kind == SubscriptionKind.Manual);
            string name = string.IsNullOrWhiteSpace(groupName)
                ? current.NextSubscriptionName(Strings.Get("Group.DefaultName")) : groupName.Trim();
            var target = index >= 0 ? sources[index] : new SubscriptionSource { Name = name, Kind = SubscriptionKind.Manual };
            var merged = target.Value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
            var seen = new HashSet<string>(merged, StringComparer.Ordinal);
            int added = 0;
            foreach (string link in incoming)
                if (seen.Add(link)) { merged.Add(link); added++; }
            result = new ManualGroupImportResult(target.Id, target.Name, added);
            if (added == 0) return current;
            target = target with { Value = string.Join(Environment.NewLine, merged), ServerCount = merged.Count };
            if (index < 0) sources.Add(target); else sources[index] = target;
            return current with { Subscriptions = sources };
        }).ConfigureAwait(true);
        Load(updated);
        if (result!.AddedCount > 0)
        {
            _logger.Log(LogLevel.Information, $"Imported {result.AddedCount} configurations into one manual group.");
            if (notify) SourcesChanged?.Invoke(this, EventArgs.Empty);
        }
        return result;
    }

	public SubscriptionSource? Find(string sourceId)
	{
		return _settingsCoordinator.Current.Subscriptions.FirstOrDefault((SubscriptionSource x) => string.Equals(x.Id, sourceId, StringComparison.Ordinal));
	}

	public async Task RemoveAsync(string sourceId, bool notify = true)
	{
		SubscriptionRowViewModel row = Items.FirstOrDefault((SubscriptionRowViewModel i) => string.Equals(i.Id, sourceId, StringComparison.Ordinal));
		if (row == null)
		{
			return;
		}
		await _settingsCoordinator.UpdateAsync((AppSettings current) =>
		{
			AppSettings appSettings = current with { };
			List<SubscriptionSource> list = new List<SubscriptionSource>();
			list.AddRange(current.Subscriptions.Where((SubscriptionSource x) => !string.Equals(x.Id, row.Id, StringComparison.Ordinal)));
			appSettings = appSettings with { Subscriptions = new _003C_003Ez__ReadOnlyList<SubscriptionSource>(list) };
			return appSettings;
		}).ConfigureAwait(continueOnCapturedContext: true);
		Items.Remove(row);
		IsEmpty = Items.Count == 0;
		Message = Strings.Format("Subs.Removed", row.Name);
		if (notify) SourcesChanged?.Invoke(this, EventArgs.Empty);
	}

    public async Task RecordRefreshAsync(Nexora.Infrastructure.Network.SubscriptionServerProvider provider,
        IReadOnlySet<string> loadedIds)
    {
        if (loadedIds.Count == 0) return;
        var now = DateTimeOffset.UtcNow;
        var fetched = provider.Sources.Where(s => loadedIds.Contains(s.Id)).ToDictionary(s => s.Id);
        var saved = await _settingsCoordinator.UpdateAsync(current =>
        {
            var sources = current.Subscriptions.Select(source =>
            {
                if (!source.IsEnabled || !fetched.TryGetValue(source.Id, out var original) ||
                    original.Value != source.Value || original.Kind != source.Kind) return source;
                var info = provider.LastInfo.GetValueOrDefault(source.Id);
                if (provider.LastFailures.TryGetValue(source.Id, out var failure))
                {
                    if (failure.Account == Nexora.Core.Models.SubscriptionAccountStatus.ActiveOrUnknown) return source;
                    return source with { AccountStatus = failure.Account, Info = info ?? source.Info,
                        WeakPingSinceUtc = null, WeakPingPrompted = false };
                }
                return source with { ServerCount = provider.LastCounts.GetValueOrDefault(source.Id),
                    LastUpdatedUtc = now, Info = info,
                    AccountStatus = info?.StatusAt(now) ?? Nexora.Core.Models.SubscriptionAccountStatus.ActiveOrUnknown };
            }).ToArray();
            return current.Subscriptions.SequenceEqual(sources) ? current : current with { Subscriptions = sources };
        });
        foreach (var source in saved.Subscriptions) Items.FirstOrDefault(i => i.Id == source.Id)?.Update(source);
    }

}
