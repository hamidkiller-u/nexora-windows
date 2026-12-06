using Nexora.Core.Models;

namespace Nexora.Core.Selection;

public sealed record ServerScore
{
	public required VpnServer Server { get; init; }

	public required double Total { get; init; }

	public double LatencyScore { get; init; }

	public double HealthScore { get; init; }

	public double LoadScore { get; init; }

	public double PreferenceScore { get; init; }

	public double RegionScore { get; init; }

	public required bool IsEligible { get; init; }
}
