using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Nexora.App.Localization;
using Nexora.Core.Configuration;
using Nexora.Core.Models;

namespace Nexora.App.ViewModels;

public sealed class SubscriptionCardViewModel(SubscriptionSource source, SubscriptionInfo info, int count,
    IEnumerable<ServerRowViewModel>? rows = null, string? tag = null) : ObservableObject
{
    private readonly ServerRowViewModel[] _rows = rows?.ToArray() ?? Array.Empty<ServerRowViewModel>();
    public string SourceId => source.Id;
    public string Tag => tag ?? Strings.Get("Subs.DefaultName");
    public string Subtitle => Strings.Format("SubCard.Servers",count);
    public string Protocols => SourceSummary.Protocols(source, _rows);
    public string Countries => SourceSummary.Countries(_rows);
    public bool HasDetails => _rows.Length > 0;
    public string Updated => source.LastUpdatedUtc is { } time ? Strings.Format("SubCard.Updated",UpdateTime.Format(time, DateTimeOffset.UtcNow)) : "";
    public bool HasUsage => info.TotalBytes.HasValue || info.RemainingBytes.HasValue;
    public bool HasProgress => info.TotalBytes is > 0 && info.UsedBytes.HasValue;
    public double UsedPercent => HasProgress? Math.Clamp(100d*info.UsedBytes!.Value/info.TotalBytes!.Value,0,100):0;
    public string UsedAmount => info.UsedBytes is {} used ? Size(used) : "—";
    public string TotalAmount => info.TotalBytes is {} total ? Size(total) : "—";
    public string UsedNumber => info.UsedBytes is {} used ? ByteSize.Number(used) : "—";
    public string UsedUnit => info.UsedBytes is {} used ? ByteSize.Unit(used) : "";
    public string TotalNumber => info.TotalBytes is {} total ? ByteSize.Number(total) : "—";
    public string TotalUnit => info.TotalBytes is {} total ? ByteSize.Unit(total) : "";
    public string RefreshHint => Strings.Format("Subs.RefreshThis", Tag);
    public string PercentLabel => HasProgress ? Strings.Format("SubCard.Percent", UsedPercent.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)) : "";
    public string RemainingLabel => info.RemainingBytes is {} remaining ? Strings.Format("SubCard.Remaining", Size(remaining)) : Volume;
    public string Volume => info.TotalBytes is > 0 && info.UsedBytes.HasValue
        ? Strings.Format("SubCard.Used",Size(info.UsedBytes.Value),Size(info.TotalBytes.Value))
        : info.RemainingBytes.HasValue?Strings.Format("SubCard.Remaining",Size(info.RemainingBytes.Value)):Strings.Get("SubCard.NoVolume");
    public string Expiry => FormatExpiry(info, DateTimeOffset.UtcNow);
    public string? AccountWarning
    {
        get
        {
            var status = source.AccountStatus != SubscriptionAccountStatus.ActiveOrUnknown
                ? source.AccountStatus : info.StatusAt(DateTimeOffset.UtcNow);
            return status == SubscriptionAccountStatus.ActiveOrUnknown ? null : DashboardViewModel.DescribeSubscriptionAccount(status);
        }
    }

    public void RefreshExpiry()
    {
        OnPropertyChanged(nameof(Expiry));
        OnPropertyChanged(nameof(Updated));
        OnPropertyChanged(nameof(AccountWarning));
    }
    public static string FormatExpiry(SubscriptionInfo info, DateTimeOffset now)
    {
        if (info.ExpiresUtc is not {} expiry) return Strings.Get("SubCard.NoExpiry");
        var remaining = expiry - now;
        if (remaining <= TimeSpan.Zero) return Strings.Get("SubCard.Expired");
        if (info.ExpiryIsApproximate)
            return remaining.TotalDays <= 1 ? Strings.Get("SubCard.LessThanDay")
                : Strings.Format("SubCard.Days", (int)Math.Ceiling(remaining.TotalDays));
        // Round once in minutes so an exact hour never appears as 1 h 60 min.
        long minutes = (long)Math.Ceiling(remaining.TotalMinutes);
        long days = minutes / 1440, hours = minutes % 1440 / 60, rest = minutes % 60;
        if (days > 0) return Strings.Format("SubCard.DaysHoursMinutes", days, hours, rest);
        if (hours > 0) return rest > 0 ? Strings.Format("SubCard.HoursMinutes", hours, rest) : Strings.Format("SubCard.Hours", hours);
        return Strings.Format("SubCard.Minutes", minutes);
    }
    private static string Size(long bytes) => ByteSize.Number(bytes)+" "+ByteSize.Unit(bytes);
}
