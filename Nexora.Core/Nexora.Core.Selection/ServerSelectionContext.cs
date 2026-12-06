using System;
using System.Collections.Generic;

namespace Nexora.Core.Selection;

public sealed record ServerSelectionContext
{
	public IReadOnlySet<string> FavouriteServerIds { get; init; } = new HashSet<string>(StringComparer.Ordinal);

	public IReadOnlyList<string> RecentServerIds { get; init; } = Array.Empty<string>();

	public string? PreferredCountryCode { get; init; }

	public DateTimeOffset NowUtc { get; init; } = DateTimeOffset.UtcNow;

	public static ServerSelectionContext Empty => new ServerSelectionContext();
}
