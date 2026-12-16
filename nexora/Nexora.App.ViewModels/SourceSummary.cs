using System;
using System.Collections.Generic;
using System.Linq;
using Nexora.App.Localization;
using Nexora.Core.Configuration;
using Nexora.Core.Models;

namespace Nexora.App.ViewModels;

public static class SourceSummary
{
    public static string Protocols(SubscriptionSource source, IEnumerable<ServerRowViewModel> rows)
    {
        var names = rows.Where(r => r.IsLocation).Select(r => r.Server.Protocol).Distinct()
            .OrderBy(p => p).Select(p => p switch {
                VpnProtocol.VLess => "VLESS", VpnProtocol.VMess => "VMess",
                VpnProtocol.Tuic => "TUIC", VpnProtocol.Dnstt => "DNSTT",
                VpnProtocol.Socks5 => "SOCKS5", _ => p.ToString()
            }).ToArray();
        return names.Length == 0 ? "" : Strings.Format(source.Kind == SubscriptionKind.Url
            ? "Subs.ProtocolSubscription" : "Subs.ProtocolGroup", string.Join(" / ", names));
    }

    public static string Countries(IEnumerable<ServerRowViewModel> rows)
    {
        var locations = rows.Where(r => r.IsLocation).ToArray();
        if (locations.Length == 0) return "";
        var countries = locations.Select(r => Localization.Countries.DisplayName(r.CountryCode))
            .Select(name => string.IsNullOrWhiteSpace(name) ? Strings.Get("Subs.UnknownCountry") : name)
            .Distinct(StringComparer.CurrentCulture).OrderBy(name => name, StringComparer.CurrentCulture);
        return Strings.Format("Subs.Countries", string.Join("، ", countries));
    }
}
