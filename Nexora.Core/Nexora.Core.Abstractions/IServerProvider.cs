using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Models;

namespace Nexora.Core.Abstractions;

public interface IServerProvider
{
	string SourceName { get; }

	Task<IReadOnlyList<VpnServer>> GetServersAsync(CancellationToken cancellationToken);
}
