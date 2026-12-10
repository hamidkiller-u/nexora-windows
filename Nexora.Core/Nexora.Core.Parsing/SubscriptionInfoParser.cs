using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Nexora.Core.Models;

namespace Nexora.Core.Parsing;

public static class SubscriptionInfoParser
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static string Normalise(string text) => new(text.Normalize(NormalizationForm.FormKC)
        .Select(c => c is >= '۰' and <= '۹' ? (char)('0'+c-'۰') : c is >= '٠' and <= '٩' ? (char)('0'+c-'٠') : c).ToArray());
    public static bool IsSummaryLabel(string label)
    {
        var text=Normalise(label);
        return Regex.IsMatch(text,@"(?:🧍|👤|🧑|⏳|🔋)|(?:^|[\s|:])\d+(?:[.,]\d+)?\s*(?:[KMGT]B|days?|روز|hours?|ساعت|minutes?|دقیقه|d|h|min)(?:$|[\s|])",Options);
    }
    public static string? DecodeProfileTitle(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.Length > 1024 || value.Any(char.IsControl)) return null;
        string title = value.Trim().Trim('"', '\'');
        if (title.StartsWith("base64:", StringComparison.OrdinalIgnoreCase))
            title = title.Substring("base64:".Length).Trim();
        if (Base64Text.TryDecodeUtf8(title, out var decoded) && !string.IsNullOrWhiteSpace(decoded) &&
            decoded.All(c => !char.IsControl(c) && c != '\uFFFD') && decoded.Any(char.IsLetterOrDigit)) title = decoded;
        return CleanAccountName(title);
    }

    private static string? ReadAccountLabel(string text)
    {
        var match = Regex.Match(text,
            @"(?:^|[;\s])(?:#\s*)?(?:profile[-_ ]?title|subscription[-_ ]?(?:name|title)|account[-_ ]?name|username|user)\s*[:=]\s*([^;|\r\n]+)", Options);
        return match.Success ? DecodeProfileTitle(match.Groups[1].Value.Trim()) : null;
    }

    private static string? CleanAccountName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.Any(char.IsControl)) return null;
        string cleaned;
        try { cleaned = value.Normalize(NormalizationForm.FormKC).Replace("\uFEFF", ""); }
        catch (ArgumentException) { return null; }
        cleaned = cleaned.Trim().Trim('"', '\'');
        if (cleaned.Length == 0 || cleaned.Length > 128) return null;
        if (new[] { "subscription", "subscribe", "profile", "default", "اشتراک" }
            .Contains(cleaned, StringComparer.OrdinalIgnoreCase)) return null;
        return cleaned;
    }

    public static SubscriptionInfo Parse(IEnumerable<string> labels, string? userInfoHeader = null,
        DateTimeOffset? observed = null, string? profileTitle = null, string? fileName = null)
    {
        ArgumentNullException.ThrowIfNull(labels);
        var now=observed ?? DateTimeOffset.UtcNow;
        string? account=DecodeProfileTitle(profileTitle) ?? DecodeProfileTitle(fileName); long? remaining=null; DateTimeOffset? expires=null;
        bool approximateExpiry=false;
        foreach(var label in labels)
        {
            if (account == null) account = ReadAccountLabel(label);
            if (!IsSummaryLabel(label)) continue;
            var text=Normalise(label);
            var user=Regex.Match(text,@"(?:🧍|👤|🧑)(?:\uD83C[\uDFFB-\uDFFF]|[\u200D\uFE0F])*\s*[:：]\s*([^|]+)",Options);
            if(account == null && user.Success) account=CleanAccountName(user.Groups[1].Value);
            if (account == null)
            {
                var panelUser = Regex.Match(text, @"(?:👤|🧍|🧑)[^|]*\|\s*([^|]+)$", Options);
                if (panelUser.Success) account = CleanAccountName(panelUser.Groups[1].Value);
            }
            var days=Regex.Match(text,@"(?<!\d)(\d{1,6})\s*(?:days?|روز|d)(?!\p{L})",Options);
            if(days.Success && int.TryParse(days.Groups[1].Value,out int dayCount) && dayCount<=36500)
            {
                // Provider day counters are rounded. Zero days can still mean hours.
                expires=now.AddDays(Math.Max(1,dayCount)); approximateExpiry=true;
            }
            var hours=Regex.Match(text,@"(?<!\d)(\d{1,6})\s*(?:hours?|ساعت|h)(?!\p{L})",Options);
            var minutes=Regex.Match(text,@"(?<!\d)(\d{1,6})\s*(?:minutes?|دقیقه|min)(?!\p{L})",Options);
            if(hours.Success || minutes.Success)
            {
                int d=days.Success?int.Parse(days.Groups[1].Value,CultureInfo.InvariantCulture):0;
                int h=hours.Success?int.Parse(hours.Groups[1].Value,CultureInfo.InvariantCulture):0;
                int m=minutes.Success?int.Parse(minutes.Groups[1].Value,CultureInfo.InvariantCulture):0;
                if(d<=36500 && h<=876000 && m<=52560000)
                { expires=now.AddDays(d).AddHours(h).AddMinutes(m);approximateExpiry=false; }
            }
            var volume=Regex.Match(text,@"(?<![\d.])([\d]+(?:[.,]\d+)?)\s*([KMGT]B)(?!\p{L})",Options);
            if(volume.Success && double.TryParse(volume.Groups[1].Value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double value))
            {
                int power="KMGT".IndexOf(char.ToUpperInvariant(volume.Groups[2].Value[0]))+1;
                double bytes=value*Math.Pow(1024,power);
                if(double.IsFinite(bytes) && bytes>=0 && bytes<=long.MaxValue)remaining=(long)bytes;
            }
        }
        if (account == null) account = ReadAccountLabel(userInfoHeader ?? string.Empty);
        var fields=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        foreach(Match match in Regex.Matches(userInfoHeader??"",@"(?:^|;)\s*(upload|download|total|expire)\s*=\s*(\d+)\s*(?=;|$)",Options))
            if(long.TryParse(match.Groups[2].Value,out var n))fields[match.Groups[1].Value]=n;
        long? total=fields.TryGetValue("total",out var t) && t>0?t:null;
        long? used=null;
        if(fields.ContainsKey("upload") || fields.ContainsKey("download"))
        {
            var up=fields.GetValueOrDefault("upload");var down=fields.GetValueOrDefault("download");
            used=up>long.MaxValue-down?long.MaxValue:up+down;
        }
        if(total.HasValue && used.HasValue)remaining=Math.Max(0,total.Value-used.Value);
        if(fields.TryGetValue("expire",out var epoch) && epoch>0 && epoch<=253402300799)
        { expires=DateTimeOffset.FromUnixTimeSeconds(epoch); approximateExpiry=false; }
        return new SubscriptionInfo {AccountName=account,TotalBytes=total,UsedBytes=used,RemainingBytes=remaining,ExpiresUtc=expires,ExpiryIsApproximate=approximateExpiry,ObservedUtc=now};
    }
}
