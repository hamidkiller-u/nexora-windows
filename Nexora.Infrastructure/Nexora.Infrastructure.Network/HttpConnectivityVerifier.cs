using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Nexora.Core.Abstractions;
using Nexora.Infrastructure.Vpn;

namespace Nexora.Infrastructure.Network;

public sealed class HttpConnectivityVerifier(IAppLogger logger, SingBoxEngine? engine = null) : IConnectivityVerifier, IDisposable
{
    public async Task<TimeSpan?> VerifyAsync(int httpPort, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? adapterId = engine?.ActiveTunAdapterId;
        if (httpPort <= 0 && adapterId is null) return null;

        using var handler = new SocketsHttpHandler
        {
            UseProxy = httpPort > 0,
            Proxy = httpPort > 0 ? new WebProxy($"http://127.0.0.1:{httpPort}") : null,
            AllowAutoRedirect = false,
            UseCookies = false
        };
        if (adapterId is not null && httpPort <= 0)
            handler.ConnectCallback = (context, token) => ConnectThroughTunnelAsync(context.DnsEndPoint, adapterId, token);
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };

        var result = await HttpPingHealthChecker.MeasureAsync("connected", client,
            HttpPingHealthChecker.ProbeEndpoints, cancellationToken).ConfigureAwait(false);
        if (result.Latency.HasValue || httpPort > 0) return result.Latency;

        logger.Log(LogLevel.Debug, "Retrying the HTTPS check while whole-system routes settle.");
        await Task.Delay(TimeSpan.FromMilliseconds(350), cancellationToken).ConfigureAwait(false);
        return (await HttpPingHealthChecker.MeasureAsync("connected", client,
            HttpPingHealthChecker.ProbeEndpoints, cancellationToken).ConfigureAwait(false)).Latency;
    }

    private static async ValueTask<Stream> ConnectThroughTunnelAsync(DnsEndPoint destination, string adapterId, CancellationToken token)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(destination, token).ConfigureAwait(false);
            var source = ((IPEndPoint)socket.LocalEndPoint!).Address;
            if (source.IsIPv4MappedToIPv6) source = source.MapToIPv4();
            bool throughTunnel = NetworkInterface.GetAllNetworkInterfaces().Any(adapter =>
                adapter.Id == adapterId && adapter.OperationalStatus == OperationalStatus.Up &&
                adapter.GetIPProperties().UnicastAddresses.Any(address => address.Address.Equals(source)));
            if (!throughTunnel)
                throw new HttpRequestException("Windows selected an interface outside the active tunnel.");
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public void Dispose() { }
}
