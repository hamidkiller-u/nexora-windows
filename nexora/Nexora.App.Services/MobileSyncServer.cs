using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Parsing;

namespace Nexora.App.Services;

/// <summary>One configuration or subscription link that arrived from the phone.</summary>
public sealed record MobileSyncEntry(string Value, string? Name, bool IsSubscription);

/// <summary>Only portable, optional preferences. Never network ports, kill switch or process controls.</summary>
public sealed record MobileSyncFeatures(bool? BlockAds, bool? BlockMalware, bool? BlockAdultContent, bool? FragmentTls, bool? RouteIranDirect);

/// <summary>Everything a single phone hand-off delivered, already normalised into entries.</summary>
public sealed class MobileSyncImport
{
	private readonly IReadOnlyList<MobileSyncEntry> _entries;

	public MobileSyncImport(IReadOnlyList<MobileSyncEntry> entries, MobileSyncFeatures? features = null)
	{
		_entries = entries ?? Array.Empty<MobileSyncEntry>();
        Features = features;
	}

	public static MobileSyncImport Empty { get; } = new MobileSyncImport(Array.Empty<MobileSyncEntry>());

	public IReadOnlyList<MobileSyncEntry> Entries => _entries;

	public int EntryCount => _entries.Count;
    public MobileSyncFeatures? Features { get; }
}

public sealed class MobileSyncReceivedEventArgs : EventArgs
{
	public MobileSyncReceivedEventArgs(MobileSyncImport import)
	{
		Import = import ?? MobileSyncImport.Empty;
	}

	public MobileSyncImport Import { get; }
}

/// <summary>
/// Listens on the local network for a single authenticated POST from the phone, turns the body
/// into <see cref="MobileSyncEntry" /> values and stops by itself once the hand-off is done.
/// The token is random and dies with the server, so an address that leaks is useless later.
/// </summary>
public sealed class MobileSyncServer : IAsyncDisposable
{
    private const string TransferPage = """
<!doctype html><html lang="fa" dir="rtl"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="referrer" content="no-referrer">
<title>Nexora — انتقال کانفیگ</title><style>body{background:#0c1220;color:#eef4ff;font:16px system-ui;margin:0;padding:24px}main{max-width:540px;margin:30px auto}h1{color:#88e5be}textarea,button,input{box-sizing:border-box;width:100%;margin:10px 0;padding:14px;border-radius:12px}textarea{height:220px;background:#172237;color:white;border:1px solid #576b89;direction:ltr}button{background:#88e5be;color:#10251e;border:0;font-weight:bold;font-size:17px}p{line-height:1.8}#status{white-space:pre-wrap}</style>
<main><h1>Nexora</h1><p>کانفیگ‌ها یا لینک اشتراک را اینجا بچسبانید یا فایل متنی انتخاب کنید، سپس ارسال را بزنید.<br>Paste configurations or a subscription link, or choose a text file.</p>
<textarea id="configs" aria-label="Configurations" placeholder="vless://…
https://…"></textarea><input id="file" type="file" accept=".txt,.conf,.json,.yaml,.yml"><button id="send">ارسال به رایانه · Send to PC</button><button id="download">دریافت کانفیگ‌های رایانه · Download from PC</button><p id="status" role="status"></p></main>
<script>const box=document.getElementById('configs'),status=document.getElementById('status'),send=document.getElementById('send');document.getElementById('file').onchange=async e=>{let f=e.target.files[0];if(f){if(f.size>16777216){status.textContent='فایل بیش از حد بزرگ است · File too large';return}box.value=await f.text()}};send.onclick=async()=>{if(!box.value.trim())return;send.disabled=true;status.textContent='در حال ارسال… · Sending…';try{let r=await fetch(location.pathname+location.search,{method:'POST',headers:{'Content-Type':'text/plain;charset=utf-8'},body:box.value});if(!r.ok)throw Error(r.status===422?'کانفیگ معتبری پیدا نشد · No configurations found':'انتقال انجام نشد · Transfer failed');status.textContent='انتقال انجام شد · Transfer complete';box.value=''}catch(e){status.textContent=e.message;send.disabled=false}};document.getElementById('download').onclick=async()=>{try{let r=await fetch('/api/v1/export'+location.search);if(!r.ok)throw Error('دریافت انجام نشد · Download failed');let blob=await r.blob(),a=document.createElement('a');a.href=URL.createObjectURL(blob);a.download='nexora-sync.json';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),1000);status.textContent='فایل انتقال دریافت شد · Export downloaded'}catch(e){status.textContent=e.message}};</script></html>
""";

    private const int MaxBodyBytes = 16 * 1024 * 1024;

	private const int MaxHeaderBytes = 32 * 1024;

	private const int MaxBadTokens = 8;

	private readonly TcpListener _listener;

	private readonly CancellationTokenSource _stop = new CancellationTokenSource();

	private readonly string _token;

	private int _badTokens;

	private Task? _loop;

	private int _finished;
    private int _importClaimed;
    private MobileSyncImport _outgoing = MobileSyncImport.Empty;

	private MobileSyncServer(TcpListener listener, int port, string token, string host, bool loopbackOnly)
	{
		_listener = listener;
		_token = token;
		Port = port;
		Host = host;
		LoopbackOnly = loopbackOnly;
		SyncUrl = "http://" + host + ":" + port.ToString() + "?token=" + token;
	}

	public int Port { get; }

	public string Host { get; }

	/// <summary>A phone browser can open the one-time local transfer page.</summary>
	public string SyncUrl { get; }
    public string NativeSyncUrl => SyncUrl.Replace("http://", "nexora-sync://", StringComparison.Ordinal);

	/// <summary>True when only this computer can reach the endpoint (no LAN prefix could be opened).</summary>
	public bool LoopbackOnly { get; }

	public event EventHandler<MobileSyncReceivedEventArgs>? PayloadReceived;

	public static MobileSyncServer Start(int port = 0, MobileSyncImport? export = null, bool localOnly = false)
	{
		string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
		string address = localOnly ? string.Empty : FindLanAddress();
		Exception? lastError = null;
		foreach (int candidate in CandidatePorts(port))
		{
			foreach ((IPAddress bind, string host, bool loopbackOnly) in CandidateEndpoints(candidate, address))
			{
				// A plain TCP socket binds the LAN address without the URL ACL (admin rights)
				// that HttpListener needs, so the phone can always reach the QR address.
				TcpListener listener = new TcpListener(bind, candidate);
				try
				{
					listener.Start();
				}
				catch (SocketException exception)
				{
					lastError = exception;
					try
					{
						listener.Stop();
					}
					catch (Exception)
					{
					}
					continue;
				}
				MobileSyncServer server = new MobileSyncServer(listener, candidate, token, host, loopbackOnly);
				server._outgoing = export ?? MobileSyncImport.Empty;
                server._stop.CancelAfter(TimeSpan.FromMinutes(15));
                server._stop.Token.Register(() => listener.Stop());
				server.Begin();
				return server;
			}
		}
		throw new InvalidOperationException(lastError?.Message ?? "The local listener could not be started.", lastError);
	}

	private static IEnumerable<int> CandidatePorts(int requested)
	{
		if (requested > 0)
		{
			yield return requested;
			yield break;
		}
		Random random = new Random();
		for (int attempt = 0; attempt < 12; attempt++)
		{
			yield return random.Next(20000, 60000);
		}
	}

	private static IEnumerable<(IPAddress Bind, string Host, bool LoopbackOnly)> CandidateEndpoints(int port, string lanAddress)
	{
		yield return (lanAddress.Length == 0 ? IPAddress.Loopback : IPAddress.Any, lanAddress.Length != 0 ? lanAddress : "127.0.0.1", lanAddress.Length == 0);
	}

	private static string FindLanAddress()
	{
		try
		{
			foreach (NetworkInterface network in NetworkInterface.GetAllNetworkInterfaces().OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork)))
			{
				if (network.OperationalStatus != OperationalStatus.Up || network.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel ||
                    new[] { "wintun", "wireguard", "nexora", "vethernet", "virtualbox", "tap-" }.Any(n => (network.Name + " " + network.Description).Contains(n, StringComparison.OrdinalIgnoreCase)))
				{
					continue;
				}
				foreach (UnicastIPAddressInformation info in network.GetIPProperties().UnicastAddresses)
				{
					if (info.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(info.Address) && !info.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
					{
						return info.Address.ToString();
					}
				}
			}
		}
		catch (NetworkInformationException)
		{
		}
		return string.Empty;
	}

	private void Begin()
	{
		_loop = Task.Run(ListenAsync);
	}

	private async Task ListenAsync()
	{
		while (!_stop.IsCancellationRequested)
		{
			TcpClient client;
			try
			{
				client = await _listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
			}
			catch (Exception) when (_stop.IsCancellationRequested)
			{
				return;
			}
			catch (ObjectDisposedException)
			{
				return;
			}
			catch (InvalidOperationException)
			{
				return;
			}
			catch (SocketException)
			{
				if (_stop.IsCancellationRequested)
				{
					return;
				}
				continue;
			}
			_ = Task.Run(() => HandleClientAsync(client));
		}
	}

	private async Task HandleClientAsync(TcpClient client)
	{
		using (client)
		{
			try
			{
				client.NoDelay = true;
				using NetworkStream stream = client.GetStream();
				using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
				timeout.CancelAfter(TimeSpan.FromSeconds(20L));
				await HandleAsync(stream, timeout.Token).ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
			}
			catch (IOException)
			{
			}
			catch (SocketException)
			{
			}
		}
	}

	private async Task HandleAsync(NetworkStream stream, CancellationToken cancellationToken)
	{
		(byte[] Head, byte[] Body)? request = await ReadHeadAsync(stream, cancellationToken).ConfigureAwait(false);
		if (!request.HasValue)
		{
			return;
		}
		string[] lines = Encoding.Latin1.GetString(request.Value.Head).Split("\r\n", StringSplitOptions.None);
		string[] requestLine = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (requestLine.Length < 2)
		{
			await WriteTextAsync(stream, 400, "Bad request.", cancellationToken).ConfigureAwait(false);
			return;
		}
		string method = requestLine[0].ToUpperInvariant();
		string target = requestLine[1];
		if (string.Equals(method, "OPTIONS", StringComparison.OrdinalIgnoreCase))
		{
			await WriteTextAsync(stream, 204, string.Empty, cancellationToken).ConfigureAwait(false);
			return;
		}
		int separator = target.IndexOf('?');
		string? query = ((separator >= 0) ? target.Substring(separator + 1) : null);
		if (!TokenMatches(QueryValue(query, "token")))
		{
			Interlocked.Increment(ref _badTokens);
			await WriteTextAsync(stream, 401, "Invalid or expired token.", cancellationToken).ConfigureAwait(false);
			if (Interlocked.CompareExchange(ref _badTokens, 0, 0) >= MaxBadTokens)
			{
				StopListener();
			}
			return;
		}
        string path = separator >= 0 ? target.Substring(0, separator) : target;
        if (method == "GET" && path == "/api/v1/status")
        {
            await WriteRawAsync(stream, 200, Encoding.UTF8.GetBytes("{\"kind\":\"nexora-sync\",\"version\":1,\"maxBodyBytes\":16777216,\"directions\":[\"import\",\"export\"]}"), "application/json; charset=utf-8", cancellationToken).ConfigureAwait(false);
            return;
        }
        if (method == "GET" && path == "/api/v1/export")
        {
            var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            byte[] export = JsonSerializer.SerializeToUtf8Bytes(new { kind = "nexora-sync", version = 1,
                sources = _outgoing.Entries.Select(e => new { kind = e.IsSubscription ? "subscription" : "configs", name = e.Name, value = e.Value }),
                features = _outgoing.Features }, options);
            await WriteRawAsync(stream, 200, export, "application/json; charset=utf-8", cancellationToken).ConfigureAwait(false);
            return;
        }
        if (method == "GET" && path == "/")
        {
            await WriteRawAsync(stream, 200, Encoding.UTF8.GetBytes(TransferPage), "text/html; charset=utf-8", cancellationToken).ConfigureAwait(false);
            return;
        }
        if (method != "POST" || (path != "/" && path != "/api/v1/import"))
        {
            await WriteTextAsync(stream, 404, "Unknown sync endpoint.", cancellationToken).ConfigureAwait(false);
            return;
        }

		long declared = 0L;
		foreach (string header in lines)
		{
			int colon = header.IndexOf(':');
			if (colon > 0 && string.Equals(header.Substring(0, colon).Trim(), "Content-Length", StringComparison.OrdinalIgnoreCase))
			{
				long.TryParse(header.Substring(colon + 1).Trim(), out declared);
			}
		}
		if (declared < 0 || declared > MaxBodyBytes || request.Value.Body.Length > MaxBodyBytes)
		{
			await WriteTextAsync(stream, 413, "The request body is too large.", cancellationToken).ConfigureAwait(false);
			return;
		}
		byte[] body = await ReadBodyAsync(stream, request.Value.Body, declared, cancellationToken).ConfigureAwait(false);
        if (declared <= 0 || body.Length != declared)
        {
            await WriteTextAsync(stream, 400, "A complete Content-Length body is required.", cancellationToken).ConfigureAwait(false);
            return;
        }
        MobileSyncImport import;
        try { import = MobileSyncPayload.Parse(Encoding.UTF8.GetString(body)); }
        catch (NotSupportedException)
        {
            await WriteTextAsync(stream, 400, "Unsupported sync schema version.", cancellationToken).ConfigureAwait(false);
            return;
        }
		if (import.EntryCount == 0)
		{
			await WriteTextAsync(stream, 422, "No configurations were found in the request body.", cancellationToken).ConfigureAwait(false);
			return;
		}
        if (Interlocked.CompareExchange(ref _importClaimed, 1, 0) != 0)
        {
            await WriteTextAsync(stream, 409, "The transfer has already been accepted.", cancellationToken).ConfigureAwait(false);
            return;
        }
		byte[] answer = Encoding.UTF8.GetBytes("{\"ok\":true,\"received\":" + import.EntryCount.ToString() + "}");
		await WriteRawAsync(stream, 200, answer, "application/json; charset=utf-8", cancellationToken).ConfigureAwait(false);
		StopListener();
		PayloadReceived?.Invoke(this, new MobileSyncReceivedEventArgs(import));
	}

	private static string? QueryValue(string? query, string key)
	{
		if (string.IsNullOrEmpty(query))
		{
			return null;
		}
		foreach (string pair in query.Split('&'))
		{
			int equals = pair.IndexOf('=');
			string name = ((equals >= 0) ? pair.Substring(0, equals) : pair);
			if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
			{
				string value = ((equals >= 0) ? pair.Substring(equals + 1) : string.Empty);
				return Uri.UnescapeDataString(value.Replace("+", " "));
			}
		}
		return null;
	}

	private bool TokenMatches(string? supplied)
	{
		if (string.IsNullOrEmpty(supplied))
		{
			return false;
		}
		byte[] left = Encoding.UTF8.GetBytes(supplied);
		byte[] right = Encoding.UTF8.GetBytes(_token);
		return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
	}

	private static async Task<(byte[] Head, byte[] Body)?> ReadHeadAsync(NetworkStream stream, CancellationToken cancellationToken)
	{
		using MemoryStream buffer = new MemoryStream();
		byte[] chunk = new byte[4096];
		while (buffer.Length <= MaxHeaderBytes)
		{
			int read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
			if (read <= 0)
			{
				return null;
			}
			buffer.Write(chunk, 0, read);
			byte[] data = buffer.GetBuffer();
			int length = (int)buffer.Length;
			for (int i = 3; i < length; i++)
			{
				if (data[i - 3] == 13 && data[i - 2] == 10 && data[i - 1] == 13 && data[i] == 10)
				{
					byte[] head = new byte[i - 3];
					Array.Copy(data, 0, head, 0, head.Length);
					byte[] rest = new byte[length - (i + 1)];
					Array.Copy(data, i + 1, rest, 0, rest.Length);
					return (head, rest);
				}
			}
		}
		return null;
	}

	private static async Task<byte[]> ReadBodyAsync(NetworkStream stream, byte[] alreadyRead, long declared, CancellationToken cancellationToken)
	{
		long expected = ((declared > 0) ? declared : alreadyRead.Length);
		if (alreadyRead.Length >= expected)
		{
			byte[] slice = new byte[expected];
			Array.Copy(alreadyRead, slice, (int)expected);
			return slice;
		}
		using MemoryStream body = new MemoryStream();
		body.Write(alreadyRead, 0, alreadyRead.Length);
		byte[] chunk = new byte[8192];
		while (body.Length < expected)
		{
			int read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
			if (read <= 0)
			{
				break;
			}
			if (body.Length + read > MaxBodyBytes)
			{
				throw new InvalidOperationException("The request body is too large.");
			}
			body.Write(chunk, 0, (int)Math.Min(read, expected - body.Length));
		}
		return body.ToArray();
	}

	private static Task WriteTextAsync(NetworkStream stream, int status, string text, CancellationToken cancellationToken)
	{
		return WriteRawAsync(stream, status, Encoding.UTF8.GetBytes(text), "text/plain; charset=utf-8", cancellationToken);
	}

	private static async Task WriteRawAsync(NetworkStream stream, int status, byte[] body, string contentType, CancellationToken cancellationToken)
	{
		string head = "HTTP/1.1 " + status.ToString() + " " + ReasonPhrase(status) + "\r\n"
			+ "Content-Type: " + contentType + "\r\n"
			+ "Content-Length: " + body.Length.ToString() + "\r\n"
			+ "Referrer-Policy: no-referrer\r\n"
            + "X-Content-Type-Options: nosniff\r\n"
			+ "Access-Control-Allow-Methods: POST, GET, OPTIONS\r\n"
			+ "Access-Control-Allow-Headers: content-type\r\n"
			+ "Cache-Control: no-store\r\n"
			+ "Connection: close\r\n\r\n";
		byte[] headBytes = Encoding.ASCII.GetBytes(head);
		await stream.WriteAsync(headBytes, cancellationToken).ConfigureAwait(false);
		if (body.Length != 0)
		{
			await stream.WriteAsync(body, cancellationToken).ConfigureAwait(false);
		}
		await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
	}

	private static string ReasonPhrase(int status)
	{
		return status switch
		{
			204 => "No Content",
			400 => "Bad Request",
			401 => "Unauthorized",
			404 => "Not Found",
            409 => "Conflict",
			413 => "Payload Too Large",
			422 => "Unprocessable Entity",
			_ => "OK"
		};
	}

	private void StopListener()
	{
		if (Interlocked.Exchange(ref _finished, 1) != 0)
		{
			return;
		}
		try
		{
			_listener.Stop();
		}
		catch (ObjectDisposedException)
		{
		}
		_stop.Cancel();
	}

	public async ValueTask DisposeAsync()
	{
		StopListener();
		if (_loop != null)
		{
			try
			{
				await _loop.ConfigureAwait(false);
			}
			catch (Exception)
			{
			}
			_loop = null;
		}
		_stop.Dispose();
	}
}

/// <summary>
/// Reads the JSON (or plain text) a phone sends and returns link entries. Accepted shapes:
/// {"configs":["vless://…", …]}, {"configs":[{"name":"…","content":"…"}]}, a bare array, or raw text.
/// </summary>
internal static class MobileSyncPayload
{
	public static MobileSyncImport Parse(string? body)
	{
		string text = (body ?? string.Empty).Trim();
		if (text.Length == 0)
		{
			return MobileSyncImport.Empty;
		}
		List<MobileSyncEntry> entries = new List<MobileSyncEntry>();
        MobileSyncFeatures? features = null;
		if (text.StartsWith("{", StringComparison.Ordinal) || text.StartsWith("[", StringComparison.Ordinal))
		{
			try
			{
				using JsonDocument document = JsonDocument.Parse(text);
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    var root = document.RootElement;
                    if (root.TryGetProperty("version", out var version) && (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number) || number != 1))
                        throw new NotSupportedException("Unsupported sync schema version.");
                    if (root.TryGetProperty("features", out var prefs) && prefs.ValueKind == JsonValueKind.Object)
                    {
                        bool? Flag(string key) => prefs.TryGetProperty(key, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : null;
                        features = new MobileSyncFeatures(Flag("blockAds"), Flag("blockMalware"), Flag("blockAdultContent"), Flag("fragmentTls"), Flag("routeIranDirect"));
                    }
                }
				string? deviceName = DefaultName(document.RootElement);
				Collect(document.RootElement, deviceName, entries);
			}
			catch (JsonException)
			{
				entries.Clear();
			}
		}
		if (entries.Count == 0)
		{
			AddText(text, null, entries);
		}
		return entries.Count == 0 ? MobileSyncImport.Empty : new MobileSyncImport(Deduplicate(entries), features);
	}

	private static void Collect(JsonElement element, string? defaultName, List<MobileSyncEntry> entries)
	{
		switch (element.ValueKind)
		{
		case JsonValueKind.Array:
			foreach (JsonElement item in element.EnumerateArray())
			{
				Collect(item, defaultName, entries);
			}
			break;
		case JsonValueKind.String:
			AddText(element.GetString(), defaultName, entries);
			break;
		case JsonValueKind.Object:
			string? name = StringProperty(element, "name", "title", "label", "device");
            if (element.TryGetProperty("value", out var sourceValue) && sourceValue.ValueKind == JsonValueKind.String
                && element.TryGetProperty("kind", out var sourceKind) && sourceKind.ValueKind == JsonValueKind.String)
            {
                string value = sourceValue.GetString() ?? "";
                if (sourceKind.GetString() == "subscription" && QrImportService.IsSubscriptionUrl(value))
                    entries.Add(new MobileSyncEntry(value.Trim(), name ?? defaultName, true));
                else if (sourceKind.GetString() == "configs")
                {
                    var configs = ConfigTextExtractor.Extract(value);
                    if (configs.Links.Count > 0) entries.Add(new MobileSyncEntry(string.Join("\n", configs.Links), name ?? defaultName, false));
                }
                return;
            }
			foreach (JsonProperty property in element.EnumerateObject())
			{
				string key = property.Name;
				if (IsNameKey(key))
				{
					continue;
				}
				Collect(property.Value, name ?? defaultName, entries);
			}
			break;
		}
	}

	private static bool IsNameKey(string key)
	{
		return string.Equals(key, "name", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(key, "title", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(key, "label", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(key, "device", StringComparison.OrdinalIgnoreCase);
	}

	private static string? DefaultName(JsonElement root)
	{
		return root.ValueKind == JsonValueKind.Object ? StringProperty(root, "device", "name", "source") : null;
	}

	private static string? StringProperty(JsonElement element, params string[] names)
	{
		foreach (string name in names)
		{
			if (element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
			{
				string? text = value.GetString();
				if (!string.IsNullOrWhiteSpace(text))
				{
					return text!.Trim();
				}
			}
		}
		return null;
	}

	private static void AddText(string? text, string? name, List<MobileSyncEntry> entries)
	{
		string value = (text ?? string.Empty).Trim();
		if (value.Length == 0)
		{
			return;
		}
		if (QrImportService.IsSubscriptionUrl(value))
		{
			entries.Add(new MobileSyncEntry(value, name, true));
			return;
		}
		ExtractedConfigs extracted = ConfigTextExtractor.Extract(value);
		foreach (string link in extracted.Links)
		{
			entries.Add(new MobileSyncEntry(link, name, false));
		}
	}

	private static IReadOnlyList<MobileSyncEntry> Deduplicate(List<MobileSyncEntry> entries)
	{
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		List<MobileSyncEntry> unique = new List<MobileSyncEntry>(entries.Count);
		foreach (MobileSyncEntry entry in entries)
		{
			if (seen.Add(entry.Value))
			{
				unique.Add(entry);
			}
		}
		return unique;
	}
}
