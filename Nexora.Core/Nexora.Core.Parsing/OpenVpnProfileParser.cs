using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Nexora.Core.Models;

namespace Nexora.Core.Parsing;

/// <summary>Imports OpenVPN client profiles without flattening their TLS or route directives.</summary>
public static class OpenVpnProfileParser
{
	public static bool LooksLikeProfile(string text)
	{
		if (string.IsNullOrWhiteSpace(text)) return false;
		bool client = false, remote = false, tun = false;
		foreach (string rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
		{
			string line = rawLine.Trim();
			if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';')) continue;
			string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 0) continue;
			client |= parts[0].Equals("client", StringComparison.OrdinalIgnoreCase);
			remote |= parts[0].Equals("remote", StringComparison.OrdinalIgnoreCase);
			tun |= parts[0].Equals("dev", StringComparison.OrdinalIgnoreCase) && parts.Length > 1 && parts[1].StartsWith("tun", StringComparison.OrdinalIgnoreCase);
		}
		return client && remote && tun;
	}

	public static bool TryParse(string? profile, out VpnServer? server, out string error)
	{
		server = null;
		error = string.Empty;
		if (string.IsNullOrWhiteSpace(profile) || profile.Length > 1_048_576)
		{
			error = "OpenVPN profile is empty or exceeds the 1 MiB import limit.";
			return false;
		}

		string host = string.Empty;
		int port = 1194;
		string proto = "udp";
		bool client = false, tun = false;
		Dictionary<string, string> transport = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		transport["profile"] = profile.Trim();
		foreach (string rawLine in profile.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
		{
			string line = rawLine.Trim();
			if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';')) continue;
			string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 0) continue;
			if (parts[0].Equals("client", StringComparison.OrdinalIgnoreCase)) client = true;
			else if (parts[0].Equals("dev", StringComparison.OrdinalIgnoreCase)) tun |= parts.Length > 1 && parts[1].StartsWith("tun", StringComparison.OrdinalIgnoreCase);
			else if (parts[0].Equals("proto", StringComparison.OrdinalIgnoreCase) && parts.Length > 1) proto = parts[1];
			else if (parts[0].Equals("remote", StringComparison.OrdinalIgnoreCase) && parts.Length > 1 && host.Length == 0)
			{
				host = parts[1].Trim('[', ']');
				if (parts.Length > 2 && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int parsedPort) && parsedPort is > 0 and <= 65535) port = parsedPort;
			}
			else if (parts.Length > 1 && parts[0] is "cipher" or "data-ciphers" or "auth" or "tls-version-min" or "remote-cert-tls")
			{
				transport[parts[0]] = string.Join(" ", parts.Skip(1));
			}
		}

		if (!client || !tun || string.IsNullOrWhiteSpace(host) || Uri.CheckHostName(host) == UriHostNameType.Unknown)
		{
			error = "OpenVPN import needs a client profile with dev tun and at least one valid remote host.";
			return false;
		}
		transport["proto"] = proto;
		server = new VpnServer
		{
			Id = "openvpn-" + host + "-" + port.ToString(CultureInfo.InvariantCulture),
			Name = $"{host}:{port}",
			Host = host,
			Port = port,
			Protocol = VpnProtocol.OpenVPN,
			Transport = transport,
			Source = ServerSource.Manual
		};
		return true;
	}

	public static bool IsSafeForInAppConnection(string profile, out string error)
	{
		string[] forbidden = { "up", "down", "route-up", "route-pre-down", "ipchange", "tls-verify", "plugin", "config", "management" };
		foreach (string rawLine in profile.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
		{
			string line = rawLine.Trim();
			if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';') || line.StartsWith('<')) continue;
			string directive = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
			if (forbidden.Contains(directive, StringComparer.OrdinalIgnoreCase) || directive.StartsWith("management", StringComparison.OrdinalIgnoreCase))
			{
				error = $"OpenVPN directive '{directive}' can execute local commands or alter the control channel; this profile is blocked for in-app use.";
				return false;
			}
		}
		error = string.Empty;
		return true;
	}

	public static bool TryPrepareRuntimeProfile(string profile, string credential, string authFilePath, string managementPasswordPath, string managementPassword, int managementPort, out string runtimeProfile, out string authContents, out string error)
	{
		runtimeProfile = string.Empty;
		authContents = string.Empty;
		if (!TryParse(profile, out _, out error) || !IsSafeForInAppConnection(profile, out error)) return false;
		if (managementPort is <= 0 or > 65535)
		{
			error = "OpenVPN management port is invalid.";
			return false;
		}
		if (string.IsNullOrWhiteSpace(managementPasswordPath) || string.IsNullOrWhiteSpace(managementPassword) || managementPassword.Contains('"') || managementPassword.Contains('\r') || managementPassword.Contains('\n'))
		{
			error = "OpenVPN management access could not be protected for this session.";
			return false;
		}

		StringBuilder prepared = new StringBuilder(profile.Length + 96);
		bool hasAuthUserPass = false;
		foreach (string rawLine in profile.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
		{
			string line = rawLine.TrimEnd();
			string trimmed = line.Trim();
			string[] parts = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length > 0 && parts[0].Equals("auth-user-pass", StringComparison.OrdinalIgnoreCase))
			{
				hasAuthUserPass = true;
				if (parts.Length == 1)
				{
					int separator = credential.IndexOf(':', StringComparison.Ordinal);
					if (separator <= 0 || separator == credential.Length - 1 || credential.IndexOfAny(new[] { '\r', '\n' }) >= 0)
					{
						error = "This OpenVPN profile requests a username and password; add credentials to its openvpn:// link before connecting.";
						return false;
					}
					authContents = credential.Substring(0, separator) + Environment.NewLine + credential.Substring(separator + 1) + Environment.NewLine;
					prepared.Append("auth-user-pass \"").Append(authFilePath.Replace("\"", string.Empty, StringComparison.Ordinal)).AppendLine("\"");
					continue;
				}
				string credentialPath = parts[1].Trim('"');
				if (!Path.IsPathRooted(credentialPath) || !File.Exists(credentialPath))
				{
					error = "OpenVPN profile references a relative or missing auth-user-pass file; import a self-contained profile or use an absolute credentials file path.";
					return false;
				}
			}
			if (IsFileDirective(parts, out string filePath) && !Path.IsPathRooted(filePath) && !File.Exists(filePath))
			{
				error = "OpenVPN profile references a relative certificate or key file; import a profile with inline certificates or absolute file paths.";
				return false;
			}
			prepared.AppendLine(line);
		}
		if (hasAuthUserPass && authContents.Length > 0 && string.IsNullOrWhiteSpace(authFilePath))
		{
			error = "OpenVPN credentials could not be stored for this session.";
			return false;
		}
		prepared.Append("management 127.0.0.1 ").Append(managementPort.ToString(CultureInfo.InvariantCulture)).Append(" \"").Append(managementPasswordPath.Replace("\"", string.Empty, StringComparison.Ordinal)).AppendLine("\"");
		runtimeProfile = prepared.ToString();
		error = string.Empty;
		return true;
	}

	private static bool IsFileDirective(string[] parts, out string path)
	{
		path = string.Empty;
		if (parts.Length < 2) return false;
		if (!new[] { "ca", "cert", "key", "pkcs12", "tls-auth", "tls-crypt", "tls-crypt-v2", "crl-verify" }.Contains(parts[0], StringComparer.OrdinalIgnoreCase)) return false;
		path = parts[1].Trim('"');
		return path.Length > 0 && !path.StartsWith("<", StringComparison.Ordinal);
	}
}
