using System;
using System.Text.Json.Serialization;

namespace Nexora.Core.Configuration;

public sealed record SubscriptionSource
{
	public string Id { get; init; } = Guid.CreateVersion7().ToString("n");

	public string Name { get; init; } = string.Empty;

	public string Value { get; init; } = string.Empty;

	public SubscriptionKind Kind { get; init; }

	public bool IsEnabled { get; init; } = true;

	public bool FromSubscription { get; init; }

	public DateTimeOffset AddedUtc { get; init; } = DateTimeOffset.UtcNow;

	public DateTimeOffset? LastUpdatedUtc { get; init; }

	public int ServerCount { get; init; }

    public Nexora.Core.Models.SubscriptionInfo? Info { get; init; }

    public Nexora.Core.Models.SubscriptionAccountStatus AccountStatus { get; init; }

    public DateTimeOffset? WeakPingSinceUtc { get; init; }
    public bool WeakPingPrompted { get; init; }

    public bool IsInactiveAt(DateTimeOffset now) =>
        AccountStatus != Nexora.Core.Models.SubscriptionAccountStatus.ActiveOrUnknown ||
        (Info?.StatusAt(now) ?? Nexora.Core.Models.SubscriptionAccountStatus.ActiveOrUnknown) !=
            Nexora.Core.Models.SubscriptionAccountStatus.ActiveOrUnknown;

	[JsonIgnore]
	public bool LastAttemptFailed { get; init; }

	public static SubscriptionKind Classify(string text)
	{
		string text2 = (text ?? string.Empty).TrimStart();
		string[] array = new string[10] { "vless://", "vmess://", "trojan://", "ss://", "ssr://", "hysteria://", "hysteria2://", "hy2://", "tuic://", "dnstt://" };
		foreach (string value in array)
		{
			if (text2.StartsWith(value, StringComparison.OrdinalIgnoreCase))
			{
				return SubscriptionKind.Manual;
			}
		}
		if (!System.Linq.Enumerable.Any(text2.Trim(), char.IsWhiteSpace) && Uri.TryCreate(text2.Trim(), UriKind.Absolute, out var uri) &&
            uri.Scheme is "http" or "https" && !string.IsNullOrWhiteSpace(uri.Host))
		{
			return SubscriptionKind.Url;
		}
		return SubscriptionKind.Manual;
	}
}
