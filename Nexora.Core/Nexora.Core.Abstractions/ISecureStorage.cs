using System.Threading;
using System.Threading.Tasks;

namespace Nexora.Core.Abstractions;

public interface ISecureStorage
{
	Task SaveAsync(string key, string value, CancellationToken cancellationToken);

	Task<string?> LoadAsync(string key, CancellationToken cancellationToken);

	Task DeleteAsync(string key, CancellationToken cancellationToken);
}
