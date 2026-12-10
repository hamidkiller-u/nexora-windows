using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Nexora.Core.Models;

namespace Nexora.Core.Parsing;

public static partial class ShareLinkParser
{
	public static bool TryParse(string? link, [NotNullWhen(true)] out VpnServer? server, out string error)
	{
		if (!TryParseCore(link, out server, out error)) return false;
		server = server with { OriginalLink = link!.Trim() };
		return true;
	}

	private static bool TryParseCore(string? link, [NotNullWhen(true)] out VpnServer? server, out string error)
	{
		server = null;
		error = string.Empty;
		if (string.IsNullOrWhiteSpace(link))
		{
			error = "Link is empty.";
			return false;
		}
		string text = link.Trim();
		if (text.StartsWith("vmess://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseVMess(text, out server, out error);
		}
		if (text.StartsWith("vless://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseUserInfoStyle(text, VpnProtocol.VLess, out server, out error);
		}
		if (text.StartsWith("trojan://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseUserInfoStyle(text, VpnProtocol.Trojan, out server, out error);
		}
		if (text.StartsWith("ss://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseShadowsocks(text, out server, out error);
		}
		if (text.StartsWith("hysteria2://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("hy2://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseUserInfoStyle(text, VpnProtocol.Hysteria2, out server, out error);
		}
		if (text.StartsWith("tuic://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseUserInfoStyle(text, VpnProtocol.Tuic, out server, out error);
		}
		if (text.StartsWith("wireguard://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("wg://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseWireGuard(text, out server, out error);
		}
		if (text.StartsWith("v2ray://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseV2Ray(text, out server, out error);
		}
		if (text.StartsWith("openvpn://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("ovpn://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseOpenVpn(text, out server, out error);
		}
		if (text.StartsWith("dnstt://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseDnstt(text, out server, out error);
		}
		if (text.StartsWith("ikev2://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("ipsec://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseUserInfoStyle(text, VpnProtocol.IKEv2, out server, out error);
		}
		if (text.StartsWith("sstp://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseUserInfoStyle(text, VpnProtocol.SSTP, out server, out error);
		}
		if (text.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseUserInfoStyle(text, VpnProtocol.SSH, out server, out error);
		}
		if (text.StartsWith("openconnect://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("cisco://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("anyconnect://", StringComparison.OrdinalIgnoreCase))
		{
			return TryParseUserInfoStyle(text, VpnProtocol.Cisco, out server, out error);
		}
		error = "Unrecognised link scheme.";
		return false;
	}

	private static bool TryParseOpenVpn(string link, [NotNullWhen(true)] out VpnServer? server, out string error)
	{
		server = null;
		if (!Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) || string.IsNullOrWhiteSpace(uri.Host))
		{
			error = "OpenVPN link is not a well-formed URI.";
			return false;
		}
		Dictionary<string, string> transport = ParseQuery(uri.Query);
		if (!transport.TryGetValue("profile", out string? profile) || profile.Length == 0)
		{
			return TryParseUserInfoStyle(link, VpnProtocol.OpenVPN, out server, out error);
		}
		if (profile.Length > 1_048_576)
		{
			error = "OpenVPN profile exceeds the 1 MiB import limit.";
			return false;
		}
		if (!OpenVpnProfileParser.TryParse(profile, out VpnServer? parsed, out error)) return false;
		string name = DecodeFragment(uri.Fragment);
		string credential = SafeUnescape(uri.UserInfo);
		Dictionary<string, string> savedTransport = new Dictionary<string, string>(parsed!.Transport, StringComparer.OrdinalIgnoreCase);
		foreach (KeyValuePair<string, string> pair in transport) savedTransport[pair.Key] = pair.Value;
		server = parsed with
		{
			Id = BuildId(VpnProtocol.OpenVPN, uri.Host, parsed.Port, name),
			Name = name.Length > 0 ? name : parsed.Name,
			Host = uri.Host,
			Port = IsUsablePort(uri.Port) ? uri.Port : parsed.Port,
			Credential = credential,
			Transport = savedTransport
		};
		error = string.Empty;
		return true;
	}

	private static bool TryParseUserInfoStyle(string link, VpnProtocol protocol, [NotNullWhen(true)] out VpnServer? server, out string error)
	{
		server = null;
		if (!Uri.TryCreate(link, UriKind.Absolute, out Uri result))
		{
			error = "Link is not a well-formed URI.";
			return false;
		}
		if (string.IsNullOrEmpty(result.UserInfo))
		{
			error = "Link carries no credential.";
			return false;
		}
		if (string.IsNullOrEmpty(result.Host))
		{
			error = "Link carries no host.";
			return false;
		}
		if (!IsUsablePort(result.Port))
		{
			error = "Link carries no usable port.";
			return false;
		}
		Dictionary<string, string> transport = ParseQuery(result.Query);
		if (protocol == VpnProtocol.Trojan) transport.TryAdd("security", "tls");
		string text = DecodeFragment(result.Fragment);
		server = new VpnServer
		{
			Id = BuildId(protocol, result.Host, result.Port, text),
			Name = (string.IsNullOrWhiteSpace(text) ? $"{result.Host}:{result.Port}" : text),
			Host = result.Host,
			Port = result.Port,
			Protocol = protocol,
			Credential = Uri.UnescapeDataString(result.UserInfo),
			Transport = transport,
			CountryCode = GuessCountryCode(text),
			Source = ServerSource.Manual
		};
		error = string.Empty;
		return true;
	}

	private static bool TryParseDnstt(string link, [NotNullWhen(true)] out VpnServer? server, out string error)
	{
		server = null;
		if (!Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) || !uri.Scheme.Equals("dnstt", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(uri.Host))
		{
			error = "DNSTT link must include its delegated tunnel domain.";
			return false;
		}
		Dictionary<string, string> transport = ParseQuery(uri.Query);
		string publicKey = FirstValue(transport, "pubkey", "public_key", "server_key", "key");
		if (string.IsNullOrWhiteSpace(publicKey))
		{
			error = "DNSTT link carries no server public key.";
			return false;
		}
		if (publicKey.Length != 64 || publicKey.Any(character => !Uri.IsHexDigit(character)))
		{
			error = "DNSTT server public key must be 64 hexadecimal characters.";
			return false;
		}
		transport["pubkey"] = publicKey.Trim();
		string resolver = FirstValue(transport, "resolver", "doh", "dns");
		if (string.IsNullOrWhiteSpace(resolver))
		{
			resolver = "https://cloudflare-dns.com/dns-query";
		}
		if (!Uri.TryCreate(resolver, UriKind.Absolute, out Uri? resolverUri) || resolverUri.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(resolverUri.Host))
		{
			error = "DNSTT requires a valid DNS-over-HTTPS resolver URL.";
			return false;
		}
		transport["resolver"] = resolver;
		string service = FirstValue(transport, "service", "upstream");
		if (string.IsNullOrWhiteSpace(service)) service = "ssh";
		if (!service.Equals("ssh", StringComparison.OrdinalIgnoreCase) && !service.Equals("socks", StringComparison.OrdinalIgnoreCase) && !service.Equals("socks5", StringComparison.OrdinalIgnoreCase))
		{
			error = "DNSTT service must be SSH or SOCKS5.";
			return false;
		}
		service = service.Equals("ssh", StringComparison.OrdinalIgnoreCase) ? "ssh" : "socks5";
		transport["service"] = service;
		string label = DecodeFragment(uri.Fragment);
		string userInfo = SafeUnescape(uri.UserInfo);
		if (service == "ssh" && userInfo.Length > 0)
		{
			int separator = userInfo.IndexOf(':', StringComparison.Ordinal);
			if (separator > 0)
			{
				transport.TryAdd("ssh_user", userInfo.Substring(0, separator));
				transport.TryAdd("ssh_password", userInfo.Substring(separator + 1));
			}
			else
			{
				transport.TryAdd("ssh_user", userInfo);
			}
		}
		server = new VpnServer
		{
			Id = BuildId(VpnProtocol.Dnstt, uri.Host, 53, label),
			Name = string.IsNullOrWhiteSpace(label) ? $"DNSTT · {uri.Host}" : label,
			Host = uri.Host,
			Port = 53,
			Protocol = VpnProtocol.Dnstt,
			Transport = transport,
			CountryCode = GuessCountryCode(label),
			Source = ServerSource.Manual
		};
		error = string.Empty;
		return true;
	}

	private static bool TryParseVMess(string link, [NotNullWhen(true)] out VpnServer? server, out string error)
	{
		server = null;
		if (!Base64Text.TryDecodeUtf8(link.Substring("vmess://".Length), out string decoded))
		{
			error = "VMess payload is not valid base64.";
			return false;
		}
		JsonElement root;
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(decoded);
			root = jsonDocument.RootElement.Clone();
		}
		catch (JsonException)
		{
			error = "VMess payload is not valid JSON.";
			return false;
		}
		if (root.ValueKind != JsonValueKind.Object)
		{
			error = "VMess payload is not a JSON object.";
			return false;
		}
		string text = ReadString(root, "add");
		string text2 = ReadString(root, "id");
		if (string.IsNullOrWhiteSpace(text))
		{
			error = "VMess payload carries no host.";
			return false;
		}
		if (string.IsNullOrWhiteSpace(text2))
		{
			error = "VMess payload carries no user id.";
			return false;
		}
		if (!TryReadPort(root, "port", out var port))
		{
			error = "VMess payload carries no usable port.";
			return false;
		}
		string text3 = ReadString(root, "ps");
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		AddIfPresent(dictionary, "type", ReadString(root, "net"));
		AddIfPresent(dictionary, "headerType", ReadString(root, "type"));
		AddIfPresent(dictionary, "host", ReadString(root, "host"));
		AddIfPresent(dictionary, "path", ReadString(root, "path"));
		AddIfPresent(dictionary, "sni", ReadString(root, "sni"));
		AddIfPresent(dictionary, "alpn", ReadString(root, "alpn"));
		AddIfPresent(dictionary, "fp", ReadString(root, "fp"));
        foreach (string key in new[] { "pcs", "pinnedPeerCertSha256", "vcn", "verifyPeerCertByName", "allowInsecure", "insecure" })
            AddIfPresent(dictionary, key, ReadString(root, key));
		AddIfPresent(dictionary, "encryption", ReadString(root, "scy"));
		AddIfPresent(dictionary, "alterId", ReadString(root, "aid"));
		string text4 = ReadString(root, "tls");
		dictionary["security"] = (string.IsNullOrWhiteSpace(text4) ? "none" : text4);
		server = new VpnServer
		{
			Id = BuildId(VpnProtocol.VMess, text, port, text3),
			Name = (string.IsNullOrWhiteSpace(text3) ? $"{text}:{port}" : text3),
			Host = text,
			Port = port,
			Protocol = VpnProtocol.VMess,
			Credential = text2,
			Transport = dictionary,
			CountryCode = GuessCountryCode(text3),
			Source = ServerSource.Manual
		};
		error = string.Empty;
		return true;
	}

	private static bool TryParseShadowsocks(string link, [NotNullWhen(true)] out VpnServer? server, out string error)
	{
		server = null;
		string text = link.Substring("ss://".Length);
		string text2 = string.Empty;
		int num = text.IndexOf('#', StringComparison.Ordinal);
		if (num >= 0)
		{
			text2 = DecodeFragment(text.Substring(num));
			text = text.Substring(0, num);
		}
		int num2 = text.IndexOf('?', StringComparison.Ordinal);
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		if (num2 >= 0)
		{
			dictionary = ParseQuery(text.Substring(num2));
			text = text.Substring(0, num2);
		}
		int num3 = text.LastIndexOf('@');
		string text5;
		if (num3 >= 0)
		{
			string text3 = text.Substring(0, num3);
			string text4 = text.Substring(num3 + 1);
			if (!Base64Text.TryDecodeUtf8(text3, out string decoded))
			{
				decoded = Uri.UnescapeDataString(text3);
			}
			text5 = decoded + "@" + text4;
		}
		else
		{
			if (!Base64Text.TryDecodeUtf8(text, out string decoded2))
			{
				error = "Shadowsocks payload is not valid base64.";
				return false;
			}
			text5 = decoded2;
		}
		int num4 = text5.LastIndexOf('@');
		if (num4 < 0)
		{
			error = "Shadowsocks payload has no host section.";
			return false;
		}
		string text6 = text5.Substring(0, num4);
		string text7 = text5.Substring(num4 + 1);
		int num5 = text7.LastIndexOf(':');
		if (num5 < 0)
		{
			error = "Shadowsocks payload has no port.";
			return false;
		}
		string text8 = text7.Substring(0, num5);
		if (!int.TryParse(text7.Substring(num5 + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) || !IsUsablePort(result))
		{
			error = "Shadowsocks payload carries no usable port.";
			return false;
		}
		if (string.IsNullOrWhiteSpace(text8))
		{
			error = "Shadowsocks payload carries no host.";
			return false;
		}
		int num6 = text6.IndexOf(':', StringComparison.Ordinal);
		if (num6 > 0)
		{
			dictionary["method"] = text6.Substring(0, num6);
			text6 = text6.Substring(num6 + 1);
		}
		if (string.IsNullOrEmpty(text6))
		{
			error = "Shadowsocks payload carries no password.";
			return false;
		}
		server = new VpnServer
		{
			Id = BuildId(VpnProtocol.Shadowsocks, text8, result, text2),
			Name = (string.IsNullOrWhiteSpace(text2) ? $"{text8}:{result}" : text2),
			Host = text8,
			Port = result,
			Protocol = VpnProtocol.Shadowsocks,
			Credential = text6,
			Transport = dictionary,
			CountryCode = GuessCountryCode(text2),
			Source = ServerSource.Manual
		};
		error = string.Empty;
		return true;
	}

	private static bool IsUsablePort(int port)
	{
		if (port > 0)
		{
			return port <= 65535;
		}
		return false;
	}

	private static Dictionary<string, string> ParseQuery(string? query)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		if (string.IsNullOrWhiteSpace(query))
		{
			return dictionary;
		}
		string[] array = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			int num = text.IndexOf('=', StringComparison.Ordinal);
			if (num > 0)
			{
				string key = Uri.UnescapeDataString(text.Substring(0, num));
				string value = Uri.UnescapeDataString(text.Substring(num + 1));
				dictionary.TryAdd(key, value);
			}
		}
		return dictionary;
	}

	private static string DecodeFragment(string? fragment)
	{
		if (string.IsNullOrWhiteSpace(fragment))
		{
			return string.Empty;
		}
		try
		{
			return Uri.UnescapeDataString(fragment.TrimStart('#')).Trim();
		}
		catch (UriFormatException)
		{
			return fragment.TrimStart('#').Trim();
		}
	}

	private static string BuildId(VpnProtocol protocol, string host, int port, string label)
	{
		string value = (string.IsNullOrWhiteSpace(label) ? string.Empty : ("-" + new string(new ReadOnlySpan<char>(label.Where(char.IsAsciiLetterOrDigit).ToArray())).ToLowerInvariant()));
		return $"{protocol.ToString().ToLowerInvariant()}-{host}-{port}{value}";
	}

	private static string GuessCountryCode(string label)
	{
		if (string.IsNullOrWhiteSpace(label))
		{
			return string.Empty;
		}
		string[] array = label.Split(new char[8] { ' ', '-', '_', '|', '[', ']', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			if (text.Length == 2 && text.All(char.IsAsciiLetterUpper))
			{
				return text;
			}
		}
		return string.Empty;
	}

	private static string ReadString(JsonElement root, string property)
	{
		if (!root.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return string.Empty;
		}
		return value.GetString() ?? string.Empty;
	}

	private static bool TryReadPort(JsonElement root, string property, out int port)
	{
		port = 0;
		if (!root.TryGetProperty(property, out var value))
		{
			return false;
		}
		switch (value.ValueKind)
		{
		case JsonValueKind.Number:
			if (value.TryGetInt32(out port))
			{
				return IsUsablePort(port);
			}
			break;
		case JsonValueKind.String:
			if (int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out port))
			{
				return IsUsablePort(port);
			}
			break;
		}
		return false;
	}

	private static void AddIfPresent(Dictionary<string, string> target, string key, string value)
	{
		if (!string.IsNullOrWhiteSpace(value))
		{
			target[key] = value;
		}
	}

	private static string FirstValue(Dictionary<string, string> transport, params string[] keys)
	{
		foreach (string key in keys)
		{
			if (transport.TryGetValue(key, out string value) && !string.IsNullOrWhiteSpace(value))
			{
				return value;
			}
		}
		return string.Empty;
	}

	private static bool TryParseWireGuard(string link, [NotNullWhen(true)] out VpnServer? server, out string error)
	{
		server = null;
		int schemeEnd = link.IndexOf("://", StringComparison.Ordinal);
		string remainder = link.Substring(schemeEnd + 3);
		string label = string.Empty;
		int fragment = remainder.IndexOf('#', StringComparison.Ordinal);
		if (fragment >= 0)
		{
			label = DecodeFragment(remainder.Substring(fragment));
			remainder = remainder.Substring(0, fragment);
		}
		string query = string.Empty;
		int queryStart = remainder.IndexOf('?', StringComparison.Ordinal);
		if (queryStart >= 0)
		{
			query = remainder.Substring(queryStart);
			remainder = remainder.Substring(0, queryStart);
		}
		Dictionary<string, string> transport = ParseQuery(query);
		string privateKey = FirstValue(transport, "privatekey", "private_key", "private-key");
		string endpoint = remainder;
		int at = remainder.LastIndexOf('@');
		if (at >= 0)
		{
			string inlineKey = SafeUnescape(remainder.Substring(0, at));
			if (string.IsNullOrWhiteSpace(privateKey))
			{
				privateKey = inlineKey;
			}
			endpoint = remainder.Substring(at + 1);
		}
		int pathStart = endpoint.IndexOf('/');
		if (pathStart >= 0)
		{
			endpoint = endpoint.Substring(0, pathStart);
		}
		if (string.IsNullOrWhiteSpace(privateKey))
		{
			error = "WireGuard link carries no private key.";
			return false;
		}
		string host;
		string portText;
		if (endpoint.StartsWith("[", StringComparison.Ordinal))
		{
			int close = endpoint.IndexOf(']');
			if (close < 0)
			{
				error = "WireGuard link carries no usable endpoint.";
				return false;
			}
			host = endpoint.Substring(1, close - 1);
			portText = (close + 1 < endpoint.Length && endpoint[close + 1] == ':') ? endpoint.Substring(close + 2) : string.Empty;
		}
		else
		{
			int colon = endpoint.LastIndexOf(':');
			if (colon <= 0)
			{
				error = "WireGuard link carries no usable endpoint.";
				return false;
			}
			host = endpoint.Substring(0, colon);
			portText = endpoint.Substring(colon + 1);
		}
		if (string.IsNullOrWhiteSpace(host) || !int.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int port) || !IsUsablePort(port))
		{
			error = "WireGuard link carries no usable endpoint.";
			return false;
		}
		string peerKey = FirstValue(transport, "publickey", "public_key", "public-key", "peer_public_key", "pubkey");
		if (string.IsNullOrWhiteSpace(peerKey))
		{
			error = "WireGuard link carries no peer public key.";
			return false;
		}
		transport["private_key"] = privateKey;
		transport["public_key"] = peerKey;
		AddIfPresent(transport, "address", FirstValue(transport, "address", "ip", "local_address"));
		AddIfPresent(transport, "allowed_ips", FirstValue(transport, "allowed_ips", "allowedips"));
		if (string.IsNullOrWhiteSpace(FirstValue(transport, "address")))
		{
			transport["address"] = "10.0.0.2/32";
		}
		if (string.IsNullOrWhiteSpace(FirstValue(transport, "allowed_ips")))
		{
			transport["allowed_ips"] = "0.0.0.0/0,::/0";
		}
		string preshared = FirstValue(transport, "presharedkey", "preshared_key", "pre_shared_key");
		if (!string.IsNullOrWhiteSpace(preshared))
		{
			transport["preshared_key"] = preshared;
		}
        AddIfPresent(transport, "persistent_keepalive_interval", FirstValue(transport, "persistentkeepalive", "keepalive", "persistent_keepalive_interval"));
        if (!WireGuardValidation.Validate(host, transport, out error)) return false;
		server = new VpnServer
		{
			Id = BuildId(VpnProtocol.WireGuard, host, port, label),
			Name = (string.IsNullOrWhiteSpace(label) ? $"{host}:{port}" : label),
			Host = host,
			Port = port,
			Protocol = VpnProtocol.WireGuard,
			Credential = privateKey,
			Transport = transport,
			CountryCode = GuessCountryCode(label),
			Source = ServerSource.Manual
		};
		error = string.Empty;
		return true;
	}

	/// <summary>
	/// Parses a bare <c>v2ray://</c> link. The transport hint decides which
	/// sing-box outbound the server maps to: <c>vmess</c> stays VMess, anything
	/// else (vless / absent) is treated as a V2Ray-style VLESS endpoint.
	/// </summary>
	private static bool TryParseV2Ray(string link, [NotNullWhen(true)] out VpnServer? server, out string error)
	{
		server = null;
		if (!Uri.TryCreate(link, UriKind.Absolute, out Uri result))
		{
			error = "Link is not a well-formed URI.";
			return false;
		}
		if (string.IsNullOrEmpty(result.Host))
		{
			error = "Link carries no host.";
			return false;
		}
		if (!IsUsablePort(result.Port))
		{
			error = "Link carries no usable port.";
			return false;
		}
		Dictionary<string, string> transport = ParseQuery(result.Query);
		string label = DecodeFragment(result.Fragment);
		string credential = string.IsNullOrEmpty(result.UserInfo) ? FirstValue(transport, "id", "uuid", "password") : Uri.UnescapeDataString(result.UserInfo);
		if (string.IsNullOrWhiteSpace(credential))
		{
			error = "Link carries no credential.";
			return false;
		}
		string kind = FirstValue(transport, "type", "protocol", "net0");
		transport["v2ray_kind"] = (kind.Equals("vmess", StringComparison.OrdinalIgnoreCase) ? "vmess" : "vless");
		server = new VpnServer
		{
			Id = BuildId(VpnProtocol.V2Ray, result.Host, result.Port, label),
			Name = (string.IsNullOrWhiteSpace(label) ? $"{result.Host}:{result.Port}" : label),
			Host = result.Host,
			Port = result.Port,
			Protocol = VpnProtocol.V2Ray,
			Credential = credential,
			Transport = transport,
			CountryCode = GuessCountryCode(label),
			Source = ServerSource.Manual
		};
		error = string.Empty;
		return true;
	}

	private static string SafeUnescape(string value)
	{
		try
		{
			return Uri.UnescapeDataString(value);
		}
		catch (UriFormatException)
		{
			return value;
		}
	}
}
