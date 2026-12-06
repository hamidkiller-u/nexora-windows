using System;

namespace Nexora.Core.Selection;

public sealed record ServerScoringOptions
{
	public double LatencyWeight { get; init; } = 0.4;

	public double HealthWeight { get; init; } = 0.25;

	public double LoadWeight { get; init; } = 0.2;

	public double PreferenceWeight { get; init; } = 0.1;

	public double RegionWeight { get; init; } = 0.05;

	public TimeSpan LatencyCeiling { get; init; } = TimeSpan.FromMilliseconds(1000L);

	public TimeSpan HealthMaxAge { get; init; } = TimeSpan.FromMinutes(5L);

	public double UnknownHealthScore { get; init; } = 0.5;

	public static readonly ServerScoringOptions Default = new ServerScoringOptions();
}
