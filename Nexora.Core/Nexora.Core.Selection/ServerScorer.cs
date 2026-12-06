using System;
using System.Collections.Generic;
using System.Linq;
using Nexora.Core.Models;

namespace Nexora.Core.Selection;

public sealed class ServerScorer(ServerScoringOptions? options = null)
{
	private readonly ServerScoringOptions _options = options ?? ServerScoringOptions.Default;

	public ServerScoringOptions Options => _options;

	public ServerScore Score(VpnServer server, ServerHealth? health, ServerSelectionContext context)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		ArgumentNullException.ThrowIfNull(context, "context");
		ServerHealth serverHealth = (((object)health != null && !health.IsStale(context.NowUtc, _options.HealthMaxAge)) ? health : null);
		double num = ScoreLatency(serverHealth);
		double num2 = ScoreHealth(serverHealth);
		double num3 = ScoreLoad(server);
		double num4 = ScorePreference(server, context);
		double num5 = ScoreRegion(server, context);
		double num6 = _options.LatencyWeight + _options.HealthWeight + _options.LoadWeight + _options.PreferenceWeight + _options.RegionWeight;
		double value = ((num6 <= 0.0) ? 0.0 : ((num * _options.LatencyWeight + num2 * _options.HealthWeight + num3 * _options.LoadWeight + num4 * _options.PreferenceWeight + num5 * _options.RegionWeight) / num6 * 100.0));
		return new ServerScore
		{
			Server = server,
			Total = Math.Round(value, 2),
			LatencyScore = num,
			HealthScore = num2,
			LoadScore = num3,
			PreferenceScore = num4,
			RegionScore = num5,
			IsEligible = ((object)serverHealth == null || serverHealth.Status != ServerHealthStatus.Offline)
		};
	}

	public IReadOnlyList<ServerScore> Rank(IEnumerable<VpnServer> servers, Func<string, ServerHealth?> healthLookup, ServerSelectionContext context)
	{
		ArgumentNullException.ThrowIfNull(servers, "servers");
		ArgumentNullException.ThrowIfNull(healthLookup, "healthLookup");
		List<ServerScore> list = new List<ServerScore>();
		list.AddRange((from s in servers
			select Score(s, healthLookup(s.Id), context) into s
			orderby s.IsEligible descending, s.Total descending
			select s).ThenBy((ServerScore s) => s.Server.Id, StringComparer.Ordinal));
		return new _003C_003Ez__ReadOnlyList<ServerScore>(list);
	}

	public ServerScore? SelectBest(IEnumerable<VpnServer> servers, Func<string, ServerHealth?> healthLookup, ServerSelectionContext context)
	{
		return Rank(servers, healthLookup, context).FirstOrDefault((ServerScore s) => s.IsEligible);
	}

	private double ScoreLatency(ServerHealth? health)
	{
		TimeSpan? timeSpan = health?.Latency;
		if (timeSpan.HasValue)
		{
			TimeSpan valueOrDefault = timeSpan.GetValueOrDefault();
			double totalMilliseconds = _options.LatencyCeiling.TotalMilliseconds;
			if (totalMilliseconds <= 0.0)
			{
				return _options.UnknownHealthScore;
			}
			return Math.Clamp(1.0 - valueOrDefault.TotalMilliseconds / totalMilliseconds, 0.0, 1.0);
		}
		return _options.UnknownHealthScore;
	}

	private double ScoreHealth(ServerHealth? health)
	{
		return health?.Status switch
		{
			ServerHealthStatus.Healthy => 1.0, 
			ServerHealthStatus.Warning => 0.65, 
			ServerHealthStatus.Degraded => 0.3, 
			ServerHealthStatus.Offline => 0.0, 
			_ => _options.UnknownHealthScore, 
		};
	}

	private double ScoreLoad(VpnServer server)
	{
		int? loadPercent = server.LoadPercent;
		if (loadPercent.HasValue)
		{
			int valueOrDefault = loadPercent.GetValueOrDefault();
			return Math.Clamp(1.0 - (double)valueOrDefault / 100.0, 0.0, 1.0);
		}
		return _options.UnknownHealthScore;
	}

	private static double ScorePreference(VpnServer server, ServerSelectionContext context)
	{
		double num = 0.0;
		if (context.FavouriteServerIds.Contains(server.Id))
		{
			num += 0.6;
		}
		int num2 = -1;
		for (int i = 0; i < context.RecentServerIds.Count; i++)
		{
			if (string.Equals(context.RecentServerIds[i], server.Id, StringComparison.Ordinal))
			{
				num2 = i;
				break;
			}
		}
		if (num2 >= 0)
		{
			num += 0.4 / (double)(num2 + 1);
		}
		if (server.IsRecommended)
		{
			num += 0.2;
		}
		return Math.Clamp(num, 0.0, 1.0);
	}

	private static double ScoreRegion(VpnServer server, ServerSelectionContext context)
	{
		if (string.IsNullOrWhiteSpace(context.PreferredCountryCode))
		{
			return 0.5;
		}
		if (!string.Equals(server.CountryCode, context.PreferredCountryCode, StringComparison.OrdinalIgnoreCase))
		{
			return 0.0;
		}
		return 1.0;
	}
}
