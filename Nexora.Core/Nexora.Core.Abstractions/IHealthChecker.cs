using System.Collections.Generic;
using System;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Models;

namespace Nexora.Core.Abstractions;

public interface IHealthChecker
{
	Task<ServerHealth> CheckAsync(VpnServer server, CancellationToken cancellationToken);

	Task<IReadOnlyList<ServerHealth>> CheckManyAsync(IEnumerable<VpnServer> servers, int maxConcurrency, CancellationToken cancellationToken);

    async Task<IReadOnlyList<ServerHealth>> CheckManyAsync(IEnumerable<VpnServer> servers, int maxConcurrency,
        CancellationToken cancellationToken, IProgress<ServerHealth>? progress)
    {
        var results = await CheckManyAsync(servers, maxConcurrency, cancellationToken).ConfigureAwait(false);
        foreach (var result in results) progress?.Report(result);
        return results;
    }
}
