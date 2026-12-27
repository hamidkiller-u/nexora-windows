using System;

namespace Nexora.Core.Models;

public sealed record SubscriptionInfo
{
    public string? AccountName { get; init; }
    public long? TotalBytes { get; init; }
    public long? UsedBytes { get; init; }
    public long? RemainingBytes { get; init; }
    public DateTimeOffset? ExpiresUtc { get; init; }
    public bool ExpiryIsApproximate { get; init; }
    public DateTimeOffset ObservedUtc { get; init; } = DateTimeOffset.UtcNow;
    public SubscriptionAccountStatus StatusAt(DateTimeOffset now)
    {
        if (!ExpiryIsApproximate && ExpiresUtc is { } expiry && expiry <= now) return SubscriptionAccountStatus.Expired;
        if (TotalBytes is > 0 && UsedBytes >= TotalBytes)
            return SubscriptionAccountStatus.QuotaExhausted;
        return SubscriptionAccountStatus.ActiveOrUnknown;
    }

    public bool HasDetails => AccountName != null || TotalBytes.HasValue || RemainingBytes.HasValue || ExpiresUtc.HasValue;
}
