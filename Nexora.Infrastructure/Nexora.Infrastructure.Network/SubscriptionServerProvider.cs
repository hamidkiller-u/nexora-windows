using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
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

    public enum FailureReason { InvalidAddress, Network, Timeout, Http, WebPage, Empty, Unreadable }
    public sealed record RefreshFailure(FailureReason Reason, int? HttpStatus = null,
        SubscriptionAccountStatus Account = SubscriptionAccountStatus.ActiveOrUnknown);
    private sealed class RefreshException(RefreshFailure failure) : Exception(failure.Reason.ToString())
    {
        public RefreshFailure Failure { get; } = failure;
    }

    public IReadOnlyDictionary<string, RefreshFailure> LastFailures { get; private set; } =
        new Dictionary<string, RefreshFailure>();
    public ConcurrentDictionary<string, SubscriptionInfo> LastInfo { get; } = new(StringComparer.Ordinal);

    public async Task<IReadOnlyList<VpnServer>> GetServersAsync(CancellationToken cancellationToken)
    {
        LastInfo.Clear();
        var enabled = Sources.Where(s => s.IsEnabled).ToList();
        if (enabled.Count == 0) { LastFailures = new Dictionary<string, RefreshFailure>(); return Adopt(Array.Empty<VpnServer>()); }
        var cached = await LoadCacheAsync(cancellationToken).ConfigureAwait(false) ?? Array.Empty<VpnServer>();
        var results = new IReadOnlyList<VpnServer>[enabled.Count];
        var refreshed = new ConcurrentBag<SubscriptionSource>();
        var failures = new ConcurrentDictionary<string, RefreshFailure>(StringComparer.Ordinal);
        await Parallel.ForEachAsync(Enumerable.Range(0, enabled.Count), new ParallelOptions
        {
            MaxDegreeOfParallelism = 4,
            CancellationToken = cancellationToken
        }, async (index, token) =>
        {
            var source = enabled[index];
            try
            {
                var servers = source.Kind == SubscriptionKind.Url
                    ? await FetchUrlAsync(source, cached, token).ConfigureAwait(false) : ParseManual(source);
                if (servers.Count == 0) throw new RefreshException(new(FailureReason.Empty));
                results[index] = servers.Select(server => server with { Id = Qualify(server.Id, source.Id),
                    Source = source.Kind == SubscriptionKind.Url ? ServerSource.Subscription : ServerSource.Manual }).ToArray();
                refreshed.Add(source);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception exception)
            {
                var failure = exception switch
                {
                    RefreshException refresh => refresh.Failure,
                    OperationCanceledException => new(FailureReason.Timeout),
                    HttpRequestException => new(FailureReason.Network),
                    _ => new(FailureReason.Unreadable)
                };
                failures[source.Id] = failure;
                results[index] = BelongingTo(cached, new[] { source });
                _logger.Log(LogLevel.Warning, "A subscription could not refresh; retaining its saved configurations. " +
                    failure.Reason + (failure.HttpStatus is { } status ? $" (HTTP {status})" : string.Empty));
            }
        }).ConfigureAwait(false);
        LastFailures = failures;
        var result = results.SelectMany(rows => rows).DistinctBy(s => s.Id, StringComparer.Ordinal).ToList();
        Adopt(result);
        if (refreshed.Count > 0) await SaveCacheAsync(result, refreshed.ToArray(), cancellationToken).ConfigureAwait(false);
        _logger.Log(LogLevel.Information, $"Loaded {result.Count} configurations; {failures.Count} source(s) retained their saved data.");
        return result;
    }

    private async Task<IReadOnlyList<VpnServer>> FetchUrlAsync(SubscriptionSource source, IReadOnlyList<VpnServer> cached, CancellationToken token)
    {
        if (!Uri.TryCreate(source.Value, UriKind.Absolute, out var address) ||
            address.Scheme is not ("http" or "https"))
            throw new RefreshException(new(FailureReason.InvalidAddress));

        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.UserAgent.ParseAdd("nexora");
        if (address.Scheme == Uri.UriSchemeHttps)
        {
            var routes = BelongingTo(cached, new[] { source }).Where(server =>
                server.Protocol != VpnProtocol.OpenVPN && !SubscriptionInfoParser.IsSummaryLabel(server.Name) &&
                ClassifyAccountNotice(server.Name) == SubscriptionAccountStatus.ActiveOrUnknown)
                .DistinctBy(server => (server.Host, server.Port, server.Protocol)).Take(2).ToArray();
            if (routes.Length > 0) request.Options.Set(SubscriptionHttpHandler.CachedRoutes, routes);
        }
        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
        var metadata = Base64Text.TryDecodeUtf8(body, out var decoded) ? decoded : body;
        string? profileTitle = HeaderValue(response, "Profile-Title") ?? HeaderValue(response, "X-Profile-Title") ??
            HeaderValue(response, "X-Subscription-Name") ?? HeaderValue(response, "X-Subscription-Title");
        System.Net.Http.Headers.ContentDispositionHeaderValue.TryParse(HeaderValue(response, "Content-Disposition"), out var disposition);

        bool webPage = metadata.TrimStart().StartsWith('<');
        var parsed = response.IsSuccessStatusCode && !webPage ? ParseText(body) : Array.Empty<VpnServer>();
        var status = parsed.Any(server => !SubscriptionInfoParser.IsSummaryLabel(server.Name) &&
            ClassifyAccountNotice(server.Name) == SubscriptionAccountStatus.ActiveOrUnknown)
            ? SubscriptionAccountStatus.ActiveOrUnknown
            : ClassifyAccountNotice(string.Join("\n", parsed.Select(s => s.Name).Append(metadata)));
        var info = SubscriptionInfoParser.Parse(parsed.Select(s => s.Name).Concat(
                metadata.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Where(line => !line.Contains("://"))),
            HeaderValue(response, "Subscription-Userinfo"), profileTitle: profileTitle,
            fileName: disposition?.FileNameStar ?? disposition?.FileName);

        if (status == SubscriptionAccountStatus.ActiveOrUnknown)
            status = info.StatusAt(DateTimeOffset.UtcNow);
        if (!response.IsSuccessStatusCode)
            throw new RefreshException(new(FailureReason.Http, (int)response.StatusCode, status));
        if (webPage)
            throw new RefreshException(new(FailureReason.WebPage, Account: status));

        if (parsed.Count == 0 || (status != SubscriptionAccountStatus.ActiveOrUnknown &&
            parsed.All(s => SubscriptionInfoParser.IsSummaryLabel(s.Name) ||
                ClassifyAccountNotice(s.Name) != SubscriptionAccountStatus.ActiveOrUnknown)))
        {
            if (info.HasDetails && status != SubscriptionAccountStatus.ActiveOrUnknown) LastInfo[source.Id] = info;
            throw new RefreshException(new(string.IsNullOrWhiteSpace(body) ? FailureReason.Empty : FailureReason.Unreadable, Account: status));
        }

        LastInfo[source.Id] = info;
        return parsed;
    }

    internal static SubscriptionAccountStatus ClassifyAccountNotice(string message)
    {
        string normalized = message.ToLowerInvariant().Replace('_', ' ').Replace('-', ' ');
        if (normalized.Contains("user not found") || normalized.Contains("account not found") ||
            normalized.Contains("کاربر یافت نشد") ||
            normalized.Contains("کاربر پیدا نشد"))
            return SubscriptionAccountStatus.UserMissing;
        if (normalized.Contains("traffic limit reached") || normalized.Contains("quota exceeded") ||
            normalized.Contains("traffic exhausted") || normalized.Contains("حجم شما تمام") ||
            normalized.Contains("حجم اشتراک به پایان"))
            return SubscriptionAccountStatus.QuotaExhausted;
        if (normalized.Contains("subscription expired") || normalized.Contains("account expired") ||
            normalized.Contains("اشتراک منقضی") || normalized.Contains("اعتبار اشتراک به پایان"))
            return SubscriptionAccountStatus.Expired;
        return SubscriptionAccountStatus.ActiveOrUnknown;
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
            var ids = servers.Select(server => server.Id).ToHashSet(StringComparer.Ordinal);
			list.AddRange(collection.Where(old => !ids.Contains(old.Id)));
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
