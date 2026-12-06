using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Nexora.Core.Vpn;

public static class ContentFilter
{
	private static readonly Lock Gate = new Lock();

	private static readonly Dictionary<string, IReadOnlyList<string>> Cache = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

	public static IReadOnlyList<string> AllowedFor(ContentFilterCategories categories)
	{
		if (categories != ContentFilterCategories.None)
		{
			return AdRules.Current.Allowed;
		}
		return Array.Empty<string>();
	}

	public static IReadOnlyList<string> DomainsFor(ContentFilterCategories categories)
	{
		if (categories == ContentFilterCategories.None)
		{
			return Array.Empty<string>();
		}
		List<IReadOnlyList<string>> list = new List<IReadOnlyList<string>>(4);
		if (categories.HasFlag(ContentFilterCategories.Ads))
		{
			list.Add(Load("ads"));
		}
		if (categories.HasFlag(ContentFilterCategories.YouTubeAds))
		{
			list.Add(AdRules.Current.Blocked);
		}
		if (categories.HasFlag(ContentFilterCategories.AdultContent))
		{
			list.Add(Load("adult"));
		}
		if (categories.HasFlag(ContentFilterCategories.Malware))
		{
			list.Add(Load("danger"));
		}
		HashSet<string> hashSet = new HashSet<string>(list.Sum((IReadOnlyList<string> p) => p.Count), StringComparer.OrdinalIgnoreCase);
		foreach (IReadOnlyList<string> item in list)
		{
			foreach (string item2 in item)
			{
				hashSet.Add(item2);
			}
		}
		IReadOnlyList<string> allowed = AdRules.Current.Allowed;
		if (allowed.Count > 0)
		{
			hashSet.RemoveWhere((string domain) => IsUnder(domain, allowed));
		}
		return new _003C_003Ez__ReadOnlyArray<string>(hashSet.ToArray());
	}

	private static bool IsUnder(string domain, IReadOnlyList<string> suffixes)
	{
		foreach (string suffix in suffixes)
		{
			if (!domain.Equals(suffix, StringComparison.OrdinalIgnoreCase))
			{
				if (domain.Length <= suffix.Length)
				{
					continue;
				}
				int num = suffix.Length + 1;
				if (domain[domain.Length - num] != '.' || !domain.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
			}
			return true;
		}
		return false;
	}

	public static int CountFor(ContentFilterCategories categories)
	{
		return DomainsFor(categories).Count;
	}

	private static IReadOnlyList<string> Load(string name)
	{
		using (Gate.EnterScope())
		{
			if (Cache.TryGetValue(name, out IReadOnlyList<string> value))
			{
				return value;
			}
			Assembly assembly = typeof(ContentFilter).GetTypeInfo().Assembly;
			string name2 = "Nexora.Core.Blocklists." + name + ".txt.gz";
			using Stream stream = assembly.GetManifestResourceStream(name2);
			if (stream == null)
			{
				Cache[name] = Array.Empty<string>();
				return Cache[name];
			}
			using GZipStream stream2 = new GZipStream(stream, CompressionMode.Decompress);
			using StreamReader streamReader = new StreamReader(stream2);
			List<string> list = new List<string>(4096);
			while (true)
			{
				string text = streamReader.ReadLine();
				if (text == null)
				{
					break;
				}
				string text2 = text.Trim();
				bool flag = text2.Length > 0;
				if (flag)
				{
					char c = text2[0];
					bool flag2 = ((c == '!' || c == '#') ? true : false);
					flag = !flag2;
				}
				if (flag)
				{
					list.Add(text2);
				}
			}
			Cache[name] = list;
			return list;
		}
	}
}
