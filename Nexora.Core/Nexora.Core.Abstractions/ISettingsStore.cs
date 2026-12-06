using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Configuration;

namespace Nexora.Core.Abstractions;

public interface ISettingsStore
{
	Task<AppSettings> LoadAsync(CancellationToken cancellationToken);

	Task SaveAsync(AppSettings settings, CancellationToken cancellationToken);
}
