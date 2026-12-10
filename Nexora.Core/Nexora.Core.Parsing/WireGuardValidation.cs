using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace Nexora.Core.Parsing;

internal static class WireGuardValidation
{
    internal static bool Validate(string host, IReadOnlyDictionary<string,string> values, out string error)
    {
        error = "WireGuard contains an invalid endpoint, key, address or numeric option.";
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown) return false;
        foreach (string key in new[] {"private_key","public_key","preshared_key"})
        {
            if (!values.TryGetValue(key,out var value)) continue;
            try { if (Convert.FromBase64String(value).Length != 32) return false; }
            catch (FormatException) { return false; }
        }
        foreach (string key in new[] {"address","allowed_ips"})
        {
            if (!values.TryGetValue(key,out var value)) continue;
            if (!value.Split(',').All(IsCidr)) return false;
        }
        foreach (var (key,min,max) in new[] {("persistent_keepalive_interval",0,65535),("listen_port",0,65535),("mtu",576,9000)})
            if (values.TryGetValue(key,out var value) && (!int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out int number) || number < min || number > max)) return false;
        if (values.TryGetValue("reserved",out var reserved))
        {
            var bytes = reserved.Split(',');
            if (bytes.Length != 3 || !bytes.All(s => byte.TryParse(s.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out _))) return false;
        }
        error = "";
        return true;
    }

    private static bool IsCidr(string value)
    {
        var parts = value.Trim().Split('/');
        return parts.Length == 2 && IPAddress.TryParse(parts[0],out var address) &&
            int.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out int bits) && bits >= 0 &&
            bits <= (address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128);
    }
}
