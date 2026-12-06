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
using Nexora.Core.Vpn;

namespace Nexora.App.ViewModels;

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
        int added = 0;
        var updated = await _settingsCoordinator.UpdateAsync(current => {
            var sources = current.Subscriptions.ToList();
            foreach (var entry in entries)
            {
                string value = entry.Value.Trim();
                if (entry.IsSubscription)
                {
                    if (sources.Any(s => s.Kind == SubscriptionKind.Url && s.Value.Trim().Equals(value, StringComparison.Ordinal))) continue;
                    sources.Add(new SubscriptionSource { Name = entry.Name ?? Strings.Get("Subs.DefaultName"), Value = value, Kind = SubscriptionKind.Url });
                    added++;
                    continue;
                }
                string name = entry.Name ?? Strings.Get("Group.DefaultName");
                int index = sources.FindIndex(s => s.Kind == SubscriptionKind.Manual && s.Name.Equals(name, StringComparison.Ordinal));
                var target = index < 0 ? new SubscriptionSource { Name = name, Kind = SubscriptionKind.Manual } : sources[index];
                var lines = target.Value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
                var seen = new HashSet<string>(lines, StringComparer.Ordinal);
                foreach (string link in value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    if (seen.Add(link.Trim())) { lines.Add(link.Trim()); added++; }
                if (lines.Count == 0) continue;
                target = target with { Value = string.Join(Environment.NewLine, lines) };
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
		if (_settingsCoordinator.Current.Subscriptions.Any((SubscriptionSource s) => string.Equals(s.Value.Trim(), text, StringComparison.OrdinalIgnoreCase)))
		{
			return Strings.Get("Subs.Duplicate");
		}
		SubscriptionKind kind = SubscriptionSource.Classify(text);
		string chosenName = (string.IsNullOrWhiteSpace(name) ? _settingsCoordinator.Current.NextSubscriptionName(Strings.Get("Subs.DefaultName")) : name.Trim());
		SubscriptionSource source = new SubscriptionSource
		{
			Name = chosenName,
			Value = text,
			Kind = kind
		};
		await _settingsCoordinator.UpdateAsync((AppSettings current) =>
		{
			AppSettings appSettings = current with { };
			// Continue updating the same immutable settings value.
			IReadOnlyList<SubscriptionSource> subscriptions = current.Subscriptions;
			int num = 0;
			SubscriptionSource[] array = new SubscriptionSource[1 + subscriptions.Count];
			foreach (SubscriptionSource item in subscriptions)
			{
				array[num] = item;
				num++;
			}
			array[num] = source;
			appSettings = appSettings with { Subscriptions = new _003C_003Ez__ReadOnlyArray<SubscriptionSource>(array) };
			return appSettings;
		}).ConfigureAwait(continueOnCapturedContext: true);
		Items.Add(new SubscriptionRowViewModel(source));
		IsEmpty = false;
		_logger.Log(LogLevel.Information, $"Added a {kind} source named {chosenName}.");
		SourcesChanged?.Invoke(this, EventArgs.Empty);
		return Strings.Format("Subs.Added", chosenName);
	}

	public async Task<string> EditAsync(string sourceId, string value, string name)
	{
		string text = (value ?? string.Empty).Trim();
		if (text.Length == 0)
		{
			return Strings.Get("Subs.Empty");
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
				Kind = SubscriptionSource.Classify(text)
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

	public async Task<string> AddConfigurationAsync(string link, string? groupId, string groupName)
	{
		string text = (link ?? string.Empty).Trim();
		if (text.Length == 0)
		{
			return Strings.Get("Subs.Empty");
		}
		AppSettings current = _settingsCoordinator.Current;
		SubscriptionSource target = ((groupId == null) ? null : current.Subscriptions.FirstOrDefault((SubscriptionSource x) => string.Equals(x.Id, groupId, StringComparison.Ordinal) && x.Kind == SubscriptionKind.Manual));
		if ((object)target != null && ContainsLink(target.Value, text))
		{
			return Strings.Format("Group.Duplicate", target.Name);
		}
		string chosenName = (string.IsNullOrWhiteSpace(groupName) ? Strings.Get("Group.DefaultName") : groupName.Trim());
		if ((object)target == null)
		{
			SubscriptionSource created = new SubscriptionSource
			{
				Name = chosenName,
				Value = text,
				Kind = SubscriptionKind.Manual
			};
			await _settingsCoordinator.UpdateAsync((AppSettings existing) =>
			{
				AppSettings appSettings = existing with { };
				// Continue updating the same immutable settings value.
				IReadOnlyList<SubscriptionSource> subscriptions = existing.Subscriptions;
				int num = 0;
				SubscriptionSource[] array = new SubscriptionSource[1 + subscriptions.Count];
				foreach (SubscriptionSource item in subscriptions)
				{
					array[num] = item;
					num++;
				}
				array[num] = created;
				appSettings = appSettings with { Subscriptions = new _003C_003Ez__ReadOnlyArray<SubscriptionSource>(array) };
				return appSettings;
			}).ConfigureAwait(continueOnCapturedContext: true);
			Items.Add(new SubscriptionRowViewModel(created));
			IsEmpty = false;
		}
		else
		{
			string merged = target.Value.TrimEnd() + Environment.NewLine + text;
			SubscriptionSource subscriptionSource = (await _settingsCoordinator.UpdateAsync((AppSettings existing) =>
			{
				AppSettings appSettings = existing with { };
				List<SubscriptionSource> list = new List<SubscriptionSource>();
				list.AddRange(existing.Subscriptions.Select((SubscriptionSource x) => (!string.Equals(x.Id, target.Id, StringComparison.Ordinal)) ? x : x with
				{
					Value = merged
				}));
				appSettings = appSettings with { Subscriptions = new _003C_003Ez__ReadOnlyList<SubscriptionSource>(list) };
				return appSettings;
			}).ConfigureAwait(continueOnCapturedContext: true)).Subscriptions.FirstOrDefault((SubscriptionSource x) => string.Equals(x.Id, target.Id, StringComparison.Ordinal));
			if ((object)subscriptionSource != null)
			{
				Items.FirstOrDefault((SubscriptionRowViewModel i) => i.Id == target.Id)?.Update(subscriptionSource);
			}
		}
		_logger.Log(LogLevel.Information, "Added a configuration to the group \"" + chosenName + "\".");
		SourcesChanged?.Invoke(this, EventArgs.Empty);
		return Strings.Format("Group.Added", chosenName);
	}

	private static bool ContainsLink(string groupValue, string link)
	{
		return groupValue.Split(new char[2] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Any((string line) => string.Equals(line.Trim(), link, StringComparison.OrdinalIgnoreCase));
	}

	public SubscriptionSource? Find(string sourceId)
	{
		return _settingsCoordinator.Current.Subscriptions.FirstOrDefault((SubscriptionSource x) => string.Equals(x.Id, sourceId, StringComparison.Ordinal));
	}

	public async Task RemoveAsync(string sourceId)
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
		SourcesChanged?.Invoke(this, EventArgs.Empty);
	}

	public async Task RecordCountsAsync(IReadOnlyDictionary<string, int> countsBySourceId, IReadOnlyDictionary<string, Nexora.Core.Models.SubscriptionInfo>? info = null)
	{
		ArgumentNullException.ThrowIfNull(countsBySourceId, "countsBySourceId");
		foreach (SubscriptionSource source in (await _settingsCoordinator.UpdateAsync((AppSettings current) =>
		{
			AppSettings appSettings = current with { };
			List<SubscriptionSource> list = new List<SubscriptionSource>();
			list.AddRange(current.Subscriptions.Select((SubscriptionSource s) => (!countsBySourceId.TryGetValue(s.Id, out var value)) ? s : s with
			{
				ServerCount = value,
				LastUpdatedUtc = DateTimeOffset.UtcNow,
                Info = info != null && info.TryGetValue(s.Id, out var details) ? details : s.Info
			}));
			appSettings = appSettings with { Subscriptions = new _003C_003Ez__ReadOnlyList<SubscriptionSource>(list) };
			return appSettings;
		}).ConfigureAwait(continueOnCapturedContext: true)).Subscriptions)
		{
			Items.FirstOrDefault((SubscriptionRowViewModel i) => i.Id == source.Id)?.Update(source);
		}
	}
}
