using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Models;

namespace Nexora.Infrastructure.Network;

public sealed class ClashAppTrafficMeter(IAppLogger logger) : IAppTrafficMeter, IAsyncDisposable
{
	internal readonly record struct LiveConnection(string Id, string Process, long Down, long Up);

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	private readonly HttpClient _client = new HttpClient(new HttpClientHandler { UseProxy = false })
	{
		Timeout = TimeSpan.FromSeconds(3L)
	};

	private readonly Dictionary<string, (long Down, long Up)> _seen = new Dictionary<string, (long, long)>(StringComparer.Ordinal);

	private CancellationTokenSource? _cts;

	private Task? _loop;

	private bool _disposed;

	private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3L);

	public event EventHandler<IReadOnlyList<AppUsage>>? Increased;

	public async Task StartAsync(int controlPort, CancellationToken cancellationToken)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		await StopAsync().ConfigureAwait(continueOnCapturedContext: false);
		_cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		CancellationToken token = _cts.Token;
		_loop = Task.Run(() => PollAsync(controlPort, token), CancellationToken.None);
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
		lock (_seen)
		{
			_seen.Clear();
		}
	}

	private async Task PollAsync(int controlPort, CancellationToken token)
	{
		string address = $"http://127.0.0.1:{controlPort}/connections";
		bool reported = false;
		bool warnedAboutProcesses = false;
		using PeriodicTimer timer = new PeriodicTimer(Interval);
		while (await timer.WaitForNextTickAsync(token).ConfigureAwait(continueOnCapturedContext: false))
		{
			try
			{
				List<LiveConnection> list = Read(await _client.GetStringAsync(address, token).ConfigureAwait(continueOnCapturedContext: false));
				if (list != null)
				{
					List<LiveConnection> list2 = list;
					if (!reported)
					{
						_logger.Log(LogLevel.Information, "Per-program usage is being read from the whole-system core.");
						reported = true;
					}
					List<AppUsage> list3 = Fold(list2);
					if (!warnedAboutProcesses && list2.Count > 0 && list2.TrueForAll((LiveConnection c) => c.Process.Length == 0))
					{
						_logger.Log(LogLevel.Warning, "The core is not attaching process names to connections, so usage cannot be broken down by program.");
						warnedAboutProcesses = true;
					}
					if (list3.Count > 0)
					{
						Increased?.Invoke(this, list3);
					}
				}
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
				throw;
			}
			catch (OperationCanceledException)
			{
				// A timed-out request must not permanently stop per-app accounting.
			}
			catch (Exception)
			{
			}
		}
	}

	internal static List<LiveConnection>? Read(string body)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(body);
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.ValueKind != JsonValueKind.Object || !rootElement.TryGetProperty("connections", out var value) || value.ValueKind != JsonValueKind.Array)
			{
				return null;
			}
			List<LiveConnection> list = new List<LiveConnection>(value.GetArrayLength());
			foreach (JsonElement item in value.EnumerateArray())
			{
				if (item.ValueKind == JsonValueKind.Object)
				{
					string text = (item.TryGetProperty("id", out var value2) ? (value2.GetString() ?? string.Empty) : string.Empty);
					if (text.Length != 0)
					{
						long down = (item.TryGetProperty("download", out var value3) ? ReadLong(value3) : 0);
						long up = (item.TryGetProperty("upload", out var value4) ? ReadLong(value4) : 0);
						list.Add(new LiveConnection(text, ProcessOf(item), down, up));
					}
				}
			}
			return list;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static string ProcessOf(JsonElement entry)
	{
		if (!entry.TryGetProperty("metadata", out var value) || value.ValueKind != JsonValueKind.Object)
		{
			return string.Empty;
		}
		string text = (value.TryGetProperty("processPath", out var value2) ? value2.GetString() : null);
		if (string.IsNullOrWhiteSpace(text))
		{
			text = (value.TryGetProperty("process", out var value3) ? value3.GetString() : null);
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			return string.Empty;
		}
		ReadOnlySpan<char> span = MemoryExtensions.TrimEnd(text);
		int num = span.LastIndexOfAny('\\', '/');
		if (num >= 0)
		{
			span = span.Slice(num + 1);
		}
		return span.Trim().ToString().ToLowerInvariant();
	}

	private List<AppUsage> Fold(List<LiveConnection> connections)
	{
		Dictionary<string, AppUsage> dictionary = new Dictionary<string, AppUsage>(StringComparer.OrdinalIgnoreCase);
		lock (_seen)
		{
			HashSet<string> live = new HashSet<string>(StringComparer.Ordinal);
			foreach (LiveConnection connection in connections)
			{
				live.Add(connection.Id);
				long num;
				long num2;
				if (_seen.TryGetValue(connection.Id, out (long, long) value))
				{
					num = ((connection.Down >= value.Item1) ? (connection.Down - value.Item1) : connection.Down);
					num2 = ((connection.Up >= value.Item2) ? (connection.Up - value.Item2) : connection.Up);
				}
				else
				{
					num = connection.Down;
					num2 = connection.Up;
				}
				_seen[connection.Id] = (connection.Down, connection.Up);
				if (connection.Process.Length != 0 && (num != 0L || num2 != 0L))
				{
					dictionary[connection.Process] = (dictionary.TryGetValue(connection.Process, out var value2) ? value2 with
					{
						Downloaded = value2.Downloaded + num,
						Uploaded = value2.Uploaded + num2
					} : new AppUsage(connection.Process, num, num2, (int)Interval.TotalSeconds));
				}
			}
			if (_seen.Count > live.Count)
			{
				foreach (string item in _seen.Keys.Where((string id) => !live.Contains(id)).ToList())
				{
					_seen.Remove(item);
				}
			}
		}
		return dictionary.Values.ToList();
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
