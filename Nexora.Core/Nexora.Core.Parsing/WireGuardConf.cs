using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Nexora.Core.Parsing;

/// <summary>Reads one client interface and one peer without combining unrelated peers.</summary>
public static class WireGuardConf
{
    public static bool LooksLikeProfile(string? text) => text != null && text.Split(new[] {'\r','\n'})
        .Any(line => StripComment(line).Equals("[Interface]", StringComparison.OrdinalIgnoreCase));

    public static bool TryBuildLink(string? text, out string link) => TryBuildLink(text, out link, out _);

    public static bool TryBuildLink(string? text, out string link, out string error)
    {
        link = string.Empty;
        error = "WireGuard needs one Interface, one Peer, valid keys, an address and an endpoint.";
        if (string.IsNullOrWhiteSpace(text)) return false;
        var iface = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var peer = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string section = "", name = "", country = "";
        int interfaces = 0, peers = 0;
        foreach (string raw in text.Split(new[] {'\n','\r'}, StringSplitOptions.RemoveEmptyEntries))
        {
            string line = raw.Trim().TrimStart('\uFEFF');
            if (line.StartsWith('#') || line.StartsWith(';'))
            {
                int eq = line.IndexOf('=');
                if (eq > 1)
                {
                    string key = line[1..eq].Trim(), value = line[(eq+1)..].Trim();
                    if (key.Equals("Name", StringComparison.OrdinalIgnoreCase) || key.Equals("Remarks", StringComparison.OrdinalIgnoreCase)) name = value;
                    else if (key.Equals("Country", StringComparison.OrdinalIgnoreCase) || key.Equals("CountryCode", StringComparison.OrdinalIgnoreCase)) country = value;
                }
                continue;
            }
            line = StripComment(line);
            if (line.Length == 0) continue;
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1].Trim();
                if (section.Equals("Interface", StringComparison.OrdinalIgnoreCase)) interfaces++;
                else if (section.Equals("Peer", StringComparison.OrdinalIgnoreCase)) peers++;
                else { error = "Unsupported WireGuard section."; return false; }
                if (interfaces > 1 || peers > 1) { error = "Multiple WireGuard interfaces or peers are not supported; they were not merged."; return false; }
                continue;
            }
            int equals = line.IndexOf('=');
            if (equals <= 0) { error = "Malformed WireGuard option."; return false; }
            var target = section.Equals("Interface", StringComparison.OrdinalIgnoreCase) ? iface : section.Equals("Peer", StringComparison.OrdinalIgnoreCase) ? peer : null;
            if (target == null || !target.TryAdd(line[..equals].Trim(), line[(equals+1)..].Trim()))
            { error = "Duplicate WireGuard option or option outside a section."; return false; }
        }
        if (interfaces != 1 || peers != 1 || !iface.TryGetValue("PrivateKey", out var privateKey) ||
            !iface.TryGetValue("Address", out var address) || string.IsNullOrWhiteSpace(address) ||
            !peer.TryGetValue("PublicKey", out var publicKey) || !peer.TryGetValue("Endpoint", out var endpoint)) return false;
        var ifaceKeys = new[] {"PrivateKey","Address","DNS","MTU","ListenPort"};
        var peerKeys = new[] {"PublicKey","PresharedKey","AllowedIPs","Endpoint","PersistentKeepalive"};
        if (iface.Keys.Any(k => !ifaceKeys.Contains(k, StringComparer.OrdinalIgnoreCase)) || peer.Keys.Any(k => !peerKeys.Contains(k, StringComparer.OrdinalIgnoreCase)))
        { error = "This WireGuard profile contains options that Nexora cannot preserve."; return false; }
        if (!endpoint.Contains(':') || endpoint.EndsWith(']')) endpoint += ":51820";
        var builder = new StringBuilder("wireguard://").Append(Uri.EscapeDataString(privateKey)).Append('@').Append(endpoint).Append("?publickey=").Append(Uri.EscapeDataString(publicKey));
        void Add(string key,string value) => builder.Append('&').Append(key).Append('=').Append(Uri.EscapeDataString(value.Replace(" ",string.Empty)));
        Add("address",address);
        foreach (var mapping in new[] {("MTU","mtu"),("DNS","dns"),("ListenPort","listen_port")})
            if (iface.TryGetValue(mapping.Item1,out var value)) Add(mapping.Item2,value);
        foreach (var mapping in new[] {("AllowedIPs","allowedips"),("PresharedKey","presharedkey"),("PersistentKeepalive","persistent_keepalive_interval")})
            if (peer.TryGetValue(mapping.Item1,out var value)) Add(mapping.Item2,value);
        builder.Append('#').Append(Uri.EscapeDataString(name.Length > 0 ? name : country.Length > 0 ? country : "WireGuard"));
        string candidate = builder.ToString();
        if (!ShareLinkParser.TryParse(candidate,out _,out error)) return false;
        link = candidate;
        return true;
    }

    private static string StripComment(string line)
    {
        int comment = line.IndexOf('#');
        if (comment >= 0) line = line[..comment];
        return line.Trim().TrimStart('\uFEFF');
    }
}
