using System;

namespace Nexora.Core.Errors;

/// <summary>Maps evidence from the core to a category without putting credentials in UI messages.</summary>
public static class CoreFailureClassifier
{
    public static VpnError? Classify(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        bool Has(string text) => line.Contains(text, StringComparison.OrdinalIgnoreCase);
        VpnErrorCode? code =
            Has("bind:") && (Has("address already in use") || Has("only one usage of each socket address") ||
                Has("forbidden by its access permissions")) ? VpnErrorCode.LocalPortUnavailable :
            Has("certificate") || Has("x509") || Has("tls handshake") || Has("tls:") ? VpnErrorCode.TlsHandshakeFailed :
            Has("authentication failed") || Has("invalid password") || Has("invalid user") ? VpnErrorCode.AuthenticationFailed :
            Has("no such host") || Has("name resolution") || Has("dns exchange failed") ? VpnErrorCode.DnsResolutionFailed :
            Has("timeout") || Has("timed out") || Has("deadline exceeded") ? VpnErrorCode.ConnectionTimeout :
            Has("connection refused") || Has("network is unreachable") || Has("no route to host") ? VpnErrorCode.ServerUnreachable :
            Has("unknown field") || Has("unknown transport") || Has("invalid config") || Has("decode config") || Has("unsupported") || Has("feature") && Has("removed") ? VpnErrorCode.InvalidConfiguration : null;
        return code.HasValue ? VpnError.From(code.Value, code.Value.ToString()) : null;
    }
}
