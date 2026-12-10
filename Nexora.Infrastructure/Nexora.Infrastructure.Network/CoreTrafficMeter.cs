using System;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Vpn;

namespace Nexora.Infrastructure.Network;

public sealed class CoreTrafficMeter(IAppLogger logger) : ITrafficMeter, IAsyncDisposable
{
	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private readonly HttpClient _client = new HttpClient(new HttpClientHandler { UseProxy = false })
	{
		Timeout = TimeSpan.FromSeconds(3L)
	};

	private CancellationTokenSource? _cts;

	private Task? _loop;

	private bool _disposed;

	private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1L);

	public event EventHandler<TrafficTotals>? Updated;

	public async Task StartAsync(VpnCoreKind core, int statsPort, CancellationToken cancellationToken)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		await StopAsync().ConfigureAwait(continueOnCapturedContext: false);
		_cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		CancellationToken token = _cts.Token;
		_loop = Task.Run(() => PollAsync(core, statsPort, token), CancellationToken.None);
	}

	public async Task StopAsync()
	{
		CancellationTokenSource cts = _cts;
		Task loop = _loop;
		_cts = null;
		_loop = null;
		if (cts == null)
		{
			return;
		}
		await cts.CancelAsync().ConfigureAwait(continueOnCapturedContext: false);
		if (loop != null)
		{
			try
			{
				await loop.ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException)
			{
			}
		}
		cts.Dispose();
		Updated?.Invoke(this, TrafficTotals.Zero);
	}

	private async Task PollAsync(VpnCoreKind core, int statsPort, CancellationToken token)
	{
		string address = ((core == VpnCoreKind.Xray) ? $"http://127.0.0.1:{statsPort}/debug/vars" : $"http://127.0.0.1:{statsPort}/connections");
		bool reported = false;
		using PeriodicTimer timer = new PeriodicTimer(Interval);
		while (await timer.WaitForNextTickAsync(token).ConfigureAwait(continueOnCapturedContext: false))
		{
			try
			{
				string body = await _client.GetStringAsync(address, token).ConfigureAwait(continueOnCapturedContext: false);
				TrafficTotals? trafficTotals = ((core == VpnCoreKind.Xray) ? ReadXray(body) : ReadClash(body));
				if (trafficTotals.HasValue)
				{
					TrafficTotals valueOrDefault = trafficTotals.GetValueOrDefault();
					if (!reported)
					{
						_logger.Log(LogLevel.Information, $"Traffic counters are being read from the {core} core.");
						reported = true;
					}
					Updated?.Invoke(this, valueOrDefault);
				}
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
				throw;
			}
			catch (OperationCanceledException)
			{
				// HttpClient timeouts cancel a request, not the polling session.
				// Keep the last totals and retry on the next tick.
			}
			catch (Exception)
			{
			}
		}
	}

	internal static TrafficTotals? ReadClash(string body)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(body);
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.ValueKind != JsonValueKind.Object)
			{
				return null;
			}
			long downloaded = (rootElement.TryGetProperty("downloadTotal", out var value) ? ReadLong(value) : 0);
			long uploaded = (rootElement.TryGetProperty("uploadTotal", out var value2) ? ReadLong(value2) : 0);
			return new TrafficTotals(downloaded, uploaded);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	internal static TrafficTotals? ReadXray(string body)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(body);
			if (!jsonDocument.RootElement.TryGetProperty("stats", out var value) || !value.TryGetProperty("outbound", out var value2) || !value2.TryGetProperty("proxy", out var value3))
			{
				return null;
			}
			long uploaded = (value3.TryGetProperty("uplink", out var value4) ? ReadLong(value4) : 0);
			JsonElement value5;
			return new TrafficTotals(value3.TryGetProperty("downlink", out value5) ? ReadLong(value5) : 0, uploaded);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static long ReadLong(JsonElement element)
	{
		switch (element.ValueKind)
		{
		case JsonValueKind.Number:
		{
			if (element.TryGetInt64(out var value))
			{
				return value;
			}
			break;
		}
		case JsonValueKind.String:
		{
			if (long.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
			{
				return result;
			}
			break;
		}
		}
		return 0L;
	}

	public async ValueTask DisposeAsync()
	{
		if (!_disposed)
		{
			_disposed = true;
			await StopAsync().ConfigureAwait(continueOnCapturedContext: false);
			_client.Dispose();
		}
	}
}
