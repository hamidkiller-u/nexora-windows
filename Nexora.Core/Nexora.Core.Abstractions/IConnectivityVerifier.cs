using System;
using System.Threading;
using System.Threading.Tasks;

namespace Nexora.Core.Abstractions;

public interface IConnectivityVerifier
{
	Task<TimeSpan?> VerifyAsync(int httpPort, CancellationToken cancellationToken);
}
