using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Errors;
using Nexora.Core.Models;
using Nexora.Core.Parsing;

namespace Nexora.Infrastructure.Network;

public sealed class SubscriptionServerProvider(HttpClient httpClient, IAppLogger logger) : IServerProvider
{
	private readonly HttpClient _httpClient = httpClient ?? throw new ArgumentNullException("httpClient");

	private readonly IAppLogger _logger = logger ?? throw new ArgumentNullException("logger");

	public IReadOnlyList<SubscriptionSource> Sources { get; set; } = Array.Empty<SubscriptionSource>();

	public IReadOnlyDictionary<string, int> LastCounts { get; private set; } = new Dictionary<string, int>(StringComparer.Ordinal);

	public IReadOnlyDictionary<string, string> SourceByServerId { get; private set; } = new Dictionary<string, string>(StringComparer.Ordinal);

	public string SourceName => "subscriptions";

	private static string Qualify(string serverId, string sourceId)
	{
		return serverId + "@" + sourceId;
	}

    public SubscriptionServerProvider ForSources(IReadOnlyList<SubscriptionSource> sources) => new(_httpClient, _logger) { Sources = sources };

    public IReadOnlyDictionary<string, string> LastFailures { get; private set; } = new Dictionary<string, string>();
    public Dictionary<string, SubscriptionInfo> LastInfo { get; } = new(StringComparer.Ordinal);

    public async Task<IReadOnlyList<VpnServer>> GetServersAsync(CancellationToken cancellationToken)
    {
        LastInfo.Clear();
        var enabled = Sources.Where(s => s.IsEnabled).ToList();
        if (enabled.Count == 0) { LastFailures = new Dictionary<string, string>(); return Adopt(Array.Empty<VpnServer>()); }
        var cached = await LoadCacheAsync(cancellationToken).ConfigureAwait(false) ?? Array.Empty<VpnServer>();
        var all = new List<VpnServer>();
        var refreshed = new List<SubscriptionSource>();
        var failures = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var source in enabled)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var servers = source.Kind == SubscriptionKind.Url
                    ? await FetchUrlAsync(source, cancellationToken).ConfigureAwait(false) : ParseManual(source);
                if (servers.Count == 0) throw new VpnException(VpnErrorCode.ServerListEmpty, "The source returned no usable configurations.");
                all.AddRange(servers.Select(server => server with { Id = Qualify(server.Id, source.Id), Source = source.Kind == SubscriptionKind.Url ? ServerSource.Subscription : ServerSource.Manual }));
                refreshed.Add(source);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception)
            {
                failures[source.Id] = exception is VpnException vpn ? vpn.Error.Code.ToString() : exception.GetType().Name;
                all.AddRange(BelongingTo(cached, new[] { source }));
                _logger.Log(LogLevel.Warning, "A subscription could not refresh; retaining its saved configurations.", exception);
            }
        }
        LastFailures = failures;
        var result = all.DistinctBy(s => s.Id, StringComparer.Ordinal).ToList();
        Adopt(result);
        if (result.Count == 0) throw new VpnException(failures.Count > 0 ? VpnErrorCode.BackendUnavailable : VpnErrorCode.ServerListEmpty, "No servers could be loaded from any source.");
        await SaveCacheAsync(result, refreshed, cancellationToken).ConfigureAwait(false);
        _logger.Log(LogLevel.Information, $"Loaded {result.Count} configurations; {failures.Count} source(s) retained their saved data.");
        return result;
    }

	private async Task<IReadOnlyList<VpnServer>> FetchUrlAsync(SubscriptionSource source, CancellationToken cancellationToken)
	{
		if (!Uri.TryCreate(source.Value, UriKind.Absolute, out Uri result) || (result.Scheme != Uri.UriSchemeHttp && result.Scheme != Uri.UriSchemeHttps))
		{
			throw new VpnException(VpnErrorCode.InvalidConfiguration, "The subscription address is not a valid http or https URL.");
		}
		if (result.Scheme == Uri.UriSchemeHttp)
		{
			_logger.Log(LogLevel.Warning, "A subscription URL uses plain HTTP, so its contents are not protected in transit.");
		}
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, result);
		request.Headers.TryAddWithoutValidation("User-Agent", "nexora");
		using HttpResponseMessage response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		if (!response.IsSuccessStatusCode)
		{
			throw new VpnException(VpnErrorCode.BackendUnavailable, $"The subscription server answered HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).");
		}
		string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
		if (body.TrimStart().StartsWith('<'))
		{
			throw new VpnException(VpnErrorCode.InvalidConfiguration, "The subscription answered with a web page instead of configurations (the link may have expired or is behind a login).");
		}
        var parsed = ParseText(body);
        string? header=response.Headers.TryGetValues("Subscription-Userinfo",out var values)?string.Join(";",values):null;
        string? profileTitle = HeaderValue(response, "Profile-Title") ?? HeaderValue(response, "X-Profile-Title") ??
            HeaderValue(response, "X-Subscription-Name") ?? HeaderValue(response, "X-Subscription-Title");
        string metadataText=Base64Text.TryDecodeUtf8(body,out var decoded)?decoded:body;
        System.Net.Http.Headers.ContentDispositionHeaderValue.TryParse(HeaderValue(response, "Content-Disposition"), out var disposition);
        string? fileName = disposition?.FileNameStar ?? disposition?.FileName;
        LastInfo[source.Id]=SubscriptionInfoParser.Parse(parsed.Select(s=>s.Name).Concat(metadataText.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Where(line=>!line.Contains("://"))),header,profileTitle:profileTitle,fileName:fileName);
		return parsed;
	}

    private static string? HeaderValue(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values)) return string.Join(" ", values);
        if (response.Content.Headers.TryGetValues(name, out values)) return string.Join(" ", values);
        return null;
    }

	private IReadOnlyList<VpnServer> ParseText(string text)
	{
		SubscriptionParseResult subscriptionParseResult = SubscriptionParser.Parse(text);
		if (subscriptionParseResult.Failures.Count > 0)
		{
			_logger.Log(LogLevel.Warning, $"{subscriptionParseResult.Failures.Count} entries could not be parsed and were skipped.");
		}
		return subscriptionParseResult.Servers;
	}

    private IReadOnlyList<VpnServer> ParseManual(SubscriptionSource source)
    {
        var parsed = ParseText(source.Value);
        if (parsed.Count == 1 && parsed[0] is { Protocol: VpnProtocol.OpenVPN } server &&
            !string.IsNullOrWhiteSpace(source.Name) && (server.Name == "OpenVPN" ||
                server.Name == server.Host || server.Name == $"{server.Host}:{server.Port}"))
            return new[] { server with { Name = source.Name } };
        return parsed;
    }

	private async Task SaveCacheAsync(IReadOnlyList<VpnServer> servers, IReadOnlyList<SubscriptionSource> loaded, CancellationToken cancellationToken)
	{
		_ = 1;
		try
		{
			HashSet<string> refreshed = loaded.Select((SubscriptionSource x) => x.Id).ToHashSet(StringComparer.Ordinal);
			IEnumerable<VpnServer> collection = ((await LoadCacheAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false)) ?? Array.Empty<VpnServer>()).Where((VpnServer server) =>
			{
				int num = server.Id.LastIndexOf('@');
				return num >= 0 && !refreshed.Contains(server.Id.Substring(num + 1));
			});
			List<VpnServer> list = new List<VpnServer>();
			list.AddRange(servers);
			list.AddRange(collection.Where(old => !servers.Any(current => current.Id == old.Id)));
			string contents = JsonSerializer.Serialize((IReadOnlyList<VpnServer>)new _003C_003Ez__ReadOnlyList<VpnServer>(list), (JsonSerializerOptions?)null);
			string temporary = AppPaths.ServerCacheFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllTextAsync(temporary, contents, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporary, AppPaths.ServerCacheFile, overwrite: true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "The server cache could not be written.", exception);
		}
	}

	internal static IReadOnlyList<VpnServer> BelongingTo(IReadOnlyList<VpnServer> cached, IReadOnlyList<SubscriptionSource> sources)
	{
		HashSet<string> owners = sources.Select((SubscriptionSource s) => s.Id).ToHashSet(StringComparer.Ordinal);
		List<VpnServer> list = new List<VpnServer>();
		list.AddRange(cached.Where((VpnServer server) =>
		{
			int num = server.Id.LastIndexOf('@');
			return num >= 0 && owners.Contains(server.Id.Substring(num + 1));
		}));
		return new _003C_003Ez__ReadOnlyList<VpnServer>(list);
	}

	private IReadOnlyList<VpnServer> Adopt(IReadOnlyList<VpnServer> servers)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
		Dictionary<string, int> dictionary2 = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (VpnServer server in servers)
		{
			int num = server.Id.LastIndexOf('@');
			if (num >= 0)
			{
				string text = server.Id.Substring(num + 1);
				dictionary[server.Id] = text;
				if (!SubscriptionInfoParser.IsSummaryLabel(server.Name)) dictionary2[text] = dictionary2.GetValueOrDefault(text) + 1;
			}
		}
		SourceByServerId = dictionary;
		LastCounts = dictionary2;
		return servers;
	}

	/// <summary>Returns the configurations kept on disk so callers can show them before touching the network.</summary>
	public Task<IReadOnlyList<VpnServer>> GetCachedServersAsync(CancellationToken cancellationToken) => Task.Run(() => ReadCachedServersAsync(cancellationToken), cancellationToken);

    private async Task<IReadOnlyList<VpnServer>> ReadCachedServersAsync(CancellationToken cancellationToken)
	{
		IReadOnlyList<VpnServer> cached = await LoadCacheAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false) ?? Array.Empty<VpnServer>();
		List<SubscriptionSource> enabled = Sources.Where((SubscriptionSource s) => s.IsEnabled).ToList();
        var kept = BelongingTo(cached, enabled.Where(s => s.Kind == SubscriptionKind.Url).ToArray()).ToList();
        foreach (var source in enabled.Where(s => s.Kind == SubscriptionKind.Manual))
            kept.AddRange(ParseManual(source).Select(server => server with { Id = Qualify(server.Id, source.Id), Source = source.Kind == SubscriptionKind.Url ? ServerSource.Subscription : ServerSource.Manual }));
		_logger.Log(LogLevel.Information, $"Showing {kept.Count} saved configurations while the subscriptions refresh.");
		return Adopt(kept.DistinctBy(s => s.Id, StringComparer.Ordinal).ToArray());
	}

	private async Task<IReadOnlyList<VpnServer>?> LoadCacheAsync(CancellationToken cancellationToken)
	{
		if (!File.Exists(AppPaths.ServerCacheFile))
		{
			return null;
		}
		try
		{
			return JsonSerializer.Deserialize<List<VpnServer>>(await File.ReadAllTextAsync(AppPaths.ServerCacheFile, cancellationToken).ConfigureAwait(continueOnCapturedContext: false))?.Select((VpnServer s) => s with
			{
				Source = ServerSource.Subscription
			}).ToList();
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
		catch (Exception exception)
		{
			_logger.Log(LogLevel.Warning, "The server cache could not be read.", exception);
			return null;
		}
	}
}
