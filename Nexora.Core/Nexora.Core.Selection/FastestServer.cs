using System;
using System.Collections.Generic;
using System.Linq;
using Nexora.Core.Models;

namespace Nexora.Core.Selection;

public static class FastestServer
{
    public static VpnServer? Select(IEnumerable<VpnServer> servers, Func<string, ServerHealth?> lookup, DateTimeOffset now)
    {
        return servers.Select(server => (Server: server, Health: lookup(server.Id)))
            .Where(x => x.Health is { Latency: not null, LastCheckedUtc: not null }
                && x.Health.Status is ServerHealthStatus.Healthy or ServerHealthStatus.Warning or ServerHealthStatus.Degraded
                && !x.Health.IsStale(now, TimeSpan.FromMinutes(15)))
            .OrderByDescending(x => x.Health!.TrafficVerified)
            .ThenByDescending(x => x.Health!.QualityScore)
            .ThenBy(x => x.Health!.Latency)
            .ThenBy(x => x.Server.Id, StringComparer.Ordinal)
            .Select(x => x.Server)
            .FirstOrDefault();
    }
}
