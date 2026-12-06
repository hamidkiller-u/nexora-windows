using System;
using Nexora.App.Localization;
using Nexora.Core.Configuration;
using Nexora.Core.Models;

namespace Nexora.App.ViewModels;

public sealed class SubscriptionCardViewModel(SubscriptionSource source, SubscriptionInfo info, int count)
{
    public string SourceId => source.Id;
    public string Title => info.AccountName ?? source.Name;
    public string Subtitle => Strings.Format("SubCard.Servers",count);
    public string Updated => source.LastUpdatedUtc is { } time ? Strings.Format("SubCard.Updated",time.ToLocalTime().ToString("HH:mm")) : "";
    public bool HasUsage => info.TotalBytes.HasValue || info.RemainingBytes.HasValue;
    public bool HasProgress => info.TotalBytes is > 0 && info.UsedBytes.HasValue;
    public double UsedPercent => HasProgress? Math.Clamp(100d*info.UsedBytes!.Value/info.TotalBytes!.Value,0,100):0;
    public string UsedAmount => info.UsedBytes is {} used ? Size(used) : "—";
    public string TotalAmount => info.TotalBytes is {} total ? Size(total) : "—";
    public string PercentLabel => HasProgress ? Strings.Format("SubCard.Percent", UsedPercent.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)) : "";
    public string RemainingLabel => info.RemainingBytes is {} remaining ? Strings.Format("SubCard.Remaining", Size(remaining)) : Volume;
    public string Volume => info.TotalBytes is > 0 && info.UsedBytes.HasValue
        ? Strings.Format("SubCard.Used",Size(info.UsedBytes.Value),Size(info.TotalBytes.Value))
        : info.RemainingBytes.HasValue?Strings.Format("SubCard.Remaining",Size(info.RemainingBytes.Value)):Strings.Get("SubCard.NoVolume");
    public string Expiry => info.ExpiresUtc is {} time ? Strings.Format("SubCard.Days",Math.Max(0,(int)Math.Ceiling((time-DateTimeOffset.UtcNow).TotalDays))) : Strings.Get("SubCard.NoExpiry");
    private static string Size(long bytes) => ByteSize.Number(bytes)+" "+ByteSize.Unit(bytes);
}
