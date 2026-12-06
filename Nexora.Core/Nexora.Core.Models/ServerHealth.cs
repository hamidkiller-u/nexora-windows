using System;

namespace Nexora.Core.Models;

public sealed record ServerHealth
{
	public required string ServerId { get; init; }

	public ServerHealthStatus Status { get; init; }

	public TimeSpan? Latency { get; init; }
    public bool TrafficVerified { get; init; }
    public double? DownloadBytesPerSecond { get; init; }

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
