using System;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Configuration;
using Nexora.Core.Models;

namespace Nexora.Core.Abstractions;

public interface IVpnEngine : IAsyncDisposable
{
	bool IsRunning { get; }

	event EventHandler<string>? Crashed;

	Task StartAsync(VpnServer server, VpnOptions options, CancellationToken cancellationToken);

	Task StopAsync(CancellationToken cancellationToken);
}
