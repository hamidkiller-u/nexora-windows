using System;
using System.IO;
using System.Threading;

namespace Nexora.Core.Vpn;

public static class AdRules
{
	private static readonly Lock Gate = new Lock();

	private static AdRuleSet? _current;

	public static string? OverridePath { get; set; }

	public static string LastRefusal { get; private set; } = string.Empty;

	public static AdRuleSet Current
	{
		get
		{
			using (Gate.EnterScope())
			{
				return _current ?? (_current = Load());
			}
		}
	}

	public static AdRuleSet Reload()
	{
		using (Gate.EnterScope())
		{
			_current = Load();
			return _current;
		}
	}

	private static AdRuleSet Load()
	{
		AdRuleSet adRuleSet = AdRuleSet.Parse(ReadEmbedded("youtube-ads.rules"));
		LastRefusal = string.Empty;
		string overridePath = OverridePath;
		if (string.IsNullOrWhiteSpace(overridePath) || !File.Exists(overridePath))
		{
			return adRuleSet;
		}
		try
		{
			AdRuleSet candidate = AdRuleSet.Parse(File.ReadAllText(overridePath));
			if (AdRuleSet.TryAccept(adRuleSet, candidate, out AdRuleSet accepted, out string reason))
			{
				return accepted;
			}
			LastRefusal = reason;
		}
		catch (IOException ex)
		{
			LastRefusal = ex.Message;
		}
		catch (UnauthorizedAccessException ex2)
		{
			LastRefusal = ex2.Message;
		}
		return adRuleSet;
	}

	private static string ReadEmbedded(string name)
	{
		using Stream stream = typeof(AdRules).Assembly.GetManifestResourceStream("Nexora.Core.Rules." + name);
		if (stream == null)
		{
			return string.Empty;
		}
		using StreamReader streamReader = new StreamReader(stream);
		return streamReader.ReadToEnd();
	}
}
