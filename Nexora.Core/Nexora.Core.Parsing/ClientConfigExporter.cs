using System;
using System.Text;
using Nexora.Core.Models;

namespace Nexora.Core.Parsing;

/// <summary>
/// Emits client configuration files for the protocols that have no native
/// sing-box or Xray outbound: OpenVPN, IKEv2, SSTP, SSH and Cisco AnyConnect,
/// plus a V2Ray outbound document. These files are meant to be imported into
/// the vendor's own client; Nexora does not tunnel these protocols itself.
/// </summary>
public static class ClientConfigExporter
{
	public const string ExternalClientBadge = "external-client";

	private const string Ikev2ProfileUuid = "0F1E2D3C-4B5A-6978-8796-A5B4C3D2E1F0";

	private const string Ikev2PayloadUuid = "1A2B3C4D-5E6F-7081-92A3-B4C5D6E7F809";

	public static bool CanExport(VpnServer? server)
	{
		if (server == null)
		{
			return false;
		}
		return server.Protocol switch
		{
			VpnProtocol.OpenVPN or VpnProtocol.V2Ray or VpnProtocol.IKEv2 or VpnProtocol.SSTP or VpnProtocol.SSH or VpnProtocol.Cisco => true,
			_ => false
		};
	}

	public static bool RequiresExternalClient(VpnServer? server)
	{
		if (server == null)
		{
			return false;
		}
		return server.Protocol switch
		{
			VpnProtocol.OpenVPN or VpnProtocol.IKEv2 or VpnProtocol.SSTP or VpnProtocol.Cisco => true,
			_ => false
		};
	}

	public static string Extension(VpnProtocol protocol)
	{
		return protocol switch
		{
			VpnProtocol.OpenVPN => ".ovpn",
			VpnProtocol.IKEv2 => ".mobileconfig",
			VpnProtocol.SSTP => ".pbk",
			VpnProtocol.SSH => ".sshconfig",
			VpnProtocol.Cisco => ".xml",
			VpnProtocol.V2Ray => ".json",
			_ => ".txt"
		};
	}

	public static string SuggestedFileName(VpnServer server)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in server.Id)
		{
			stringBuilder.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '-');
		}
		string text = ((stringBuilder.Length == 0) ? "nexora" : stringBuilder.ToString());
		return text + Extension(server.Protocol);
	}

	public static string Build(VpnServer server)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		return server.Protocol switch
		{
			VpnProtocol.OpenVPN => BuildOpenVpn(server),
			VpnProtocol.V2Ray => BuildV2Ray(server),
			VpnProtocol.IKEv2 => BuildIkev2(server),
			VpnProtocol.SSTP => BuildSstp(server),
			VpnProtocol.SSH => BuildSsh(server),
			VpnProtocol.Cisco => BuildCisco(server),
			_ => string.Empty
		};
	}

	private static string BuildOpenVpn(VpnServer server)
	{
		if (server.Transport.TryGetValue("profile", out string? importedProfile) && !string.IsNullOrWhiteSpace(importedProfile)) return importedProfile;
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("client\n");
		stringBuilder.Append("dev tun\n");
		stringBuilder.Append("proto ").Append(Option(server, "proto", "udp")).Append('\n');
		stringBuilder.Append("remote ").Append(server.Host).Append(' ').Append(server.Port).Append('\n');
		stringBuilder.Append("resolv-retry infinite\n");
		stringBuilder.Append("nobind\n");
		stringBuilder.Append("persist-key\n");
		stringBuilder.Append("persist-tun\n");
		stringBuilder.Append("remote-cert-tls server\n");
		stringBuilder.Append("cipher ").Append(Option(server, "cipher", "AES-256-GCM")).Append('\n');
		stringBuilder.Append("auth ").Append(Option(server, "auth", "SHA256")).Append('\n');
		stringBuilder.Append("verb 3\n");
		SplitCredential(server.Credential, out string user, out string password);
		// Credentials stay out of exported profiles. The external client may prompt;
		// the Nexora-managed client writes them to a short-lived local auth file.
		stringBuilder.Append("auth-user-pass\n");
		string text = Option(server, "ca", string.Empty);
		if (text.Length > 0)
		{
			stringBuilder.Append("# ca\n").Append(text).Append('\n');
		}
		return stringBuilder.ToString();
	}

	private static string BuildV2Ray(VpnServer server)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("{\n");
		stringBuilder.Append("  \"remarks\": \"").Append(JsonEscape(server.Name)).Append("\",\n");
		stringBuilder.Append("  \"outbounds\": [\n");
		stringBuilder.Append("    {\n");
		stringBuilder.Append("      \"protocol\": \"vmess\",\n");
		stringBuilder.Append("      \"settings\": {\n");
		stringBuilder.Append("        \"vnext\": [\n");
		stringBuilder.Append("          {\n");
		stringBuilder.Append("            \"address\": \"").Append(JsonEscape(server.Host)).Append("\",\n");
		stringBuilder.Append("            \"port\": ").Append(server.Port).Append(",\n");
		stringBuilder.Append("            \"users\": [\n");
		stringBuilder.Append("              { \"id\": \"").Append(JsonEscape(server.Credential)).Append("\", \"alterId\": ").Append(Option(server, "alterId", "0")).Append(", \"security\": \"").Append(JsonEscape(Option(server, "encryption", "auto"))).Append("\" }\n");
		stringBuilder.Append("            ]\n");
		stringBuilder.Append("          }\n");
		stringBuilder.Append("        ]\n");
		stringBuilder.Append("      },\n");
		stringBuilder.Append("      \"streamSettings\": {\n");
		stringBuilder.Append("        \"network\": \"").Append(JsonEscape(Option(server, "type", "tcp"))).Append("\",\n");
		stringBuilder.Append("        \"security\": \"").Append(JsonEscape(Option(server, "security", "none"))).Append("\"");
		string sni = Option(server, "sni", string.Empty);
		string path = Option(server, "path", string.Empty);
		string host = Option(server, "host", string.Empty);
		string fingerprint = Option(server, "fp", string.Empty);
		if (sni.Length > 0 || fingerprint.Length > 0)
		{
			stringBuilder.Append(",\n        \"tlsSettings\": {\n");
			stringBuilder.Append("          \"serverName\": \"").Append(JsonEscape(sni)).Append("\"");
			if (fingerprint.Length > 0)
			{
				stringBuilder.Append(",\n          \"fingerprint\": \"").Append(JsonEscape(fingerprint)).Append("\"");
			}
			stringBuilder.Append("\n        }");
		}
		if (path.Length > 0 || host.Length > 0)
		{
			stringBuilder.Append(",\n        \"wsSettings\": {\n");
			stringBuilder.Append("          \"path\": \"").Append(JsonEscape(path)).Append("\",\n");
			stringBuilder.Append("          \"headers\": { \"Host\": \"").Append(JsonEscape(host.Length > 0 ? host : sni)).Append("\" }\n");
			stringBuilder.Append("        }");
		}
		stringBuilder.Append("\n      }\n");
		stringBuilder.Append("    }\n");
		stringBuilder.Append("  ]\n");
		stringBuilder.Append("}\n");
		return stringBuilder.ToString();
	}

	private static string BuildIkev2(VpnServer server)
	{
		SplitCredential(server.Credential, out string user, out string password);
		string alias = SanitizeAlias(string.IsNullOrWhiteSpace(server.Name) ? server.Host : server.Name);
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
		stringBuilder.Append("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n");
		stringBuilder.Append("<plist version=\"1.0\">\n<dict>\n");
		stringBuilder.Append("  <key>PayloadContent</key>\n  <array>\n    <dict>\n");
		stringBuilder.Append("      <key>PayloadType</key><string>com.apple.vpn.managed</string>\n");
		stringBuilder.Append("      <key>PayloadIdentifier</key><string>ai.nexora.ikev2.").Append(alias).Append("</string>\n");
		stringBuilder.Append("      <key>PayloadUUID</key><string>").Append(Ikev2PayloadUuid).Append("</string>\n");
		stringBuilder.Append("      <key>PayloadVersion</key><integer>1</integer>\n");
		stringBuilder.Append("      <key>UserDefinedName</key><string>").Append(XmlEscape(alias)).Append("</string>\n");
		stringBuilder.Append("      <key>VPNType</key><string>IKEv2</string>\n");
		stringBuilder.Append("      <key>IKEv2</key>\n      <dict>\n");
		stringBuilder.Append("        <key>RemoteAddress</key><string>").Append(XmlEscape(server.Host)).Append("</string>\n");
		stringBuilder.Append("        <key>RemoteIdentifier</key><string>").Append(XmlEscape(Option(server, "sni", server.Host))).Append("</string>\n");
		stringBuilder.Append("        <key>LocalIdentifier</key><string>").Append(XmlEscape(user)).Append("</string>\n");
		stringBuilder.Append("        <key>AuthenticationMethod</key><string>").Append(Option(server, "auth", "None")).Append("</string>\n");
		stringBuilder.Append("        <key>ExtendedAuthEnabled</key><integer>1</integer>\n");
		stringBuilder.Append("      </dict>\n");
		stringBuilder.Append("    </dict>\n  </array>\n");
		stringBuilder.Append("  <key>PayloadType</key><string>Configuration</string>\n");
		stringBuilder.Append("  <key>PayloadIdentifier</key><string>ai.nexora.profile.").Append(alias).Append("</string>\n");
		stringBuilder.Append("  <key>PayloadUUID</key><string>").Append(Ikev2ProfileUuid).Append("</string>\n");
		stringBuilder.Append("  <key>PayloadVersion</key><integer>1</integer>\n");
		stringBuilder.Append("  <key>PayloadDisplayName</key><string>").Append(XmlEscape(alias)).Append("</string>\n");
		stringBuilder.Append("</dict>\n</plist>\n");
		return stringBuilder.ToString();
	}

	private static string BuildSstp(VpnServer server)
	{
		SplitCredential(server.Credential, out string user, out string _);
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("# Nexora SSTP phone book entry\n");
		stringBuilder.Append("# Import with the Windows RAS phone book (rasdial / .pbk) or paste into your SSTP client.\n");
		stringBuilder.Append("[Nexora SSTP]\n");
		stringBuilder.Append("MEDIA=rastapi\n");
		stringBuilder.Append("Port=VPN2-0\n");
		stringBuilder.Append("Device=WAN Miniport (SSTP)\n");
		stringBuilder.Append("DEVICE=vpn\n");
		stringBuilder.Append("PhoneNumber=").Append(server.Host).Append(':').Append(server.Port).Append('\n');
		stringBuilder.Append("AreaCode=\n");
		stringBuilder.Append("CountryCode=0\n");
		stringBuilder.Append("CountryID=0\n");
		stringBuilder.Append("UseDialingRules=0\n");
		stringBuilder.Append("Comment=").Append(Option(server, "sni", string.Empty)).Append('\n');
		stringBuilder.Append("FriendlyName=").Append(server.Name).Append('\n');
		stringBuilder.Append("LastModified=0\n");
		stringBuilder.Append("NumCustomencryptionProtocols=0\n");
		stringBuilder.Append("NetworkProtocol=0x100\n");
		if (user.Length > 0)
		{
			stringBuilder.Append("UserName=").Append(user).Append('\n');
		}
		return stringBuilder.ToString();
	}

	private static string BuildSsh(VpnServer server)
	{
		SplitCredential(server.Credential, out string user, out string _);
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("# Nexora SSH entry \u2014 paste into ~/.ssh/config\n");
		stringBuilder.Append("Host ").Append(SanitizeAlias(server.Name)).Append('\n');
		stringBuilder.Append("  HostName ").Append(server.Host).Append('\n');
		stringBuilder.Append("  Port ").Append(server.Port).Append('\n');
		if (user.Length > 0)
		{
			stringBuilder.Append("  User ").Append(user).Append('\n');
		}
		stringBuilder.Append("  ServerAliveInterval 30\n");
		stringBuilder.Append("  ServerAliveCountMax 3\n");
		return stringBuilder.ToString();
	}

	private static string BuildCisco(VpnServer server)
	{
		string alias = SanitizeAlias(string.IsNullOrWhiteSpace(server.Name) ? server.Host : server.Name);
		SplitCredential(server.Credential, out string user, out string _);
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
		stringBuilder.Append("<AnyConnectProfile>\n");
		stringBuilder.Append("  <ClientInitialization>\n");
		stringBuilder.Append("    <UseStartBeforeLogon>false</UseStartBeforeLogon>\n");
		stringBuilder.Append("    <AutomaticCertSelection>false</AutomaticCertSelection>\n");
		stringBuilder.Append("  </ClientInitialization>\n");
		stringBuilder.Append("  <ServerList>\n");
		stringBuilder.Append("    <HostEntry>\n");
		stringBuilder.Append("      <HostName>").Append(XmlEscape(alias)).Append("</HostName>\n");
		stringBuilder.Append("      <HostAddress>").Append(XmlEscape(server.Host)).Append(':').Append(server.Port).Append("</HostAddress>\n");
		if (user.Length > 0)
		{
			stringBuilder.Append("      <UserGroup>").Append(XmlEscape(user)).Append("</UserGroup>\n");
		}
		stringBuilder.Append("    </HostEntry>\n");
		stringBuilder.Append("  </ServerList>\n");
		stringBuilder.Append("</AnyConnectProfile>\n");
		return stringBuilder.ToString();
	}

	private static void SplitCredential(string credential, out string user, out string password)
	{
		string text = (credential ?? string.Empty);
		int num = text.IndexOf(':', StringComparison.Ordinal);
		if (num < 0)
		{
			user = text;
			password = string.Empty;
			return;
		}
		user = text.Substring(0, num);
		password = text.Substring(num + 1);
	}

	private static string SanitizeAlias(string value)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in value ?? string.Empty)
		{
			stringBuilder.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '-');
		}
		return stringBuilder.Length == 0 ? "nexora" : stringBuilder.ToString();
	}

	private static string JsonEscape(string? value)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in value ?? string.Empty)
		{
			switch (c)
			{
			case '"':
				stringBuilder.Append("\\\"");
				break;
			case '\\':
				stringBuilder.Append("\\\\");
				break;
			case '\n':
				stringBuilder.Append("\\n");
				break;
			case '\r':
				stringBuilder.Append("\\r");
				break;
			case '\t':
				stringBuilder.Append("\\t");
				break;
			default:
				if (c < ' ')
				{
					stringBuilder.Append("\\u").Append(((int)c).ToString("x4"));
				}
				else
				{
					stringBuilder.Append(c);
				}
				break;
			}
		}
		return stringBuilder.ToString();
	}

	private static string XmlEscape(string? value)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in value ?? string.Empty)
		{
			switch (c)
			{
			case '&':
				stringBuilder.Append("&amp;");
				break;
			case '<':
				stringBuilder.Append("&lt;");
				break;
			case '>':
				stringBuilder.Append("&gt;");
				break;
			case '"':
				stringBuilder.Append("&quot;");
				break;
			case '\'':
				stringBuilder.Append("&apos;");
				break;
			default:
				stringBuilder.Append(c);
				break;
			}
		}
		return stringBuilder.ToString();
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

