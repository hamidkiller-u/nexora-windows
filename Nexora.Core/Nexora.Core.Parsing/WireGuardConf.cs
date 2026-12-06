using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;

namespace Nexora.Core.Parsing;

/// <summary>
/// Turns a WireGuard <c>.conf</c> file ([Interface] / [Peer] sections) into the
/// <c>wireguard://</c> link shape the rest of the app understands.
/// </summary>
public static class WireGuardConf
{
	public static bool TryBuildLink(string? text, out string link)
	{
		link = string.Empty;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		Dictionary<string, string> iface = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, string> peer = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string section = string.Empty;
		string name = string.Empty;
		foreach (string rawLine in text.Split(new char[2] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
		{
			string line = rawLine.Trim();
			if (line.Length == 0)
			{
				continue;
			}
			if (line[0] == '#' || line[0] == ';')
			{
				int commentEquals = line.IndexOf('=');
				if (commentEquals > 1 && new[] { "Name", "Country", "CountryCode", "Remarks" }.Any(key => line.Substring(1, commentEquals - 1).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)))
				{
					name = line.Substring(commentEquals + 1).Trim();
				}
				continue;
			}
			if (line[0] == '[' && line[line.Length - 1] == ']')
			{
				section = line.Substring(1, line.Length - 2).Trim();
				continue;
			}
			int equals = line.IndexOf('=');
			if (equals <= 0)
			{
				continue;
			}
			string key = line.Substring(0, equals).Trim();
			string value = line.Substring(equals + 1).Trim();
			if (section.Equals("Interface", StringComparison.OrdinalIgnoreCase))
			{
				iface[key] = value;
			}
			else if (section.Equals("Peer", StringComparison.OrdinalIgnoreCase))
			{
				peer[key] = value;
			}
		}
		if (iface.Count == 0 || peer.Count == 0)
		{
			return false;
		}
		if (!iface.TryGetValue("PrivateKey", out string? privateKey) || string.IsNullOrWhiteSpace(privateKey))
		{
			return false;
		}
		if (!peer.TryGetValue("PublicKey", out string? publicKey) || string.IsNullOrWhiteSpace(publicKey))
		{
			return false;
		}
		if (!peer.TryGetValue("Endpoint", out string? endpoint) || string.IsNullOrWhiteSpace(endpoint))
		{
			return false;
		}
		if (!endpoint.Contains(':') || endpoint[endpoint.Length - 1] == ']')
		{
			endpoint += ":51820";
		}
		StringBuilder builder = new StringBuilder("wireguard://");
		builder.Append(Uri.EscapeDataString(privateKey)).Append('@').Append(endpoint).Append("/?");
		builder.Append("publickey=").Append(Uri.EscapeDataString(publicKey));
		AppendIfPresent(builder, iface, "Address", "address");
		AppendIfPresent(builder, iface, "MTU", "mtu");
		if (iface.TryGetValue("DNS", out string? dns))
		{
			Append(builder, "dns", dns.Replace(" ", string.Empty));
		}
		if (peer.TryGetValue("PresharedKey", out string? presharedKey) && !string.IsNullOrWhiteSpace(presharedKey))
		{
			Append(builder, "presharedkey", presharedKey);
		}
		if (peer.TryGetValue("AllowedIPs", out string? allowedIps))
		{
			Append(builder, "allowedips", allowedIps.Replace(" ", string.Empty));
		}
		string label = (name.Length > 0 ? name : "WireGuard");
		builder.Append('#').Append(Uri.EscapeDataString(label));
		link = builder.ToString();
		return true;
	}

	private static void AppendIfPresent(StringBuilder builder, Dictionary<string, string> source, string key, string queryName)
	{
		if (source.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value))
		{
			Append(builder, queryName, value.Replace(" ", string.Empty));
		}
	}

	private static void Append(StringBuilder builder, string queryName, string value)
	{
		builder.Append('&').Append(queryName).Append('=').Append(Uri.EscapeDataString(value));
	}
}
