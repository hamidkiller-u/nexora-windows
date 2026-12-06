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
    private static string Normalise(string text) => text.Normalize(NormalizationForm.FormKC);
    public static bool IsSummaryLabel(string label)
    {
        var text=Normalise(label);
        return Regex.IsMatch(text,@"(?:🧍|👤|🧑|⏳|🔋)|(?:^|[\s|:])\d+(?:[.,]\d+)?\s*(?:[KMGT]B|days?|روز)(?:$|[\s|])",Options);
    }
    public static SubscriptionInfo Parse(IEnumerable<string> labels, string? userInfoHeader = null, DateTimeOffset? observed = null)
    {
        var now=observed ?? DateTimeOffset.UtcNow;
        string? account=null; long? remaining=null; DateTimeOffset? expires=null;
        foreach(var label in labels.Where(IsSummaryLabel))
        {
            var text=Normalise(label);
            var user=Regex.Match(text,@"(?:🧍|👤|🧑)(?:\uD83C[\uDFFB-\uDFFF]|[\u200D\uFE0F])*\s*[:：]\s*([^|]+)",Options);
            if(user.Success) account=user.Groups[1].Value.Trim();
            var days=Regex.Match(text,@"(?<!\d)(\d{1,6})\s*(?:days?|روز|d)(?!\p{L})",Options);
            if(days.Success && int.TryParse(days.Groups[1].Value,out int dayCount) && dayCount<=36500) expires=now.AddDays(dayCount);
            var volume=Regex.Match(text,@"(?<![\d.])([\d]+(?:[.,]\d+)?)\s*([KMGT]B)(?!\p{L})",Options);
            if(volume.Success && double.TryParse(volume.Groups[1].Value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double value))
            {
                int power="KMGT".IndexOf(char.ToUpperInvariant(volume.Groups[2].Value[0]))+1;
                double bytes=value*Math.Pow(1024,power);
                if(double.IsFinite(bytes) && bytes>=0 && bytes<=long.MaxValue)remaining=(long)bytes;
            }
        }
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
        if(fields.TryGetValue("expire",out var epoch) && epoch>0 && epoch<=253402300799)expires=DateTimeOffset.FromUnixTimeSeconds(epoch);
        return new SubscriptionInfo {AccountName=account,TotalBytes=total,UsedBytes=used,RemainingBytes=remaining,ExpiresUtc=expires,ObservedUtc=now};
    }
}
