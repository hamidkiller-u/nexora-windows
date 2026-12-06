using System;
using System.Collections.Generic;
using System.Linq;
using Nexora.Core.Models;

namespace Nexora.Core.Vpn;

/// <summary>Validated client-side settings for a DNSTT TCP bridge.</summary>
public sealed record DnsttTunnelOptions(
	string Domain,
	string PublicKey,
	string ResolverUrl,
	string Service,
	string Username,
	string Password,
	string KeyFilePath,
	string SocksUsername,
	string SocksPassword)
{
	public static bool TryRead(VpnServer server, out DnsttTunnelOptions? settings, out string error)
	{
		ArgumentNullException.ThrowIfNull(server);
		settings = null;
		error = string.Empty;
		if (server.Protocol != VpnProtocol.Dnstt || Uri.CheckHostName(server.Host) != UriHostNameType.Dns)
		{
			error = "DNSTT needs a delegated DNS tunnel domain.";
			return false;
		}

		string publicKey = Get(server.Transport, "pubkey", "public_key", "server_key", "key").Trim();
		if (publicKey.Length != 64 || publicKey.Any(character => !Uri.IsHexDigit(character)))
		{
			error = "DNSTT needs a 64-character hexadecimal server public key.";
			return false;
		}

		string resolver = Get(server.Transport, "resolver", "doh", "dns");
		if (string.IsNullOrWhiteSpace(resolver)) resolver = "https://cloudflare-dns.com/dns-query";
		if (!Uri.TryCreate(resolver, UriKind.Absolute, out Uri? resolverUri) || resolverUri.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(resolverUri.Host))
		{
			error = "DNSTT needs a valid DNS-over-HTTPS resolver URL.";
			return false;
		}

		string service = Get(server.Transport, "service", "upstream");
		service = service.Equals("socks", StringComparison.OrdinalIgnoreCase) || service.Equals("socks5", StringComparison.OrdinalIgnoreCase) ? "socks5" : service.Length == 0 || service.Equals("ssh", StringComparison.OrdinalIgnoreCase) ? "ssh" : string.Empty;
		if (service.Length == 0)
		{
			error = "DNSTT service must be SSH or SOCKS5.";
			return false;
		}

		string username = Get(server.Transport, "ssh_user", "ssh_username");
		string password = Get(server.Transport, "ssh_password", "ssh_pass");
		string keyFile = Get(server.Transport, "ssh_key_file", "identity");
		string socksUsername = Get(server.Transport, "socks_user", "socks_username");
		string socksPassword = Get(server.Transport, "socks_password", "socks_pass");
		if (service == "ssh" && (username.Length == 0 || (password.Length == 0 && keyFile.Length == 0)))
		{
			error = "The DNSTT tunnel reaches an SSH service; provide its username and password or a local private-key file path.";
			return false;
		}

		settings = new DnsttTunnelOptions(server.Host, publicKey, resolver, service, username, password, keyFile, socksUsername, socksPassword);
		return true;
	}

	public VpnServer CreateUpstreamServer(VpnServer original, int localPort, string? privateKey = null)
	{
		Dictionary<string, string> transport = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (KeyValuePair<string, string> pair in original.Transport) transport[pair.Key] = pair.Value;
		if (Service == "ssh")
		{
			transport["user"] = Username;
			if (Password.Length > 0) transport["password"] = Password;
			if (!string.IsNullOrWhiteSpace(privateKey)) transport["private_key"] = privateKey;
			return original with { Host = "127.0.0.1", Port = localPort, Protocol = VpnProtocol.SSH, Credential = string.Empty, Transport = transport };
		}
		if (SocksUsername.Length > 0) transport["username"] = SocksUsername;
		if (SocksPassword.Length > 0) transport["password"] = SocksPassword;
		return original with { Host = "127.0.0.1", Port = localPort, Protocol = VpnProtocol.Socks5, Credential = string.Empty, Transport = transport };
	}

	private static string Get(IReadOnlyDictionary<string, string> values, params string[] keys)
	{
		foreach (string key in keys)
		{
			if (values.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)) return value.Trim();
		}
		return string.Empty;
	}
}
