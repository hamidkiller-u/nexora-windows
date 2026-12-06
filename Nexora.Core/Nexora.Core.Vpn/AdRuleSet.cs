using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;

namespace Nexora.Core.Vpn;

public sealed record AdRuleSet
{
	public required IReadOnlyList<string> Blocked { get; init; }

	public required IReadOnlyList<string> Allowed { get; init; }

	public int Version { get; init; }

	public string Updated { get; init; } = string.Empty;

	public static IReadOnlyList<string> Essential { get; } = new _003C_003Ez__ReadOnlyArray<string>(new string[6] { "youtube.com", "youtu.be", "googlevideo.com", "ytimg.com", "ggpht.com", "youtube-nocookie.com" });

	public static readonly AdRuleSet Empty = new AdRuleSet
	{
		Blocked = Array.Empty<string>(),
		Allowed = Array.Empty<string>()
	};

	public bool IsAllowed(string domain)
	{
		ArgumentNullException.ThrowIfNull(domain, "domain");
		foreach (string item in Allowed)
		{
			if (Matches(domain, item))
			{
				return true;
			}
		}
		return false;
	}

	public bool IsBlocked(string domain)
	{
		ArgumentNullException.ThrowIfNull(domain, "domain");
		if (IsAllowed(domain))
		{
			return false;
		}
		foreach (string item in Blocked)
		{
			if (Matches(domain, item))
			{
				return true;
			}
		}
		return false;
	}

	private static bool Matches(string domain, string rule)
	{
		if (!domain.Equals(rule, StringComparison.OrdinalIgnoreCase))
		{
			if (domain.Length > rule.Length)
			{
				int num = rule.Length + 1;
				if (domain[domain.Length - num] == '.')
				{
					return domain.EndsWith(rule, StringComparison.OrdinalIgnoreCase);
				}
			}
			return false;
		}
		return true;
	}

	public static AdRuleSet Parse(string? text)
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		int version = 0;
		string updated = string.Empty;
		if (string.IsNullOrWhiteSpace(text))
		{
			return Empty;
		}
		string[] array = text.Split(new char[2] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string text2 = array[i].Trim();
			if (text2.Length == 0 || text2.StartsWith('#'))
			{
				continue;
			}
			int num = text2.IndexOfAny(new char[2] { ' ', '\t' });
			if (num <= 0)
			{
				continue;
			}
			string text3 = text2.Substring(0, num).ToLowerInvariant();
			string text4 = text2.Substring(num + 1).Trim().ToLowerInvariant();
			if (text4.Length == 0)
			{
				continue;
			}
			switch (text3)
			{
			case "block":
				list.Add(text4);
				break;
			case "allow":
				list2.Add(text4);
				break;
			case "version":
			{
				if (int.TryParse(text4, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
				{
					version = result;
				}
				break;
			}
			case "updated":
				updated = text4;
				break;
			}
		}
		return new AdRuleSet
		{
			Blocked = list.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
			Allowed = list2.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
			Version = version,
			Updated = updated
		};
	}

	public static bool TryAccept(AdRuleSet current, AdRuleSet candidate, [NotNullWhen(true)] out AdRuleSet? accepted, out string reason)
	{
		ArgumentNullException.ThrowIfNull(current, "current");
		ArgumentNullException.ThrowIfNull(candidate, "candidate");
		accepted = null;
		if (candidate.Version <= current.Version)
		{
			reason = "The replacement is not newer than the rules already in use.";
			return false;
		}
		if (candidate.Blocked.Count == 0)
		{
			reason = "The replacement contains no rules.";
			return false;
		}
		foreach (string item in Essential)
		{
			if (!candidate.IsAllowed(item))
			{
				reason = "The replacement no longer protects " + item + ".";
				return false;
			}
		}
		accepted = candidate;
		reason = string.Empty;
		return true;
	}
}
