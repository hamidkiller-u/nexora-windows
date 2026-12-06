using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Models;

namespace Nexora.Core.Abstractions;

public interface IHealthChecker
{
	Task<ServerHealth> CheckAsync(VpnServer server, CancellationToken cancellationToken);

	Task<IReadOnlyList<ServerHealth>> CheckManyAsync(IEnumerable<VpnServer> servers, int maxConcurrency, CancellationToken cancellationToken);
}
