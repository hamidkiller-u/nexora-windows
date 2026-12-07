using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nexora.Core.Models;

namespace Nexora.Core.Parsing;

public sealed record ExtractedConfigs(IReadOnlyList<string> Links, IReadOnlyList<string> Rejected);

public static class ConfigTextExtractor
{
	private const string SchemeSeparator = ":" + "/" + "/";

	private static readonly string[] Schemes = { "vless", "vmess", "trojan", "ssr", "ss", "hysteria2", "hysteria", "hy2", "tuic", "wireguard", "wg", "openvpn", "ovpn", "dnstt", "openconnect", "ssh", "cisco", "anyconnect", "ikev2", "ipsec", "v2ray", "sstp" };

	private static readonly Regex LinkPattern = new Regex("(?:" + string.Join("|", Schemes) + ")" + Regex.Escape(SchemeSeparator) + "[^\\s\"'<>]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static ExtractedConfigs Extract(string? text)
	{
		List<string> links = new List<string>();
		List<string> rejected = new List<string>();
		if (string.IsNullOrWhiteSpace(text))
		{
			return new ExtractedConfigs(links, rejected);
		}
		string body = text;
		if (Base64Text.LooksLikeBase64(body) && Base64Text.TryDecodeUtf8(body, out string decoded))
		{
			body = decoded;
		}
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		if (OpenVpnProfileParser.LooksLikeProfile(body))
		{
			if (OpenVpnProfileParser.TryParse(body, out VpnServer? openVpn, out string openVpnError))
			{
				string link = ShareLinkBuilder.Build(openVpn!);
				if (link.Length > 0) links.Add(link);
				else rejected.Add("OpenVPN profile could not be represented as a Nexora import link.");
			}
			else rejected.Add(openVpnError);
			return new ExtractedConfigs(links, rejected);
		}
		if (WireGuardConf.TryBuildLink(body, out string wireGuardLink))
		{
			if (ShareLinkParser.TryParse(wireGuardLink, out VpnServer? _, out string wireGuardError))
			{
				links.Add(wireGuardLink);
			}
			else
			{
				rejected.Add(wireGuardError);
			}
			return new ExtractedConfigs(links, rejected);
		}
		if (LooksStructured(body))
		{
			AppendStructured(body, links, rejected);
			if (links.Count > 0)
			{
				return new ExtractedConfigs(links, rejected);
			}
			links.Clear();
		}
		foreach (Match match in LinkPattern.Matches(body))
		{
			string candidate = match.Value.Trim().TrimEnd(',', ';');
			if (candidate.Length == 0)
			{
				continue;
			}
			if (!ShareLinkParser.TryParse(candidate, out VpnServer? _, out string error))
			{
				rejected.Add(error);
				continue;
			}
			if (seen.Add(candidate))
			{
				links.Add(candidate);
			}
		}
		if (links.Count == 0 && rejected.Count == 0 && body.Contains(SchemeSeparator, StringComparison.Ordinal))
		{
			foreach (string line in body.Split(new char[2] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string trimmed = line.Trim();
				if (trimmed.Length == 0 || trimmed.StartsWith('#') || !trimmed.Contains(SchemeSeparator, StringComparison.Ordinal))
				{
					continue;
				}
				if (!ShareLinkParser.TryParse(trimmed, out VpnServer? _, out string error))
				{
					rejected.Add(error);
					continue;
				}
				if (seen.Add(trimmed))
				{
					links.Add(trimmed);
				}
			}
		}
		return new ExtractedConfigs(links, rejected);
	}

	private static bool LooksStructured(string body)
	{
		string trimmed = body.TrimStart();
		if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
		{
			return true;
		}
		return body.Contains("proxies:", StringComparison.OrdinalIgnoreCase);
	}

	private static void AppendStructured(string body, List<string> links, List<string> rejected)
	{
		if (TryJson(body, links, rejected))
		{
			return;
		}
		ReadClash(body, links, rejected);
	}

	private static bool TryJson(string body, List<string> links, List<string> rejected)
	{
		JsonDocument document;
		try
		{
			document = JsonDocument.Parse(body, new JsonDocumentOptions
			{
				AllowTrailingCommas = true,
				CommentHandling = JsonCommentHandling.Skip,
				MaxDepth = 64
			});
		}
		catch (JsonException)
		{
			return false;
		}
		using (document)
		{
			WalkJson(document.RootElement, links, rejected, 0);
		}
		return true;
	}

	private static void WalkJson(JsonElement element, List<string> links, List<string> rejected, int depth)
	{
		if (depth > 12)
		{
			return;
		}
		if (element.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item in element.EnumerateArray())
			{
				WalkJson(item, links, rejected, depth + 1);
			}
			return;
		}
		if (element.ValueKind != JsonValueKind.Object)
		{
			return;
		}
		if (TryAddFields(ReadJsonFields(element), links, rejected))
		{
			return;
		}
		foreach (JsonProperty property in element.EnumerateObject())
		{
			if (property.Value.ValueKind == JsonValueKind.Object || property.Value.ValueKind == JsonValueKind.Array)
			{
				WalkJson(property.Value, links, rejected, depth + 1);
			}
		}
	}

	private static Dictionary<string, string> ReadJsonFields(JsonElement element) => StructuredConfigReader.Fields(element);

    private static void ReadClash(string body, List<string> links, List<string> rejected)
    {
        try
        {
            using JsonDocument document = StructuredConfigReader.ReadYaml(body);
            WalkJson(document.RootElement, links, rejected, 0);
        }
        catch (Exception e) when (e is YamlDotNet.Core.YamlException or FormatException or JsonException)
        {
            rejected.Add("The YAML configuration could not be read.");
        }
    }

	private static string Unquote(string value)
	{
		string text = value.Trim();
		if (text.Length >= 2 && ((text[0] == '"' && text[text.Length - 1] == '"') || (text[0] == '\'' && text[text.Length - 1] == '\'')))
		{
			text = text.Substring(1, text.Length - 2);
		}
		int comment = text.IndexOf(" #", StringComparison.Ordinal);
		if (comment > 0)
		{
			text = text.Substring(0, comment).Trim();
		}
		return text;
	}

	private static bool TryAddFields(IReadOnlyDictionary<string, string> fields, List<string> links, List<string> rejected)
	{
		string type = FirstField(fields, "type", "protocol");
		string host = FirstField(fields, "server", "address", "add");
		string portText = FirstField(fields, "server-port", "server_port", "port");
		if (type.Length == 0 || host.Length == 0 || !int.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int port) || port < 1 || port > 65535)
		{
			return false;
		}
		string name = FirstField(fields, "name", "tag", "ps", "remarks", "remark");
		string link = ComposeLink(type, name, host, port, fields);
		if (link.Length == 0)
		{
			rejected.Add($"The {type} entry '{name}' carries no usable credential.");
			return false;
		}
		if (!ShareLinkParser.TryParse(link, out VpnServer? _, out string error))
		{
			rejected.Add(error);
			return false;
		}
		foreach (string existing in links)
		{
			if (string.Equals(existing, link, StringComparison.Ordinal))
			{
				return true;
			}
		}
		links.Add(link);
		return true;
	}

	private static string ComposeLink(string type, string name, string host, int port, IReadOnlyDictionary<string, string> fields)
	{
		string key = NormalizeType(type);
		if (key == "ss")
		{
			string password = FirstField(fields, "password");
			if (password.Length == 0)
			{
				return string.Empty;
			}
			string method = Or(FirstField(fields, "cipher", "method"), "aes-256-gcm");
			string userInfo = Convert.ToBase64String(Encoding.UTF8.GetBytes(method + ":" + password));
			return "ss://" + userInfo + "@" + FormatHost(host) + ":" + port.ToString(CultureInfo.InvariantCulture) + Suffix(name, Query(fields));
		}
		if (key == "vmess")
		{
			string uuid = FirstField(fields, "uuid", "id", "password");
			if (uuid.Length == 0)
			{
				return string.Empty;
			}
			Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal)
			{
				["v"] = "2",
				["ps"] = name,
				["add"] = host,
				["port"] = port.ToString(CultureInfo.InvariantCulture),
				["id"] = uuid,
				["aid"] = Or(FirstField(fields, "alterId", "alter-id"), "0"),
				["scy"] = Or(FirstField(fields, "scy", "cipher"), "auto"),
				["net"] = Or(FirstField(fields, "network", "net"), "tcp"),
				["type"] = Or(FirstField(fields, "headerType", "header-type"), "none"),
				["host"] = FirstField(fields, "ws-host", "host-header"),
				["path"] = FirstField(fields, "path", "ws-path"),
				["tls"] = FirstField(fields, "tls").Equals("true", StringComparison.OrdinalIgnoreCase) ? "tls" : FirstField(fields, "tls"),
				["sni"] = FirstField(fields, "sni", "servername", "server-name"),
				["alpn"] = FirstField(fields, "alpn"),
				["fp"] = FirstField(fields, "fp", "client-fingerprint")
			};
			return "vmess://" + Convert.ToBase64String(Encoding.UTF8.GetBytes(MinimalJson(map)));
		}
		if (key == "tuic")
		{
			string uuid = FirstField(fields, "uuid", "id");
			string password = FirstField(fields, "password", "auth");
			if (uuid.Length == 0 || password.Length == 0)
			{
				return string.Empty;
			}
			return "tuic://" + Uri.EscapeDataString(uuid) + ":" + Uri.EscapeDataString(password) + "@" + FormatHost(host) + ":" + port.ToString(CultureInfo.InvariantCulture) + Suffix(name, Query(fields));
		}
		string scheme;
		switch (key)
		{
		case "vless":
			scheme = "vless";
			break;
		case "trojan":
			scheme = "trojan";
			break;
		case "hysteria2":
			scheme = "hysteria2";
			break;
		default:
			return string.Empty;
		}
		string credential = Or(FirstField(fields, "uuid"), Or(FirstField(fields, "password"), FirstField(fields, "auth")));
		if (credential.Length == 0)
		{
			return string.Empty;
		}
		return scheme + "://" + Uri.EscapeDataString(credential) + "@" + FormatHost(host) + ":" + port.ToString(CultureInfo.InvariantCulture) + Suffix(name, V2Query(fields));
	}

	/// <summary>
	/// Translates Clash/HAPP transport naming (network, tls, servername) into the v2ray style
	/// query that share links and the clients reading them expect (type, security, sni, ...).
	/// </summary>
	private static string V2Query(IReadOnlyDictionary<string, string> fields)
	{
		List<string> parts = new List<string>();
		string plain = Query(fields);
		if (plain.Length > 0)
		{
			parts.Add(plain);
		}
		parts.Add("type=" + Uri.EscapeDataString(Or(FirstField(fields, "network", "net"), "tcp")));
		string tls = FirstField(fields, "tls");
		if (tls.Equals("true", StringComparison.OrdinalIgnoreCase) || tls.Equals("tls", StringComparison.OrdinalIgnoreCase))
		{
			parts.Add("security=tls");
		}
		else if (tls.Equals("reality", StringComparison.OrdinalIgnoreCase))
		{
			parts.Add("security=reality");
		}
		else
		{
			parts.Add("security=none");
		}
		AddIfPresent(parts, "sni", FirstField(fields, "sni", "servername", "server-name"));
		AddIfPresent(parts, "path", FirstField(fields, "path", "ws-path"));
		AddIfPresent(parts, "host", FirstField(fields, "ws-host", "host-header"));
		AddIfPresent(parts, "fp", FirstField(fields, "fp", "client-fingerprint"));
		AddIfPresent(parts, "alpn", FirstField(fields, "alpn"));
		return string.Join("&", parts);
	}

	private static void AddIfPresent(List<string> parts, string key, string value)
	{
		if (!string.IsNullOrWhiteSpace(value))
		{
			parts.Add(key + "=" + Uri.EscapeDataString(value));
		}
	}

	private static string MinimalJson(IReadOnlyDictionary<string, string> values)
	{
		return JsonSerializer.Serialize(values);
	}

	private static readonly HashSet<string> FieldKeys = new HashSet<string>(StringComparer.Ordinal)
	{
		"type", "protocol", "name", "tag", "ps", "remarks", "remark", "server", "address", "add", "port",
		"server-port", "server_port", "uuid", "id", "password", "auth", "cipher", "method", "alterId",
		"alter-id", "scy", "encryption", "network", "net", "headerType", "header-type", "ws-host",
		"host-header", "ws-path", "path", "tls", "sni", "servername", "server-name", "alpn", "fp",
		"client-fingerprint"
	};

	private static string Query(IReadOnlyDictionary<string, string> fields)
	{
		List<string> parts = new List<string>();
		foreach (KeyValuePair<string, string> field in fields)
		{
			if (FieldKeys.Contains(field.Key) || string.IsNullOrWhiteSpace(field.Value))
			{
				continue;
			}
			parts.Add(Uri.EscapeDataString(field.Key) + "=" + Uri.EscapeDataString(field.Value));
		}
		parts.Sort(StringComparer.Ordinal);
		return string.Join("&", parts);
	}

	private static string Suffix(string name, string query)
	{
		string text = query.Length == 0 ? string.Empty : "?" + query;
		if (!string.IsNullOrWhiteSpace(name))
		{
			text += "#" + Uri.EscapeDataString(name);
		}
		return text;
	}

	private static string FormatHost(string host)
	{
		if (!host.Contains(':', StringComparison.Ordinal) || host.StartsWith('['))
		{
			return host;
		}
		return "[" + host + "]";
	}

	private static string NormalizeType(string type)
	{
		return (type ?? string.Empty).Trim().ToLowerInvariant() switch
		{
			"shadowsocks" => "ss",
			"ss" => "ss",
			"vmess" => "vmess",
			"vless" => "vless",
			"trojan" => "trojan",
			"hysteria2" => "hysteria2",
			"hy2" => "hysteria2",
			"hysteria" => "unknown",
			"tuic" => "tuic",
			_ => "unknown"
		};
	}

	private static string FirstField(IReadOnlyDictionary<string, string> fields, params string[] names)
	{
		foreach (string name in names)
		{
			if (fields.TryGetValue(name, out string value) && !string.IsNullOrWhiteSpace(value))
			{
				return value.Trim();
			}
		}
		return string.Empty;
	}

	private static string Or(string value, string fallback)
	{
		return string.IsNullOrWhiteSpace(value) ? fallback : value;
	}
}
