using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Models;

namespace Nexora.Core.Abstractions;

public interface IAppTrafficMeter : IAsyncDisposable
{
	event EventHandler<IReadOnlyList<AppUsage>>? Increased;

	Task StartAsync(int controlPort, CancellationToken cancellationToken);

	Task StopAsync();
}
