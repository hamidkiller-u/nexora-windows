using System;
using System.Collections.Generic;
using System.Linq;
using Nexora.Core.Models;
using Nexora.Core.Vpn;

namespace Nexora.Core.Configuration;

public sealed record VpnOptions
{
	public int SocksPort { get; init; } = 10808;

	public int HttpPort { get; init; } = 10809;

	public int StatsPort { get; init; } = 10810;

	public int BridgeStatsPort { get; init; } = 10811;

	public TunnelMode Mode { get; init; }

	public TimeSpan StartupTimeout { get; init; } = TimeSpan.FromSeconds(15L);

	public TimeSpan ShutdownTimeout { get; init; } = TimeSpan.FromSeconds(5L);

	public string TunnelDns { get; init; } = "1.1.1.1";

	public string DirectDns { get; init; } = "8.8.8.8";

	public bool FakeDns { get; init; }

	public DomainStrategy DirectDomainStrategy { get; init; }

	public IReadOnlyList<string> ProxyBypass { get; init; } = new _003C_003Ez__ReadOnlyArray<string>(new string[6] { "localhost", "127.*", "10.*", "172.16.*", "192.168.*", "<local>" });

	public bool AllowInsecure { get; init; }

	public ContentFilterCategories ContentFilter { get; init; }

	public bool ShareOnLocalNetwork { get; init; }

	public bool RouteIranDirect { get; init; }

	public bool KillSwitch { get; init; }
    public bool FragmentTls { get; init; }
    public bool ExclusiveConnection { get; init; }
    public IReadOnlyList<string> TunnelRouteExclusions { get; init; } = Array.Empty<string>();
    public string LoopbackInterface { get; init; } = string.Empty;
    // Resolve the transport before Windows DNS is redirected into the tunnel.
    // Keep VpnServer.Host intact for TLS, HTTP Host and server identity.
    public string ResolvedServerAddress { get; init; } = string.Empty;

	public IReadOnlyList<string> SplitTunnelBypassSites { get; init; } = Array.Empty<string>();

	public IReadOnlyList<string> SplitTunnelBypassApps { get; init; } = Array.Empty<string>();

	public string RuleSetPath { get; init; } = string.Empty;

	public string EffectiveRuleSetPath
	{
		get
		{
			if (RuleSetPath.Length <= 0)
			{
				return "blocklist.rules.json";
			}
			return RuleSetPath;
		}
	}

    public bool EquivalentForConnection(VpnOptions other)
    {
        VpnOptions Effective(VpnOptions value) => value with
        {
            // Disabled features do not affect a live connection.
            KillSwitch = value.Mode == TunnelMode.Tun && value.KillSwitch,
            FakeDns = value.Mode == TunnelMode.Tun && value.FakeDns,
            ProxyBypass = value.ProxyBypass.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            SplitTunnelBypassApps = value.SplitTunnelBypassApps.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            SplitTunnelBypassSites = value.SplitTunnelBypassSites.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()
        };
        return System.Text.Json.JsonSerializer.Serialize(Effective(this)) == System.Text.Json.JsonSerializer.Serialize(Effective(other));
    }

	public string ListenAddress
	{
		get
		{
			if (!ShareOnLocalNetwork)
			{
				return "127.0.0.1";
			}
			return "0.0.0.0";
		}
	}

	public const string BlockRuleSetFileName = "blocklist.rules.json";

	public static readonly VpnOptions Default = new VpnOptions();
}
