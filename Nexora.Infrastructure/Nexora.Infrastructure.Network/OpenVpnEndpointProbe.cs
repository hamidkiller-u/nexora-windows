using System;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Core.Models;

namespace Nexora.Infrastructure.Network;

// Endpoint reachability only: never starts OpenVPN, installs drivers or changes routing.
public static class OpenVpnEndpointProbe
{
    public static async Task<ServerHealth> CheckAsync(VpnServer server, IAppLogger logger, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string protocol = server.Transport.TryGetValue("proto", out var proto) ? proto : "udp";
        if (protocol.StartsWith("tcp", StringComparison.OrdinalIgnoreCase))
            return (await new TcpHealthChecker(logger).CheckAsync(server, token).ConfigureAwait(false)) with { ProbeKind = "TCP" };
        var now = DateTimeOffset.UtcNow;
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(server.Host, TimeSpan.FromSeconds(3), cancellationToken: token).ConfigureAwait(false);
            if (reply.Status == IPStatus.Success)
                return new ServerHealth { ServerId = server.Id, ProbeKind = "ICMP", Status = ServerHealthStatus.Healthy,
                    Latency = TimeSpan.FromMilliseconds(Math.Max(1, reply.RoundtripTime)), LastCheckedUtc = now, LastSuccessUtc = now };
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is PingException or System.Net.Sockets.SocketException or ArgumentException)
        { logger.Log(LogLevel.Debug, "OpenVPN endpoint did not answer ICMP."); }
        return new ServerHealth { ServerId = server.Id, ProbeKind = "ICMP", Status = ServerHealthStatus.Unknown,
            LastCheckedUtc = now, FailureReason = "NoIcmpReply" };
    }
}
