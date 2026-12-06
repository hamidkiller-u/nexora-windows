using System.Threading;
using System.Threading.Tasks;

namespace Nexora.Core.Abstractions;

public interface IDnsManager
{
	bool HasOrphanedBackup { get; }

	Task ApplyAsync(string tunnelDns, CancellationToken cancellationToken);

	Task RestoreAsync(CancellationToken cancellationToken);
}
