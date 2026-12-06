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
    public bool HasDetails => AccountName != null || TotalBytes.HasValue || RemainingBytes.HasValue || ExpiresUtc.HasValue;
}
