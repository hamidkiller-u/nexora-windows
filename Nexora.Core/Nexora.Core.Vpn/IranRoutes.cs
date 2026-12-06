using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;

namespace Nexora.Core.Vpn;

public static class IranRoutes
{
	private static readonly Lock Gate = new Lock();

	private static IReadOnlyList<string>? _networks;

	private static IReadOnlyList<string>? _domains;

	public static IReadOnlyList<string> Networks
	{
		get
		{
			using (Gate.EnterScope())
			{
				return _networks ?? (_networks = Load("ir-ipv4.txt.gz"));
			}
		}
	}

	public static IReadOnlyList<string> Domains
	{
		get
		{
			using (Gate.EnterScope())
			{
				return _domains ?? (_domains = Load("ir-domains.txt.gz"));
			}
		}
	}

	private static List<string> Load(string name)
	{
		using Stream stream = typeof(IranRoutes).Assembly.GetManifestResourceStream("Nexora.Core.GeoIp." + name);
		if (stream == null)
		{
			return new List<string>();
		}
		using GZipStream stream2 = new GZipStream(stream, CompressionMode.Decompress);
		using StreamReader streamReader = new StreamReader(stream2);
		List<string> list = new List<string>();
		while (true)
		{
			string text = streamReader.ReadLine();
			if (text == null)
			{
				break;
			}
			string text2 = text.Trim();
			if (text2.Length > 0 && !text2.StartsWith('#'))
			{
				list.Add(text2);
			}
		}
		return list;
	}
}
