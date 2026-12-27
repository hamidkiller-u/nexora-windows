using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Models;

namespace Nexora.Core.Abstractions;

public interface IKillSwitch
{
	bool HasOrphanedBackup { get; }

	Task EngageAsync(IReadOnlyList<string> allowedPrograms, TunnelMode mode, CancellationToken cancellationToken);

	Task ReleaseAsync(CancellationToken cancellationToken);
}
