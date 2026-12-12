using System;

namespace Nexora.Core.Models;

public sealed record ServerHealth
{
	public required string ServerId { get; init; }

    public string? ConfigurationHash { get; init; }
    public string? ProbeKind { get; init; }

	public ServerHealthStatus Status { get; init; }

	public TimeSpan? Latency { get; init; }
    public bool TrafficVerified { get; init; }
    public double? DownloadBytesPerSecond { get; init; }
    public double JitterMilliseconds { get; init; }
    public double QualityScore => !TrafficVerified || Latency is null || Status == ServerHealthStatus.Offline ? 0 :
        Math.Clamp(45 * (1 - PacketLoss) + 35 * Math.Clamp(Math.Log2(1 + (DownloadBytesPerSecond ?? 0) / 65536d) / 5, 0, 1)
            + 15 / (1 + Latency.Value.TotalMilliseconds / 300) + 5 / (1 + JitterMilliseconds / 100), 0, 100);

	public double PacketLoss { get; init; }

	public DateTimeOffset? LastCheckedUtc { get; init; }

	public DateTimeOffset? LastSuccessUtc { get; init; }

	public string? FailureReason { get; init; }

	public static ServerHealth Unknown(string serverId)
	{
		return new ServerHealth
		{
			ServerId = serverId,
			Status = ServerHealthStatus.Unknown
		};
	}

	public bool IsStale(DateTimeOffset nowUtc, TimeSpan maxAge)
	{
		if (LastCheckedUtc.HasValue)
		{
			return nowUtc - LastCheckedUtc.Value > maxAge;
		}
		return true;
	}
}
