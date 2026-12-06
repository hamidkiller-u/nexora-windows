using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Parsing;

namespace Nexora.App.Services;

public enum QrPayloadKind
{
	Empty,
	SingleConfig,
	ConfigList,
	Subscription,
	Unknown
}

public sealed record QrImportResult(QrPayloadKind Kind, IReadOnlyList<string> Links, bool SubscriptionFetched, string FailureReason, int RejectedCount)
{
	public bool HasLinks => Links.Count > 0;
}

public static class QrImportService
{
	private const string SchemeSeparator = ":" + "/" + "/";

	public static readonly TimeSpan FetchTimeout = TimeSpan.FromSeconds(15);

	public static QrPayloadKind Classify(string? text)
	{
		string value = (text ?? string.Empty).Trim();
		if (value.Length == 0)
		{
			return QrPayloadKind.Empty;
		}
		if (IsSubscriptionUrl(value))
		{
			return QrPayloadKind.Subscription;
		}
		ExtractedConfigs extracted = ConfigTextExtractor.Extract(value);
		if (extracted.Links.Count == 0)
		{
			return QrPayloadKind.Unknown;
		}
		if (extracted.Links.Count == 1 && !value.Contains('\n') && !value.Contains('\r'))
		{
			return QrPayloadKind.SingleConfig;
		}
		return QrPayloadKind.ConfigList;
	}

	public static bool IsSubscriptionUrl(string? value)
	{
		string text = (value ?? string.Empty).Trim();
		if (text.Contains('\n') || text.Contains('\r') || !text.Contains(SchemeSeparator, StringComparison.Ordinal))
		{
			return false;
		}
		return text.StartsWith("https" + SchemeSeparator, StringComparison.OrdinalIgnoreCase) || text.StartsWith("http" + SchemeSeparator, StringComparison.OrdinalIgnoreCase);
	}

	public static async Task<QrImportResult> ResolveAsync(string? text, Func<string, CancellationToken, Task<string>>? download = null, CancellationToken ct = default)
	{
		string value = (text ?? string.Empty).Trim();
		QrPayloadKind kind = Classify(value);
		if (kind == QrPayloadKind.Empty)
		{
			return new QrImportResult(QrPayloadKind.Empty, Array.Empty<string>(), false, string.Empty, 0);
		}
		if (kind == QrPayloadKind.Subscription)
		{
			ExtractedConfigs embedded = ConfigTextExtractor.Extract(value);
			Func<string, CancellationToken, Task<string>> fetch = download ?? FetchTextAsync;
			string body;
			try
			{
				body = await fetch(value, ct).ConfigureAwait(true) ?? string.Empty;
			}
			catch (Exception exception) when (exception is HttpRequestException || exception is TaskCanceledException || exception is InvalidOperationException || exception is UriFormatException || exception is NotSupportedException)
			{
				return new QrImportResult(QrPayloadKind.Subscription, embedded.Links, false, Describe(exception), embedded.Rejected.Count);
			}
			ExtractedConfigs fetched = ConfigTextExtractor.Extract(body);
			if (fetched.Links.Count == 0)
			{
				string reason = fetched.Rejected.Count == 0 ? "the subscription returned no configurations" : fetched.Rejected[0];
				return new QrImportResult(QrPayloadKind.Subscription, embedded.Links, false, reason, fetched.Rejected.Count + embedded.Rejected.Count);
			}
			return new QrImportResult(QrPayloadKind.Subscription, fetched.Links, true, string.Empty, fetched.Rejected.Count);
		}
		ExtractedConfigs configs = ConfigTextExtractor.Extract(value);
		if (configs.Links.Count == 0)
		{
			string reason = configs.Rejected.Count == 0 ? "the code holds no known configuration link" : configs.Rejected[0];
			return new QrImportResult(QrPayloadKind.Unknown, Array.Empty<string>(), false, reason, configs.Rejected.Count);
		}
		return new QrImportResult(kind, configs.Links, false, string.Empty, configs.Rejected.Count);
	}

	public static async Task<string> FetchTextAsync(string url, CancellationToken ct)
	{
		using HttpClient client = new HttpClient { Timeout = FetchTimeout };
		client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "nexora");
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
		timeout.CancelAfter(FetchTimeout);
		using HttpResponseMessage response = await client.GetAsync(new Uri(url), timeout.Token).ConfigureAwait(true);
		response.EnsureSuccessStatusCode();
		return await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(true);
	}

	private static string Describe(Exception exception)
	{
		string message = exception.GetBaseException().Message;
		if (string.IsNullOrWhiteSpace(message))
		{
			message = exception.GetType().Name;
		}
		return message.Length > 160 ? message.Substring(0, 160) : message;
	}
}
