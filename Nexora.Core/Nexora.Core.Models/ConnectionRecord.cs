using System;

namespace Nexora.Core.Models;

public readonly record struct ConnectionRecord(DateTimeOffset StartedUtc, DateTimeOffset? EndedUtc, string ServerName, ConnectionEnding Ending, string Reason, long Downloaded, long Uploaded, bool FromSubscription = false)
{
	public long Total => Downloaded + Uploaded;

	public TimeSpan? Duration
	{
		get
		{
			DateTimeOffset? endedUtc = EndedUtc;
			if (endedUtc.HasValue)
			{
				DateTimeOffset valueOrDefault = endedUtc.GetValueOrDefault();
				if (valueOrDefault > StartedUtc)
				{
					return valueOrDefault - StartedUtc;
				}
			}
			return null;
		}
	}

	public bool Failed => Ending == ConnectionEnding.Failure;
}
