using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;
using Nexora.Core.Models;
using Nexora.Core.Vpn;

namespace Nexora.Core.Configuration;

public sealed record AppSettings
{
	public string SubscriptionUrl { get; init; } = string.Empty;

	public IReadOnlyList<SubscriptionSource> Subscriptions { get; init; } = Array.Empty<SubscriptionSource>();

	public bool AutoUpdateSubscriptions { get; init; }

	public int AutoUpdateIntervalHours { get; init; } = 6;

	public bool AutoUpdatePrompted { get; init; }

	public TunnelMode Mode { get; init; }

	public int SocksPort { get; init; } = 10808;

	public int HttpPort { get; init; } = 10809;

	public bool AutoConnectOnStartup { get; init; }

	public bool NavRailPinned { get; init; }

	public CloseBehaviour CloseBehaviour { get; init; } = CloseBehaviour.MinimiseToTray;

	public bool StartWithWindows { get; init; }

	public bool AutoReconnect { get; init; } = true;

	public bool FailoverEnabled { get; init; } = true;

	public int MaxReconnectAttempts { get; init; } = 5;

	public string? LastServerId { get; init; }

	public string? LastServerName { get; init; }

	public IReadOnlyList<string> FavouriteServerIds { get; init; } = Array.Empty<string>();

	public IReadOnlyList<string> RecentServerIds { get; init; } = Array.Empty<string>();

	[JsonConverter(typeof(AppLanguageConverter))]
	public AppLanguage Language { get; init; }

	public AppEdition Edition { get; init; }

	public string ThemeKey { get; init; } = "default";

	public bool ColoursOnly { get; init; }

	public string AccentColour { get; init; } = string.Empty;

	public ConnectButtonShape ConnectButtonShape { get; init; }

	public string ConnectButtonText { get; init; } = string.Empty;

	public IReadOnlyList<AppearancePreset> AppearancePresets { get; init; } = Array.Empty<AppearancePreset>();

	public IReadOnlyList<ServerOverride> ServerOverrides { get; init; } = Array.Empty<ServerOverride>();

	public bool BestServerOnTop { get; init; }

	public bool UpdateOnStartup { get; init; } = true;

	public double ConnectButtonSize { get; init; } = 168.0;

	public double? CornerRoundness { get; init; }

	public double? Density { get; init; }

	public double? BorderWeight { get; init; }

	public ServerListLayout ServerListLayout { get; init; } = ServerListLayout.TwoColumns;

	public bool ConfirmBeforeDisconnect { get; init; } = true;

	public bool SortDescending { get; init; }

	public bool SortServersByName { get; init; }

    public bool UseOriginalServerOrder { get; init; }

	public IReadOnlyList<string> ServerOrder { get; init; } = Array.Empty<string>();

	public bool UseCustomOrder { get; init; }

	public string TunnelDns { get; init; } = "1.1.1.1";

	public string DirectDns { get; init; } = "8.8.8.8";

	public bool FakeDns { get; init; }

	public DomainStrategy DirectDomainStrategy { get; init; }

	public ContentFilterCategories ContentFilter { get; init; }

	public IReadOnlyList<string> SplitTunnelBypassApps { get; init; } = Array.Empty<string>();

	public bool SplitTunnelEnabled { get; init; }

	public IReadOnlyList<string> SplitTunnelBypassSites { get; init; } = Array.Empty<string>();

	public bool RouteIranDirect { get; init; }

	public bool KillSwitch { get; init; } = true;
    public int SafetyPreferenceVersion { get; init; }
    public bool FragmentTls { get; init; }
    public bool ExclusiveConnection { get; init; }

	public UsageHistory Usage { get; init; } = UsageHistory.Empty;

	public UsageHistory SubscriptionUsage { get; init; } = UsageHistory.Empty;

	public AppUsageHistory AppUsage { get; init; } = AppUsageHistory.Empty;

	public AppUsageHistory SubscriptionAppUsage { get; init; } = AppUsageHistory.Empty;

	public ConnectionHistory History { get; init; } = ConnectionHistory.Empty;

	public bool ShareOnLocalNetwork { get; init; }

	public static IReadOnlyList<string> SubscriptionSourceNames { get; } = new _003C_003Ez__ReadOnlyArray<string>(new string[2] { "سرورهای Nexora", "Nexora servers" });

	public bool TranslateServerNames { get; init; } = true;

	public bool HasSubscriptionSource => Subscriptions.Any((SubscriptionSource x) => x.FromSubscription);

	public static readonly AppSettings Default = new AppSettings();

	public AppSettings Migrated()
	{
		AppSettings appSettings = SafetyPreferenceVersion switch
        {
            0 => this with { KillSwitch = true, ExclusiveConnection = true, SafetyPreferenceVersion = 2 },
            1 => this with { KillSwitch = Mode == TunnelMode.SystemProxy || KillSwitch, SafetyPreferenceVersion = 2 },
            _ => this
        };
		if (!string.IsNullOrWhiteSpace(ConnectButtonText))
		{
			appSettings = appSettings with
			{
				ConnectButtonText = string.Empty
			};
		}
		if (string.IsNullOrWhiteSpace(SubscriptionUrl))
		{
			return appSettings;
		}
		if (Subscriptions.Any((SubscriptionSource x) => string.Equals(x.Value, SubscriptionUrl, StringComparison.OrdinalIgnoreCase)))
		{
			return appSettings with
			{
				SubscriptionUrl = string.Empty
			};
		}
		List<SubscriptionSource> subscriptions = new List<SubscriptionSource>(Subscriptions)
		{
			new SubscriptionSource
			{
				Name = "Subscription 1",
				Value = SubscriptionUrl,
				Kind = SubscriptionKind.Url
			}
		};
		return appSettings with
		{
			Subscriptions = subscriptions,
			SubscriptionUrl = string.Empty
		};
	}

	public bool ManualBatchGroupsMigrated { get; init; }

	public bool SamplesSeeded { get; init; }

	public const int CurrentSampleSourcesVersion = 2;

	public int SampleSourcesVersion { get; init; }

    // Legacy migration fields remain readable. A public release must never seed private subscriptions.
    public static IReadOnlyList<SubscriptionSource> SampleSources(AppLanguage language, DateTimeOffset now) => Array.Empty<SubscriptionSource>();
    public AppSettings WithSampleSources(AppLanguage language, DateTimeOffset now) => this;

	public IReadOnlyList<SubscriptionSource> SourcesFor(AppEdition edition)
	{
		bool wantSubscription = edition == AppEdition.Subscription;
		List<SubscriptionSource> list = new List<SubscriptionSource>();
		list.AddRange(Subscriptions.Where((SubscriptionSource x) => x.FromSubscription == wantSubscription));
		return new _003C_003Ez__ReadOnlyList<SubscriptionSource>(list);
	}

	public AppSettings WithRepairedSubscriptionSources()
	{
		List<SubscriptionSource> strays = Subscriptions.Where((SubscriptionSource x) => !x.FromSubscription && SubscriptionSourceNames.Any((string n) => string.Equals(x.Name?.Trim(), n, StringComparison.OrdinalIgnoreCase))).ToList();
		if (strays.Count == 0)
		{
			return this;
		}
		List<SubscriptionSource> list = new List<SubscriptionSource>();
		list.AddRange(Subscriptions.Select((SubscriptionSource x) => (!strays.Contains(x)) ? x : x with
		{
			FromSubscription = true
		}));
		return this with { Subscriptions = new _003C_003Ez__ReadOnlyList<SubscriptionSource>(list) };
	}

	public UsageHistory UsageFor(AppEdition edition)
	{
		if (edition != AppEdition.Subscription)
		{
			return Usage;
		}
		return SubscriptionUsage;
	}

	public AppSettings WithUsage(AppEdition edition, UsageHistory usage)
	{
		if (edition != AppEdition.Subscription)
		{
			return this with
			{
				Usage = usage
			};
		}
		return this with
		{
			SubscriptionUsage = usage
		};
	}

	public AppUsageHistory AppUsageFor(AppEdition edition)
	{
		if (edition != AppEdition.Subscription)
		{
			return AppUsage;
		}
		return SubscriptionAppUsage;
	}

	public AppSettings WithAppUsage(AppEdition edition, AppUsageHistory usage)
	{
		if (edition != AppEdition.Subscription)
		{
			return this with
			{
				AppUsage = usage
			};
		}
		return this with
		{
			SubscriptionAppUsage = usage
		};
	}

	public AppSettings WithoutSubscriptionSources()
	{
		List<SubscriptionSource> list = new List<SubscriptionSource>();
		list.AddRange(Subscriptions.Where((SubscriptionSource x) => !x.FromSubscription));
		return this with { Subscriptions = new _003C_003Ez__ReadOnlyList<SubscriptionSource>(list) };
	}

	public string NextSubscriptionName(string prefix)
	{
		var used = new HashSet<int>();
		foreach (SubscriptionSource subscription in Subscriptions)
		{
			string name = subscription.Name.Trim();
            if (!name.StartsWith(prefix + " ", StringComparison.OrdinalIgnoreCase)) continue;
            string suffix = name.Substring(prefix.Length).Trim();
            // Accept older Persian/Arabic digit names as occupied slots too.
            suffix = string.Concat(suffix.Select(c => char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : c));
            if (int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number > 0)
                used.Add(number);
		}
        int next = 1;
        while (used.Contains(next)) next++;
		return prefix + " " + next.ToString(CultureInfo.InvariantCulture);
	}

    private static int NextAvailablePort(int after, params int[] used)
    {
        int candidate = after;
        do {
            candidate = candidate >= 65535 || candidate < 1024 ? 1025 : candidate + 1;
        } while (Array.IndexOf(used, candidate) >= 0);
        return candidate;
    }

	public VpnOptions ToVpnOptions()
	{
		int stats = NextAvailablePort(Math.Max(SocksPort, HttpPort), SocksPort, HttpPort);
        int bridge = NextAvailablePort(stats, SocksPort, HttpPort, stats);
		return new VpnOptions
		{
			SocksPort = SocksPort,
			HttpPort = HttpPort,
			StatsPort = stats,
			BridgeStatsPort = bridge,
			Mode = Mode, TunnelDns = TunnelDns, DirectDns = DirectDns,
			FakeDns = FakeDns, DirectDomainStrategy = DirectDomainStrategy,
			ContentFilter = ContentFilter, ShareOnLocalNetwork = ShareOnLocalNetwork,
			SplitTunnelBypassApps = SplitTunnelEnabled ? SplitTunnelBypassApps : Array.Empty<string>(),
			SplitTunnelBypassSites = SplitTunnelEnabled ? SplitTunnelBypassSites : Array.Empty<string>(),
			RouteIranDirect = RouteIranDirect, KillSwitch = KillSwitch, FragmentTls = FragmentTls, ExclusiveConnection = ExclusiveConnection
		};
	}
}
