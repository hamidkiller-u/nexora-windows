using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Models;

namespace Nexora.Infrastructure.Network;

public sealed class TcpHealthChecker(IAppLogger logger) : IHealthChecker
{
	private static readonly TimeSpan WarningThreshold = TimeSpan.FromMilliseconds(300L);

	private static readonly TimeSpan DegradedThreshold = TimeSpan.FromMilliseconds(800L);

	private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(5L);

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	public async Task<ServerHealth> CheckAsync(VpnServer server, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		DateTimeOffset now = DateTimeOffset.UtcNow;
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeoutCts.CancelAfter(ProbeTimeout);
			using TcpClient client = new TcpClient();
			await client.ConnectAsync(server.Host, server.Port, timeoutCts.Token).ConfigureAwait(continueOnCapturedContext: false);
			stopwatch.Stop();
			return new ServerHealth
			{
				ServerId = server.Id,
				Status = Classify(stopwatch.Elapsed),
				Latency = stopwatch.Elapsed,
				PacketLoss = 0.0,
				LastCheckedUtc = now,
				LastSuccessUtc = now
			};
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex2)
		{
			stopwatch.Stop();
			return new ServerHealth
			{
				ServerId = server.Id,
				Status = ServerHealthStatus.Offline,
				Latency = null,
				PacketLoss = 1.0,
				LastCheckedUtc = now,
				LastSuccessUtc = null,
				FailureReason = ((ex2 is SocketException { SocketErrorCode: var socketErrorCode }) ? socketErrorCode.ToString() : ex2.GetType().Name)
			};
		}
	}

	public async Task<IReadOnlyList<ServerHealth>> CheckManyAsync(IEnumerable<VpnServer> servers, int maxConcurrency, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(servers, "servers");
		ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrency, 1, "maxConcurrency");
		object obj = servers as IReadOnlyList<VpnServer>;
		if (obj == null)
		{
			List<VpnServer> list = new List<VpnServer>();
			list.AddRange(servers);
			obj = new _003C_003Ez__ReadOnlyList<VpnServer>(list);
		}
		IReadOnlyList<VpnServer> list2 = (IReadOnlyList<VpnServer>)obj;
		if (list2.Count == 0)
		{
			return Array.Empty<ServerHealth>();
		}
		ServerHealth[] results = new ServerHealth[list2.Count];
		SemaphoreSlim limiter = new SemaphoreSlim(maxConcurrency, maxConcurrency);
		try
		{
			Task[] array = new Task[list2.Count];
			for (int i = 0; i < list2.Count; i++)
			{
				int index = i;
				array[i] = Task.Run(async () =>
				{
					await limiter.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
					try
					{
						ServerHealth[] array2 = results;
						int num2 = index;
						array2[num2] = await CheckAsync(list2[index], cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
					}
					catch (OperationCanceledException)
					{
						results[index] = ServerHealth.Unknown(list2[index].Id);
					}
					finally
					{
						limiter.Release();
					}
				}, cancellationToken);
			}
			try
			{
				await Task.WhenAll(array).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException)
			{
				_logger.Log(LogLevel.Debug, "Health sweep cancelled.");
			}
			for (int num = 0; num < results.Length; num++)
			{
				ref ServerHealth reference = ref results[num];
				if ((object)reference == null)
				{
					reference = ServerHealth.Unknown(list2[num].Id);
				}
			}
			return results;
		}
		finally
		{
			if (limiter != null)
			{
				((IDisposable)limiter).Dispose();
			}
		}
	}

	private static ServerHealthStatus Classify(TimeSpan latency)
	{
		if (latency <= WarningThreshold)
		{
			return ServerHealthStatus.Healthy;
		}
		if (latency <= DegradedThreshold)
		{
			return ServerHealthStatus.Warning;
		}
		return ServerHealthStatus.Degraded;
	}
}
