using System;
using System.Linq;
using Nexora.Core.Models;

namespace Nexora.Core.Vpn;

public static class CoreSelector
{
	public static VpnCoreKind SelectFor(VpnServer server)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		if (RequiresXray(server, out string _))
		{
			return VpnCoreKind.Xray;
		}
		return VpnCoreKind.SingBox;
	}

    public static VpnCoreKind SelectFor(VpnServer server, Nexora.Core.Configuration.VpnOptions options)
    {
        if (options.FragmentTls && server.Protocol is VpnProtocol.VLess or VpnProtocol.VMess or VpnProtocol.Trojan
            && Get(server, "security").Equals("tls", StringComparison.OrdinalIgnoreCase)) return VpnCoreKind.Xray;
        return SelectFor(server);
    }

    public static bool RequiresXray(VpnServer server, out string reason)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		reason = string.Empty;
		VpnProtocol protocol = server.Protocol;
		if (protocol is not (VpnProtocol.VLess or VpnProtocol.VMess or VpnProtocol.Trojan))
		{
			return false;
		}
		string text = Get(server, "encryption");
        if (Get(server, "security").Equals("reality", StringComparison.OrdinalIgnoreCase))
        {
            reason = "REALITY uses Xray's native handshake, consistent with Xray clients";
            return true;
        }
        if (new[] { "pcs", "pinnedPeerCertSha256", "vcn", "verifyPeerCertByName" }.Any(key => !string.IsNullOrWhiteSpace(Get(server, key))))
        {
            reason = "the TLS configuration requires Xray certificate verification fields";
            return true;
        }
		if (!string.IsNullOrWhiteSpace(text) && !text.Equals("none", StringComparison.OrdinalIgnoreCase) && !text.Equals("auto", StringComparison.OrdinalIgnoreCase) && server.Protocol == VpnProtocol.VLess)
		{
			reason = "the server uses VLESS Encryption, which only Xray implements";
			return true;
		}
		string text2 = Get(server, "type");
		string text3 = Get(server, "headerType");
        if (text2.Equals("httpupgrade", StringComparison.OrdinalIgnoreCase) || text2.Equals("kcp", StringComparison.OrdinalIgnoreCase))
        {
            reason = "the server uses a transport implemented by Xray";
            return true;
        }
		if (text2.Equals("xhttp", StringComparison.OrdinalIgnoreCase) || text2.Equals("splithttp", StringComparison.OrdinalIgnoreCase))
		{
			reason = "the server uses the XHTTP transport, which sing-box does not implement";
			return true;
		}
		if ((string.IsNullOrWhiteSpace(text2) || text2.Equals("tcp", StringComparison.OrdinalIgnoreCase)) && text3.Equals("http", StringComparison.OrdinalIgnoreCase))
		{
			reason = "the server uses TCP transport with HTTP header obfuscation";
			return true;
		}
		return false;
	}

	private static string Get(VpnServer server, string key)
	{
		if (!server.Transport.TryGetValue(key, out string value))
		{
			return string.Empty;
		}
		return value ?? string.Empty;
	}
}
