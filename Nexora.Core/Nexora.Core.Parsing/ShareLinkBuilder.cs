using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Nexora.Core.Models;

namespace Nexora.Core.Parsing;

public static class ShareLinkBuilder
{
	public static string Build(VpnServer server)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		return server.Protocol switch
		{
			VpnProtocol.VLess => BuildUserInfoStyle("vless", server), 
			VpnProtocol.Trojan => BuildUserInfoStyle("trojan", server), 
			VpnProtocol.VMess => BuildVMess(server), 
			VpnProtocol.Shadowsocks => BuildShadowsocks(server), 
			VpnProtocol.Hysteria2 => BuildUserInfoStyle("hysteria2", server), 
			VpnProtocol.Tuic => BuildUserInfoStyle("tuic", server), 
			VpnProtocol.WireGuard => BuildWireGuard(server),
			VpnProtocol.V2Ray => BuildUserInfoStyle("v2ray", server),
			VpnProtocol.OpenVPN => BuildOpenVpnLink(server),
			VpnProtocol.IKEv2 => BuildUserInfoStyle("ikev2", server),
			VpnProtocol.SSTP => BuildUserInfoStyle("sstp", server),
			VpnProtocol.SSH => BuildUserInfoStyle("ssh", server),
			VpnProtocol.Cisco => BuildUserInfoStyle("cisco", server), 
			VpnProtocol.Dnstt => BuildDnstt(server),
			_ => string.Empty, 
		};
	}

	private static string BuildOpenVpnLink(VpnServer server)
	{
		if (!server.Transport.TryGetValue("profile", out string? profile) || string.IsNullOrWhiteSpace(profile)) return BuildUserInfoStyle("openvpn", server);
		StringBuilder builder = new StringBuilder("openvpn://");
		if (!string.IsNullOrWhiteSpace(server.Credential)) builder.Append(Uri.EscapeDataString(server.Credential)).Append('@');
		builder.Append(FormatHost(server.Host)).Append(':').Append(server.Port.ToString(CultureInfo.InvariantCulture));
		string query = BuildQuery(server.Transport);
		if (query.Length > 0) builder.Append('?').Append(query);
		AppendLabel(builder, server.Name);
		return builder.ToString();
	}

	public static bool CanBuild(VpnServer server)
	{
		if (server == null)
		{
			return false;
		}
		switch (server.Protocol)
		{
		case VpnProtocol.VLess:
		case VpnProtocol.VMess:
		case VpnProtocol.Trojan:
		case VpnProtocol.Shadowsocks:
		case VpnProtocol.Hysteria2:
		case VpnProtocol.Tuic:
		case VpnProtocol.V2Ray:
		case VpnProtocol.OpenVPN:
		case VpnProtocol.IKEv2:
		case VpnProtocol.SSTP:
		case VpnProtocol.SSH:
		case VpnProtocol.Cisco:
			return true;
		case VpnProtocol.Dnstt:
			return !string.IsNullOrWhiteSpace(server.Host) && !string.IsNullOrWhiteSpace(Option(server, "pubkey", string.Empty));
		case VpnProtocol.WireGuard:
			return !string.IsNullOrWhiteSpace(Option(server, "public_key", string.Empty)) && !string.IsNullOrWhiteSpace(server.Credential);
		default:
			return false;
		}
	}

	private static string BuildDnstt(VpnServer server)
	{
		if (string.IsNullOrWhiteSpace(server.Host) || string.IsNullOrWhiteSpace(Option(server, "pubkey", string.Empty))) return string.Empty;
		StringBuilder builder = new StringBuilder("dnstt://");
		builder.Append(FormatHost(server.Host));
		string query = BuildQuery(server.Transport);
		if (query.Length > 0) builder.Append('?').Append(query);
		AppendLabel(builder, server.Name);
		return builder.ToString();
	}

	private static string BuildWireGuard(VpnServer server)
	{
		string publicKey = Option(server, "public_key", string.Empty);
		string privateKey = (string.IsNullOrWhiteSpace(server.Credential) ? Option(server, "private_key", string.Empty) : server.Credential);
		if (string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(privateKey))
		{
			return string.Empty;
		}
		List<string> parts = new List<string>();
		parts.Add("publickey=" + Uri.EscapeDataString(publicKey));
		parts.Add("privatekey=" + Uri.EscapeDataString(privateKey));
		parts.Add("address=" + Uri.EscapeDataString(Option(server, "address", "10.0.0.2/32")));
		parts.Add("allowedips=" + Uri.EscapeDataString(Option(server, "allowed_ips", "0.0.0.0/0,::/0")));
		string[] passthrough = new string[] { "mtu", "reserved", "preshared_key", "persistent_keepalive_interval", "dns", "local_key", "listen_port" };
		foreach (string key in passthrough)
		{
			string value = Option(server, key, string.Empty);
			if (!string.IsNullOrWhiteSpace(value))
			{
				parts.Add(Uri.EscapeDataString(key) + "=" + Uri.EscapeDataString(value));
			}
		}
		parts.Sort(StringComparer.Ordinal);
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("wireguard://").Append(Uri.EscapeDataString(privateKey)).Append('@');
		stringBuilder.Append(FormatHost(server.Host)).Append(':');
		stringBuilder.Append(server.Port.ToString(CultureInfo.InvariantCulture));
		stringBuilder.Append('?').Append(string.Join("&", parts));
		AppendLabel(stringBuilder, server.Name);
		return stringBuilder.ToString();
	}

	private static string BuildUserInfoStyle(string scheme, VpnServer server)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(scheme).Append("://");
		stringBuilder.Append(Uri.EscapeDataString(server.Credential));
		stringBuilder.Append('@');
		stringBuilder.Append(FormatHost(server.Host));
		stringBuilder.Append(':');
		stringBuilder.Append(server.Port.ToString(CultureInfo.InvariantCulture));
		string text = BuildQuery(server.Transport);
		if (text.Length > 0)
		{
			stringBuilder.Append('?').Append(text);
		}
		AppendLabel(stringBuilder, server.Name);
		return stringBuilder.ToString();
	}

	private static string BuildVMess(VpnServer server)
	{
		JsonObject jsonObject = new JsonObject();
		jsonObject["v"] = "2";
		jsonObject["ps"] = server.Name;
		jsonObject["add"] = server.Host;
		jsonObject["port"] = server.Port.ToString(CultureInfo.InvariantCulture);
		jsonObject["id"] = server.Credential;
		jsonObject["aid"] = Option(server, "alterId", "0");
		jsonObject["scy"] = Option(server, "encryption", "auto");
		jsonObject["net"] = Option(server, "type", "tcp");
		jsonObject["type"] = Option(server, "headerType", "none");
		jsonObject["host"] = Option(server, "host", string.Empty);
		jsonObject["path"] = Option(server, "path", string.Empty);
		JsonObject jsonObject2 = jsonObject;
		string text = Option(server, "security", string.Empty);
		bool flag = ((text == "none" || (text != null && text.Length == 0)) ? true : false);
		jsonObject2["tls"] = (flag ? string.Empty : Option(server, "security", string.Empty));
		jsonObject["sni"] = Option(server, "sni", string.Empty);
		jsonObject["alpn"] = Option(server, "alpn", string.Empty);
		jsonObject["fp"] = Option(server, "fp", string.Empty);
		string s = jsonObject.ToJsonString();
		return "vmess://" + Convert.ToBase64String(Encoding.UTF8.GetBytes(s));
	}

	private static string BuildShadowsocks(VpnServer server)
	{
		string text = Option(server, "method", "aes-256-gcm");
		string value = Convert.ToBase64String(Encoding.UTF8.GetBytes(text + ":" + server.Credential));
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("ss://").Append(value).Append('@');
		stringBuilder.Append(FormatHost(server.Host)).Append(':');
		stringBuilder.Append(server.Port.ToString(CultureInfo.InvariantCulture));
		string text2 = BuildQuery(server.Transport, "method");
		if (text2.Length > 0)
		{
			stringBuilder.Append('?').Append(text2);
		}
		AppendLabel(stringBuilder, server.Name);
		return stringBuilder.ToString();
	}

	private static string BuildQuery(IReadOnlyDictionary<string, string> transport, string? skip = null)
	{
		List<string> list = new List<string>();
		foreach (KeyValuePair<string, string> item in transport)
		{
			if (!string.IsNullOrWhiteSpace(item.Value) && (skip == null || !string.Equals(item.Key, skip, StringComparison.OrdinalIgnoreCase)))
			{
				list.Add(Uri.EscapeDataString(item.Key) + "=" + Uri.EscapeDataString(item.Value));
			}
		}
		list.Sort(StringComparer.Ordinal);
		return string.Join("&", list);
	}

	private static void AppendLabel(StringBuilder builder, string name)
	{
		if (!string.IsNullOrWhiteSpace(name))
		{
			builder.Append('#').Append(Uri.EscapeDataString(name));
		}
	}

	private static string FormatHost(string host)
	{
		if (!host.Contains(':', StringComparison.Ordinal) || host.StartsWith('['))
		{
			return host;
		}
		return "[" + host + "]";
	}

	private static string Option(VpnServer server, string key, string fallback)
	{
		if (!server.Transport.TryGetValue(key, out string value) || string.IsNullOrWhiteSpace(value))
		{
			return fallback;
		}
		return value;
	}
}
