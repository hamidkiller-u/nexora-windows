using System;
using Microsoft.Win32;

namespace Nexora.Infrastructure.Network;

public static class ProxyOwnership
{
	private const string InternetSettings = "Software\\Microsoft\\Windows\\CurrentVersion\\Internet Settings";

	public static string? Current()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Internet Settings", writable: false);
			if (registryKey == null)
			{
				return null;
			}
			return ((registryKey.GetValue("ProxyEnable") as int?).GetValueOrDefault() == 0) ? null : (registryKey.GetValue("ProxyServer") as string);
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static bool IsOurs(string? proxy, int httpPort)
	{
		if (string.IsNullOrWhiteSpace(proxy))
		{
			return false;
		}
		string value = $":{httpPort}";
		string[] array = proxy.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string text in array)
		{
			string text2 = (text.Contains('=', StringComparison.Ordinal) ? text.Substring(text.IndexOf('=', StringComparison.Ordinal) + 1) : text);
			if ((text2.Contains("127.0.0.1", StringComparison.Ordinal) || text2.Contains("localhost", StringComparison.OrdinalIgnoreCase) || text2.Contains("[::1]", StringComparison.Ordinal)) && text2.EndsWith(value, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}

	public static bool IsTakenOver(int httpPort)
	{
		return !IsOurs(Current(), httpPort);
	}
}
