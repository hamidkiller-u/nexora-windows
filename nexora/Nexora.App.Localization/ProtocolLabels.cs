using Nexora.Core.Models;

namespace Nexora.App.Localization;

public static class ProtocolLabels
{
    public static string Short(VpnProtocol protocol) => protocol switch
    {
        VpnProtocol.WireGuard => "WG",
        VpnProtocol.OpenVPN => "OVPN",
        VpnProtocol.Hysteria2 => "HY2",
        _ => protocol.ToString().ToUpperInvariant()
    };
}
