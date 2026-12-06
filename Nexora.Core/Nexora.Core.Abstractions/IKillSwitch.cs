using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Nexora.Core.Abstractions;

public interface IKillSwitch
{
	bool HasOrphanedBackup { get; }

	Task EngageAsync(IReadOnlyList<string> allowedPrograms, CancellationToken cancellationToken);

	Task ReleaseAsync(CancellationToken cancellationToken);
}
