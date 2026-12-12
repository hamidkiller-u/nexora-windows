using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nexora.App.Localization;

public static class ServerLabel
{
	private static readonly string[] NoticeWords = new string[]
	{
		"بروزرسانی", "به\u200cروزرسانی", "بروز رسانی", "اشتراکتون", "اشتراک خود", "تمدید", "کانال", "پشتیبانی", "تلگرام", "عضو",
		"غیرفعال", "غیر فعال", "غیر‌فعال", "مسدود", "disabled", "suspended", "deactivated", "update", "renew", "subscribe", "channel", "support", "telegram", "expired", "expire", "please", "notice"
	};

	private static readonly Regex QuotaPattern = new Regex("\\d+([.,]\\d+)?\\s*(GB|MB|TB|گیگ|مگ)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex ExpiryPattern = new Regex("(\\d+\\s*(روز|day|days))|(\\d{4}[-/]\\d{1,2}[-/]\\d{1,2})|(\\d{1,2}[-/]\\d{1,2}[-/]\\d{4})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly string[] ExpiryWords = new string[12]
	{
		"روز", "تاریخ", "انقضا", "منقضی", "مهلت", "باقی\u200cمانده", "باقیمانده", "expiry", "expires", "remaining",
		"valid until", "left"
	};

	private static readonly Regex VersionPattern = new Regex("\\(\\s*v\\s*\\d+(\\.\\d+)*\\s*\\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex DecorationPattern = new Regex("[\\u293C-\\u293D\\u297C-\\u297F\\u27E6\\u27E7\\u3010\\u3011\\u300A\\u300B\\u300C\\u300D\\u300E\\u300F\\u226A\\u226B\\uFF5C\\u2502\\u200B-\\u200F\\uFEFF]+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	private static readonly Regex SpacePattern = new Regex("\\s{2,}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

	public static string Glyph(ServerRowKind kind)
	{
		return kind switch
		{
			ServerRowKind.Account => "\ud83d\udc64", 
			ServerRowKind.Quota => "\ud83d\udcca", 
			ServerRowKind.Expiry => "\ud83d\udcc5", 
			ServerRowKind.Notice => "\ud83d\udce2", 
			_ => string.Empty, 
		};
	}

	public static string Normalise(string? label)
	{
		string raw = Countries.StripFlagEmoji(label ?? string.Empty);
		var valid = new StringBuilder(raw.Length);
		foreach (Rune rune in raw.EnumerateRunes()) valid.Append(rune.ToString());
		string text = valid.ToString().Normalize(NormalizationForm.FormKC);
		var readable = new StringBuilder(text.Length);
		foreach (Rune rune in text.EnumerateRunes())
		{
			int value = rune.Value;
			// Unicode does not compatibility-normalise negative squared/circled letters.
			if (value >= 0x1F170 && value <= 0x1F189) readable.Append((char)('A' + value - 0x1F170));
			else if (value >= 0x1F150 && value <= 0x1F169) readable.Append((char)('A' + value - 0x1F150));
			else readable.Append(rune.ToString());
		}
		return readable.ToString().Trim();
	}

	public static ServerRowKind Classify(string? label)
	{
		string text = Normalise(label);
		if (text.Length == 0)
		{
			return ServerRowKind.Location;
		}
        // Channel handles are labels, not instructions or account-status notices.
        text = Regex.Replace(text, @"https?://\S+|@[^\s|]+", " ", RegexOptions.IgnoreCase);
        if (Regex.IsMatch(text, "غیرفعال|غیر فعال|غیر‌فعال|مسدود|disabled|suspended|deactivated", RegexOptions.IgnoreCase)) return ServerRowKind.Notice;
        if (Nexora.Core.Parsing.SubscriptionInfoParser.IsSummaryLabel(label ?? "")) return ServerRowKind.Account;
        if (Countries.Resolve(null, text) != null) return ServerRowKind.Location;
		string[] noticeWords = NoticeWords;
		foreach (string value in noticeWords)
		{
			if (text.Contains(value, StringComparison.OrdinalIgnoreCase))
			{
				return ServerRowKind.Notice;
			}
		}
		if (Nexora.Core.Parsing.SubscriptionInfoParser.IsSummaryLabel(label ?? "")) return ServerRowKind.Account;
		if (text.Contains("\ud83d\udc64", StringComparison.Ordinal) || text.Contains("\ud83e\uddd1", StringComparison.Ordinal) || (VersionPattern.IsMatch(text) && Countries.Resolve(null, text) == null))
		{
			return ServerRowKind.Account;
		}
		if (text.Contains("\ud83d\udcca", StringComparison.Ordinal) || text.Contains('⌛') || text.Contains('∞') || QuotaPattern.IsMatch(text))
		{
			return ServerRowKind.Quota;
		}
		return ServerRowKind.Location;
	}

	public static string Display(string? label)
	{
		return StripDecoration(WithoutEndpointAddress(Normalise(label)));
	}

    public static string WithoutEndpointAddress(string label)
    {
        string cleaned = LabelTranslator.TransformUnprotected(label, part => Regex.Replace(part,
            @"(?<![\p{L}\p{Nd}])(?:\[[0-9a-fA-F:]+\]|(?:\d{1,3}\.){3}\d{1,3}|[0-9a-fA-F]*:[0-9a-fA-F:]+)(?::\d{1,5})?(?![\p{L}\p{Nd}])",
            match => {
                string candidate = match.Value;
                if (candidate.StartsWith('[')) candidate = candidate[1..candidate.IndexOf(']')];
                else if (candidate.Contains('.') && candidate.Contains(':')) candidate = candidate[..candidate.LastIndexOf(':')];
                return System.Net.IPAddress.TryParse(candidate, out _) ? " " : match.Value;
            }));
        cleaned = Regex.Replace(cleaned, @"\(\s*\)|\[\s*\]", " ");
        cleaned = SpacePattern.Replace(cleaned, " ").Trim(' ', '|', '-', '_', '·', ',', '،');
        // A bare endpoint is still a useful fallback when the provider supplied no name.
        return cleaned.Any(char.IsLetter) ? cleaned : label;
    }

	/// <summary>
	/// Removes the decoration a provider wraps around a server label (⥽…⥼, 【…】, invisible marks)
	/// so "⥽CA⥼🇨🇦" is read as "CA" and nothing artificial is left to show next to a country name.
	/// </summary>
	public static string StripDecoration(string? label)
	{
		string text = Normalise(label);
		if (text.Length == 0)
		{
			return string.Empty;
		}
		text = DecorationPattern.Replace(text, " ");
		var readable = new StringBuilder(text.Length);
		foreach (Rune rune in text.EnumerateRunes())
		{
			UnicodeCategory category = Rune.GetUnicodeCategory(rune);
			if (Rune.IsLetterOrDigit(rune) || Rune.IsWhiteSpace(rune) || rune.Value == 0x200C ||
				(category == UnicodeCategory.NonSpacingMark && rune.Value is not (>= 0xFE00 and <= 0xFE0F)) ||
				(rune.IsAscii && ".-_/:@#%+()".Contains((char)rune.Value)))
				readable.Append(rune.ToString());
			else readable.Append(' ');
		}
		text = readable.ToString();
		text = SpacePattern.Replace(text, " ");
		return text.Trim();
	}
}
