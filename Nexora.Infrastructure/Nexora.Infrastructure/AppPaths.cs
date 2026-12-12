using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Nexora.Infrastructure;

public static class AppPaths
{
	private const string ProductFolder = "nexora";

	private const string FormerProductFolder = "vpnsell2023";

	public static string DataDirectory { get; } = EnsureDirectory(Environment.GetEnvironmentVariable("NEXORA_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "nexora"));

	public static string LogDirectory { get; } = EnsureDirectory(Path.Combine(DataDirectory, "logs"));

	public static string CoreConfigFile => Path.Combine(DataDirectory, "core-config.generated.json");

	public static string TransportConfigFile => Path.Combine(DataDirectory, "transport-config.generated.json");

	public static string ProxyBackupFile => Path.Combine(DataDirectory, "proxy-backup.json");

	public static string DnsBackupFile => Path.Combine(DataDirectory, "dns-backup.json");

	public static string FirewallBackupFile => Path.Combine(DataDirectory, "firewall-backup.json");

	public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

	public static string SecureStorageFile => Path.Combine(DataDirectory, "credentials.dat");

	public static string ServerCacheFile => Path.Combine(DataDirectory, "servers.cache.json");

	public static string CoreExecutable
	{
		get
		{
			string baseDirectory = AppContext.BaseDirectory;
			string text = Path.Combine(baseDirectory, "singbox", "sing-box.exe");
			if (File.Exists(text))
			{
				return text;
			}
			InlineArray9<string> buffer = default;
			buffer[0] = baseDirectory;
			buffer[1] = "..";
			buffer[2] = "..";
			buffer[3] = "..";
			buffer[4] = "..";
			buffer[5] = "..";
			buffer[6] = "assets";
			buffer[7] = "singbox";
			buffer[8] = "sing-box.exe";
			return Path.GetFullPath(Path.Combine(buffer));
		}
	}

	public static string XrayExecutable => ResolveCore("xray", "xray.exe");

	public static string DnsttClientExecutable => ResolveCore("dnstt", "dnstt-client.exe");

	public static string OpenVpnExecutable
	{
		get
		{
			if (File.Exists(Nexora.Dependencies.OpenVpnPrerequisite.Executable)) return Nexora.Dependencies.OpenVpnPrerequisite.Executable;
			string[] candidates =
			{
				Path.Combine(AppContext.BaseDirectory, "openvpn", "openvpn.exe"),
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OpenVPN", "bin", "openvpn.exe"),
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "OpenVPN", "bin", "openvpn.exe")
			};
			return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
		}
	}

	private static string ResolveCore(string folder, string fileName)
	{
		string baseDirectory = AppContext.BaseDirectory;
		string text = Path.Combine(baseDirectory, folder, fileName);
		if (File.Exists(text))
		{
			return text;
		}
		InlineArray9<string> buffer = default;
		buffer[0] = baseDirectory;
		buffer[1] = "..";
		buffer[2] = "..";
		buffer[3] = "..";
		buffer[4] = "..";
		buffer[5] = "..";
		buffer[6] = "assets";
		buffer[7] = folder;
		buffer[8] = fileName;
		return Path.GetFullPath(Path.Combine(buffer));
	}

	private static string EnsureDirectory(string path)
	{
		Directory.CreateDirectory(path);
		return path;
	}

	public static void CarryOverFormerData()
	{
		try
		{
			if (!File.Exists(Path.Combine(DataDirectory, "settings.json")))
			{
				string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "vpnsell2023");
				if (Directory.Exists(text))
				{
					CopyInto(text, DataDirectory);
				}
			}
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	private static void CopyInto(string from, string to)
	{
		Directory.CreateDirectory(to);
		string[] files = Directory.GetFiles(from);
		foreach (string text in files)
		{
			string text2 = Path.Combine(to, Path.GetFileName(text));
			if (!File.Exists(text2))
			{
				File.Copy(text, text2);
			}
		}
		files = Directory.GetDirectories(from);
		foreach (string text3 in files)
		{
			if (!string.Equals(Path.GetFileName(text3), "logs", StringComparison.OrdinalIgnoreCase))
			{
				CopyInto(text3, Path.Combine(to, Path.GetFileName(text3)));
			}
		}
	}
}
