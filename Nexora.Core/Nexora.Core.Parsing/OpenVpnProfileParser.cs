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
    public static bool TrySetRemote(string profile, string host, int port, out string updated, out string error)
    {
        updated = profile;
        error = "Enter a valid server IP address or hostname and a port from 1 to 65535.";
        host = host.Trim().Trim('[', ']');
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown || port is < 1 or > 65535) return false;
        var lines = profile.Replace("\r\n", "\n").Split('\n');
        string? inline = null;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (inline != null) { if (line == "</" + inline + ">") inline = null; continue; }
            if (line.StartsWith('<') && line != "<connection>" && !line.StartsWith("</")) { inline = line.Trim('<', '>'); continue; }
            var match = System.Text.RegularExpressions.Regex.Match(line, @"^remote\s+(?:""[^""]+""|\S+)(?:\s+\d+)?(?<rest>(?:\s+.*)?)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!match.Success) continue;
            lines[i] = "remote " + host + " " + port.ToString(CultureInfo.InvariantCulture) + match.Groups["rest"].Value;
            updated = string.Join(profile.Contains("\r\n") ? "\r\n" : "\n", lines);
            return TryParse(updated, out _, out error);
        }
        error = "The OpenVPN profile needs a remote server line.";
        return false;
    }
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
        string? remoteProto = null, inlineBlock = null;
		bool client = false, tun = false;
		Dictionary<string, string> transport = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		transport["profile"] = profile.Trim();
		foreach (string rawLine in profile.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
		{
			string line = rawLine.Trim();
			if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';')) continue;
			if (inlineBlock != null) { if (line.Equals("</" + inlineBlock + ">", StringComparison.OrdinalIgnoreCase)) inlineBlock = null; continue; }
            if (line.StartsWith('<') && !line.Equals("<connection>", StringComparison.OrdinalIgnoreCase) && !line.StartsWith("</")) { inlineBlock = line.Trim('<', '>'); continue; }
			string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 0) continue;
			if (parts[0].Equals("client", StringComparison.OrdinalIgnoreCase)) client = true;
			else if (parts[0].Equals("dev", StringComparison.OrdinalIgnoreCase)) tun |= parts.Length > 1 && parts[1].StartsWith("tun", StringComparison.OrdinalIgnoreCase);
			else if (parts[0].Equals("proto", StringComparison.OrdinalIgnoreCase) && parts.Length > 1) proto = parts[1];
			else if (parts[0].Equals("remote", StringComparison.OrdinalIgnoreCase) && parts.Length > 1 && host.Length == 0)
			{
				host = parts[1].Trim('[', ']');
				if (parts.Length > 2 && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int parsedPort) && parsedPort is > 0 and <= 65535) port = parsedPort;
                if (parts.Length > 3 && !parts[3].StartsWith('#') && !parts[3].StartsWith(';')) remoteProto = parts[3];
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
		transport["proto"] = remoteProto ?? proto;
		server = new VpnServer
		{
			Id = "openvpn-" + host + "-" + port.ToString(CultureInfo.InvariantCulture),
			Name = "OpenVPN",
			Host = host,
			Port = port,
			Protocol = VpnProtocol.OpenVPN,
			Transport = transport,
			Source = ServerSource.Manual
		};
		return true;
	}

    // Imported profiles are untrusted and the core may run elevated. Only reviewed
    // client options are permitted; new OpenVPN options must not silently become executable.
    private static readonly HashSet<string> SafeDirectives = new(StringComparer.Ordinal) {
        "client", "tls-client", "dev", "dev-type", "dev-node", "proto", "remote", "port", "rport", "lport",
        "remote-random", "remote-random-hostname", "resolv-retry", "connect-retry", "connect-retry-max",
        "connect-timeout", "server-poll-timeout", "nobind", "persist-key", "persist-tun", "float",
        "pull", "pull-filter", "route", "route-ipv6", "route-gateway", "route-metric", "route-delay",
        "route-nopull", "redirect-gateway", "redirect-private", "dhcp-option", "block-outside-dns",
        "ifconfig", "ifconfig-ipv6", "ifconfig-noexec", "topology", "tun-mtu", "tun-mtu-extra", "link-mtu",
        "mssfix", "fragment", "mtu-disc", "sndbuf", "rcvbuf", "tcp-nodelay", "socket-flags",
        "keepalive", "ping", "ping-restart", "ping-exit", "ping-timer-rem", "inactive", "explicit-exit-notify",
        "cipher", "data-ciphers", "data-ciphers-fallback", "auth", "auth-nocache", "auth-retry", "auth-user-pass",
        "ca", "cert", "key", "pkcs12", "extra-certs", "tls-auth", "tls-crypt", "tls-crypt-v2", "key-direction",
        "remote-cert-tls", "remote-cert-ku", "remote-cert-eku", "verify-x509-name", "peer-fingerprint",
        "tls-version-min", "tls-version-max", "tls-cipher", "tls-ciphersuites", "tls-cert-profile", "crl-verify",
        "reneg-sec", "reneg-bytes", "reneg-pkts", "hand-window", "tran-window", "tls-timeout", "keysize",
        "compress", "comp-lzo", "allow-compression", "verb", "mute", "mute-replay-warnings",
        "fast-io", "passtos", "auth-token", "http-proxy", "http-proxy-option", "http-proxy-retry",
        "socks-proxy", "socks-proxy-retry", "push-peer-info", "disable-dco", "allow-pull-fqdn"
    };
    private static readonly HashSet<string> InlineData = new(StringComparer.Ordinal) {
        "ca", "cert", "key", "pkcs12", "extra-certs", "tls-auth", "tls-crypt", "tls-crypt-v2"
    };

    public static bool IsSafeForInAppConnection(string profile, out string error)
    {
        error = "OpenVPN profile contains an unsafe, unsupported or malformed option.";
        if (string.IsNullOrWhiteSpace(profile) || profile.Length > 1_048_576 || profile.Contains('\0')) return false;
        string? inline = null;
        bool connection = false;
        foreach (string rawLine in profile.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (inline != null) { if (line == "</" + inline + ">") inline = null; continue; }
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';')) continue;
            if (line == "<connection>") { if (connection) return false; connection = true; continue; }
            if (line == "</connection>") { if (!connection) return false; connection = false; continue; }
            if (line.StartsWith('<'))
            {
                string tag = line.Trim('<', '>');
                if (line != "<" + tag + ">" || !InlineData.Contains(tag)) return false;
                inline = tag; continue;
            }
            string directive = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[0];
            // Quoted, escaped and --prefixed option names have multiple OpenVPN
            // spellings. Requiring canonical names avoids parser disagreement.
            if (!SafeDirectives.Contains(directive)) return false;
        }
        if (inline != null || connection) return false;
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
		if (!SafeRuntimePath(authFilePath) || !SafeRuntimePath(managementPasswordPath) || string.IsNullOrWhiteSpace(managementPassword) || managementPassword.Contains('"') || managementPassword.Contains('\r') || managementPassword.Contains('\n'))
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
						error = "This OpenVPN profile requires a username and password. Edit this configuration and fill in Username and Password before connecting.";
						return false;
					}
					authContents = credential.Substring(0, separator) + Environment.NewLine + credential.Substring(separator + 1) + Environment.NewLine;
					prepared.Append("auth-user-pass \"").Append(EscapePath(authFilePath)).AppendLine("\"");
					continue;
				}
				string credentialPath = parts[1].Trim('"');
				if (!Path.IsPathRooted(credentialPath) || !File.Exists(credentialPath))
				{
					error = "OpenVPN profile references a relative or missing auth-user-pass file; import a self-contained profile or use an absolute credentials file path.";
					return false;
				}
			}
			if (IsFileDirective(parts, out string filePath) && (!Path.IsPathFullyQualified(filePath) || !File.Exists(filePath)))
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
		prepared.Append("management 127.0.0.1 ").Append(managementPort.ToString(CultureInfo.InvariantCulture)).Append(" \"").Append(EscapePath(managementPasswordPath)).AppendLine("\"");
		runtimeProfile = prepared.ToString();
		error = string.Empty;
		return true;
	}

    private static bool SafeRuntimePath(string path) => !string.IsNullOrWhiteSpace(path) &&
        Path.IsPathFullyQualified(path) && path.IndexOfAny(new[] { '\r', '\n', '\0', '"' }) < 0;
    private static string EscapePath(string path) => path.Replace("\\", "\\\\", StringComparison.Ordinal);

	private static bool IsFileDirective(string[] parts, out string path)
	{
		path = string.Empty;
		if (parts.Length < 2) return false;
		if (!new[] { "ca", "cert", "key", "pkcs12", "tls-auth", "tls-crypt", "tls-crypt-v2", "crl-verify" }.Contains(parts[0], StringComparer.OrdinalIgnoreCase)) return false;
		path = parts[1].Trim('"');
		return path.Length > 0 && !path.StartsWith("<", StringComparison.Ordinal);
	}
}
