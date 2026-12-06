using System;

namespace Nexora.Core.Configuration;

public sealed record ServerOverride
{
	public required string ServerId { get; init; }

	public required string Link { get; init; }

	public DateTimeOffset SavedUtc { get; init; } = DateTimeOffset.UtcNow;
}
