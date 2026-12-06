using System;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Vpn;

namespace Nexora.Core.Abstractions;

public interface ITrafficMeter : IAsyncDisposable
{
	event EventHandler<TrafficTotals>? Updated;

	Task StartAsync(VpnCoreKind core, int statsPort, CancellationToken cancellationToken);

	Task StopAsync();
}
