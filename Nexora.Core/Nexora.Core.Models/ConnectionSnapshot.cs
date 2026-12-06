using System;
using Nexora.Core.Errors;

namespace Nexora.Core.Models;

public sealed record ConnectionSnapshot
{
	public ConnectionState State { get; init; }

	public TunnelMode Mode { get; init; }

	public VpnServer? Server { get; init; }

	public DateTimeOffset? ConnectedAtUtc { get; init; }

	public TimeSpan? Latency { get; init; }
    public bool TrafficVerified { get; init; }
    public bool IsCheckingTraffic { get; init; }
    public DateTimeOffset? TrafficCheckedAtUtc { get; init; }

	public long BytesDownloaded { get; init; }

	public long BytesUploaded { get; init; }

	public double DownloadBytesPerSecond { get; init; }

	public double UploadBytesPerSecond { get; init; }

	public VpnError? Error { get; init; }

	public static readonly ConnectionSnapshot Disconnected = new ConnectionSnapshot();

	public TimeSpan? SessionDuration(DateTimeOffset nowUtc)
	{
		if (ConnectedAtUtc.HasValue)
		{
			return nowUtc - ConnectedAtUtc.Value;
		}
		return null;
	}
}
