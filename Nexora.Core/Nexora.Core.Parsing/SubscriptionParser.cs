using System;
using System.Collections.Generic;
using Nexora.Core.Models;

namespace Nexora.Core.Parsing;

public static class SubscriptionParser
{
	public static SubscriptionParseResult Parse(string? body)
	{
		if (string.IsNullOrWhiteSpace(body))
		{
			return new SubscriptionParseResult
			{
				Servers = Array.Empty<VpnServer>(),
				Failures = Array.Empty<(int, string)>()
			};
		}
		bool wasEncoded = false;
		string text = body;
		if (Base64Text.LooksLikeBase64(body) && Base64Text.TryDecodeUtf8(body, out string decoded) && decoded.Contains("://", StringComparison.Ordinal))
		{
			text = decoded;
			wasEncoded = true;
		}
		List<VpnServer> list = new List<VpnServer>();
		List<(int, string)> list2 = new List<(int, string)>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		string[] array = text.Split(new char[2] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string text2 = array[i].Trim();
			if (text2.Length == 0 || text2.StartsWith('#'))
			{
				continue;
			}
			if (!ShareLinkParser.TryParse(text2, out VpnServer server, out string error))
			{
                var extractedLine = ConfigTextExtractor.Extract(text2);
                foreach (string link in extractedLine.Links)
                {
                    if (!ShareLinkParser.TryParse(link, out var embedded, out _)) continue;
                    string id = embedded.Id; int suffix = 2;
                    while (!hashSet.Add(id)) id = $"{embedded.Id}-{suffix++}";
                    list.Add(embedded with { Id = id, Source = ServerSource.Subscription });
                }
                if (extractedLine.Links.Count == 0) list2.Add((i + 1, error));
				continue;
			}
			string text3 = server.Id;
			int num = 2;
			while (!hashSet.Add(text3))
			{
				text3 = $"{server.Id}-{num++}";
			}
			list.Add(server with
			{
				Id = text3,
				Source = ServerSource.Subscription
			});
		}
		if (list.Count == 0)
		{
			List<string> rejected = new List<string>();
			ExtractedConfigs extracted = ConfigTextExtractor.Extract(text);
			rejected.AddRange(extracted.Rejected);
			foreach (string link in extracted.Links)
			{
				if (!ShareLinkParser.TryParse(link, out VpnServer parsed, out string reason))
				{
					rejected.Add(reason);
					continue;
				}
				string unique = parsed.Id;
				int suffix = 2;
				while (!hashSet.Add(unique))
				{
					unique = $"{parsed.Id}-{suffix++}";
				}
				list.Add(parsed with
				{
					Id = unique,
					Source = ServerSource.Subscription
				});
			}
			if (list.Count > 0) list2.Clear();
			if (list.Count == 0 && rejected.Count > 0)
			{
				list2.Add((1, rejected[0]));
			}
		}
		return new SubscriptionParseResult
		{
			Servers = list,
			Failures = list2,
			WasEncoded = wasEncoded
		};
	}
}
