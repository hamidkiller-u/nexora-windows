using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Nexora.Core.Abstractions;

public interface ISystemProxyManager
{
	bool HasOrphanedBackup { get; }

	Task ApplyAsync(int httpPort, IReadOnlyList<string> bypass, CancellationToken cancellationToken);

	Task RestoreAsync(CancellationToken cancellationToken);
}
