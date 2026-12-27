using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nexora.Core.Configuration;
using Nexora.Core.Errors;
using Nexora.Core.Models;

namespace Nexora.Core.Vpn;

public static partial class SingBoxConfigBuilder
{
	private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	public const string AdapterName = "Nexora";
    public const string TunDnsAddress = "172.19.0.2";

	public static string Build(VpnServer server, VpnOptions options)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		ArgumentNullException.ThrowIfNull(options, "options");
		JsonObject jsonObject = new JsonObject
		{
			["log"] = new JsonObject
			{
				["level"] = "warn",
				["timestamp"] = true
			},
			["dns"] = WithFakeDns(BuildDns(options, server), options),
			["inbounds"] = BuildInbounds(options)
		};
		JsonArray outbounds = new JsonArray();
		if (server.Protocol != VpnProtocol.WireGuard)
		{
			outbounds.Add(BuildProxyOutbound(server, options));
		}
		outbounds.Add((JsonNode)new JsonObject
		{
			["type"] = "direct",
			["tag"] = "direct"
		});
		outbounds.Add((JsonNode)new JsonObject
		{
			["type"] = "block",
			["tag"] = "block"
		});
		jsonObject["outbounds"] = outbounds;
		if (server.Protocol == VpnProtocol.WireGuard)
		{
			jsonObject["endpoints"] = new JsonArray((JsonNode)BuildWireGuardEndpoint(server, options));
		}
		jsonObject["route"] = BuildRoute(options, server);
		jsonObject["experimental"] = BuildExperimental(options);
		return jsonObject.ToJsonString(WriteOptions);
	}

	public static string BuildTunBridge(VpnServer server, VpnOptions options)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		ArgumentNullException.ThrowIfNull(options, "options");
		JsonObject jsonObject = new JsonObject
		{
			["log"] = new JsonObject
			{
				["level"] = "warn",
				["timestamp"] = true
			},
			["dns"] = WithFakeDns(BuildBridgeDns(options), options),
			["inbounds"] = new JsonArray((JsonNode)BuildTunInbound(options))
		};
		InlineArray3<JsonNode> buffer = default;
		buffer[0] = new JsonObject
		{
			["type"] = "socks",
			["tag"] = "proxy",
			["server"] = "127.0.0.1",
			["server_port"] = options.SocksPort,
			["version"] = "5",
			["inet4_bind_address"] = "127.0.0.1"
		};
		buffer[1] = new JsonObject
		{
			["type"] = "direct",
			["tag"] = "direct"
		};
		buffer[2] = new JsonObject
		{
			["type"] = "block",
			["tag"] = "block"
		};
		jsonObject["outbounds"] = new JsonArray(buffer);
        if (!string.IsNullOrWhiteSpace(options.LoopbackInterface))
            jsonObject["outbounds"]![0]!["bind_interface"] = options.LoopbackInterface;
		jsonObject["route"] = BuildBridgeRoute(server, options);
		jsonObject["experimental"] = new JsonObject { ["clash_api"] = new JsonObject { ["external_controller"] = $"127.0.0.1:{options.BridgeStatsPort}" } };
		return jsonObject.ToJsonString(WriteOptions);
	}

	private static JsonObject BuildBridgeDns(VpnOptions options)
	{
		JsonObject jsonObject = new JsonObject();
		InlineArray2<JsonNode> buffer = default;
		buffer[0] = new JsonObject
		{
			["tag"] = "remote",
			["type"] = "https",
			["server"] = options.TunnelDns,
			["detour"] = "proxy"
		};
		buffer[1] = new JsonObject
		{
			["tag"] = "backup",
			["type"] = "https",
			["server"] = "8.8.8.8",
			["detour"] = "proxy"
		};
		jsonObject["servers"] = new JsonArray(buffer);
		jsonObject["final"] = "remote";
		jsonObject["strategy"] = "prefer_ipv4";
		return jsonObject;
	}

    public const string TunInterfaceName = "Nexora";

	private static JsonObject BuildTunInbound(VpnOptions options)
	{
		return new JsonObject
		{
			["type"] = "tun",
			["tag"] = "tun-in",
			["interface_name"] = TunInterfaceName,
			["address"] = new JsonArray("172.19.0.1/30", "fdfe:dcba:9876::1/126"),
            ["mtu"] = 1400,
			["auto_route"] = true,
            ["route_exclude_address"] = new JsonArray(options.TunnelRouteExclusions.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
			["strict_route"] = true,
			["stack"] = "gvisor",
			["sniff"] = true
		};
	}

	private static JsonObject BuildBridgeRoute(VpnServer server, VpnOptions options)
	{
		JsonArray jsonArray = new JsonArray
		{
			new JsonObject
			{
				["process_name"] = new JsonArray((JsonNode?)"xray.exe"),
				["outbound"] = "direct"
			}
		};
		if (IPAddress.TryParse(server.Host.Trim(new char[2] { '[', ']' }), out IPAddress address))
		{
			jsonArray.Add(new JsonObject
			{
				["ip_cidr"] = new JsonArray((JsonNode?)((address.AddressFamily == AddressFamily.InterNetworkV6) ? $"{address}/128" : $"{address}/32")),
				["outbound"] = "direct"
			});
		}
		else if (server.Host.Length > 0)
		{
			jsonArray.Add(new JsonObject
			{
				["domain"] = new JsonArray((JsonNode?)server.Host),
				["outbound"] = "direct"
			});
		}
		jsonArray.Add(new JsonObject
		{
			["port"] = 53,
			["action"] = "hijack-dns"
		});
		JsonArray jsonArray2 = new JsonArray();
		IReadOnlyList<string> readOnlyList = ContentFilter.AllowedFor(options.ContentFilter);
		if (readOnlyList.Count > 0)
		{
			JsonArray jsonArray3 = new JsonArray();
			foreach (string item in readOnlyList)
			{
				jsonArray3.Add(item);
			}
			jsonArray.Add(new JsonObject
			{
				["domain_suffix"] = jsonArray3,
				["outbound"] = "proxy"
			});
		}
		if (options.ContentFilter != ContentFilterCategories.None)
		{
			jsonArray2.Add(new JsonObject
			{
				["type"] = "local",
				["tag"] = "blocked",
				["format"] = "source",
				["path"] = options.EffectiveRuleSetPath
			});
			jsonArray.Add(new JsonObject
			{
				["rule_set"] = new JsonArray((JsonNode?)"blocked"),
				["outbound"] = "block"
			});
		}
		if (options.RouteIranDirect)
		{
			JsonArray jsonArray4 = new JsonArray();
			foreach (string domain in IranRoutes.Domains)
			{
				jsonArray4.Add(domain);
			}
			if (jsonArray4.Count > 0)
			{
				jsonArray.Add(new JsonObject
				{
					["domain_suffix"] = jsonArray4,
					["outbound"] = "direct"
				});
			}
			JsonArray jsonArray5 = new JsonArray();
			foreach (string network in IranRoutes.Networks)
			{
				jsonArray5.Add(network);
			}
			if (jsonArray5.Count > 0)
			{
				jsonArray.Add(new JsonObject
				{
					["ip_cidr"] = jsonArray5,
					["outbound"] = "direct"
				});
			}
		}
		if (options.SplitTunnelBypassSites.Count > 0)
		{
			JsonArray jsonArray6 = new JsonArray();
			foreach (string splitTunnelBypassSite in options.SplitTunnelBypassSites)
			{
				jsonArray6.Add(splitTunnelBypassSite);
			}
			jsonArray.Add(new JsonObject
			{
				["domain_suffix"] = jsonArray6,
				["outbound"] = "direct"
			});
		}
		if (options.SplitTunnelBypassApps.Count > 0)
		{
			JsonArray jsonArray7 = new JsonArray();
			foreach (string splitTunnelBypassApp in options.SplitTunnelBypassApps)
			{
				jsonArray7.Add(splitTunnelBypassApp);
			}
			jsonArray.Add(new JsonObject
			{
				["process_name"] = jsonArray7,
				["outbound"] = "direct"
			});
		}
		jsonArray.Add(new JsonObject
		{
			["ip_is_private"] = true,
			["outbound"] = "direct"
		});
		jsonArray.Add(new JsonObject
		{
			["ip_version"] = 6,
			["outbound"] = "block"
		});
		JsonObject jsonObject = new JsonObject
		{
			["rules"] = jsonArray,
			["find_process"] = true,
			["final"] = "proxy",
			["auto_detect_interface"] = true,
			["default_domain_resolver"] = new JsonObject { ["server"] = "remote" }
		};
		if (jsonArray2.Count > 0)
		{
			jsonObject["rule_set"] = jsonArray2;
		}
		return jsonObject;
	}

	private static JsonObject BuildExperimental(VpnOptions options)
	{
		return new JsonObject { ["clash_api"] = new JsonObject { ["external_controller"] = $"127.0.0.1:{options.StatsPort}" } };
	}

    private static JsonObject BuildDns(VpnOptions options, VpnServer server)
    {
        var peerDns = server.Protocol == VpnProtocol.WireGuard
            ? Transport(server, "dns", string.Empty).Split(',', StringSplitOptions.TrimEntries)
                .FirstOrDefault(address => IPAddress.TryParse(address, out _))
            : null;
		JsonObject jsonObject = new JsonObject();
		InlineArray2<JsonNode> buffer = default;
		buffer[0] = new JsonObject
		{
			["tag"] = "remote",
			["type"] = options.Mode == TunnelMode.Tun && peerDns == null ? "https" : "udp",
			["server"] = peerDns ?? options.TunnelDns,
			["detour"] = "proxy"
		};
		buffer[1] = new JsonObject
		{
			["tag"] = "local",
			["type"] = "udp",
			["server"] = options.DirectDns
		};
        var servers = new JsonArray(buffer);
        if (UseSystemBootstrapDns(options))
            servers.Add(new JsonObject { ["type"] = "local", ["tag"] = "bootstrap" });
		jsonObject["servers"] = servers;
		jsonObject["final"] = "remote";
		jsonObject["strategy"] = server.Protocol == VpnProtocol.WireGuard &&
            WireGuardSupportsIpv6(server) && !Transport(server, "address", "").Split(',')
                .Any(prefix => IPAddress.TryParse(prefix.Split('/')[0].Trim(), out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            ? "ipv6_only" : StrategyFor(options);
		return jsonObject;
	}

    private static bool WireGuardSupportsIpv6(VpnServer server) =>
        Transport(server, "address", "").Contains(':') &&
        Transport(server, "allowed_ips", "0.0.0.0/0,::/0").Contains(':');

    private static bool UseSystemBootstrapDns(VpnOptions options) =>
        options.Mode == TunnelMode.SystemProxy && options.DirectDns == VpnOptions.Default.DirectDns;

	private static string StrategyFor(VpnOptions options)
	{
		DomainStrategy directDomainStrategy = options.DirectDomainStrategy;
		if ((directDomainStrategy == DomainStrategy.Ipv6Only || directDomainStrategy == DomainStrategy.PreferIpv6) ? true : false)
		{
			return Strategy(directDomainStrategy);
		}
		if (options.Mode != TunnelMode.Tun)
		{
			return Strategy(directDomainStrategy);
		}
		return "ipv4_only";
	}

	private static JsonObject WithFakeDns(JsonObject dns, VpnOptions options)
	{
		AddFakeDns(dns, options);
		return dns;
	}

	private static void AddFakeDns(JsonObject dns, VpnOptions options)
	{
		if (options.FakeDns && options.Mode == TunnelMode.Tun)
		{
			if (dns["servers"] is JsonArray jsonArray)
			{
				jsonArray.Add(new JsonObject
				{
					["tag"] = "fake",
					["type"] = "fakeip",
					["inet4_range"] = "198.18.0.0/15"
				});
			}
			JsonObject jsonObject = new JsonObject();
			InlineArray2<JsonNode> buffer = default;
			buffer[0] = "A";
			buffer[1] = "AAAA";
			jsonObject["query_type"] = new JsonArray(buffer);
			jsonObject["server"] = "fake";
			dns["rules"] = new JsonArray((JsonNode)jsonObject);
			dns["independent_cache"] = true;
		}
	}

	private static string Strategy(DomainStrategy strategy)
	{
		return strategy switch
		{
			DomainStrategy.Ipv4Only => "ipv4_only", 
			DomainStrategy.Ipv6Only => "ipv6_only", 
			DomainStrategy.PreferIpv6 => "prefer_ipv6", 
			_ => "prefer_ipv4", 
		};
	}

	private static JsonArray BuildInbounds(VpnOptions options)
	{
		if (options.Mode == TunnelMode.Tun)
		{
			return new JsonArray
			{
				new JsonObject
				{
					["type"] = "tun",
					["tag"] = "tun-in",
					["interface_name"] = TunInterfaceName,
					["address"] = new JsonArray("172.19.0.1/30", "fdfe:dcba:9876::1/126"),
            ["mtu"] = 1400,
					["auto_route"] = true,
                    ["route_exclude_address"] = new JsonArray(options.TunnelRouteExclusions.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
					["strict_route"] = true,
					["stack"] = "gvisor",
					["sniff"] = true
				}
			};
		}
		return new JsonArray
		{
			new JsonObject
			{
				["type"] = "mixed",
				["tag"] = "socks-in",
				["listen"] = options.ListenAddress,
				["listen_port"] = options.SocksPort,
				["sniff"] = true
			},
			new JsonObject
			{
				["type"] = "mixed",
				["tag"] = "http-in",
				["listen"] = options.ListenAddress,
				["listen_port"] = options.HttpPort,
				["sniff"] = true
			}
		};
	}

	private static JsonObject BuildRoute(VpnOptions options, VpnServer server)
	{
		JsonArray jsonArray = new JsonArray();
		JsonArray jsonArray2 = new JsonArray();
		if (options.Mode == TunnelMode.Tun)
		{
			jsonArray.Add(new JsonObject
			{
				["port"] = 53,
				["action"] = "hijack-dns"
			});
		}
		IReadOnlyList<string> readOnlyList = ContentFilter.AllowedFor(options.ContentFilter);
		if (readOnlyList.Count > 0)
		{
			JsonArray jsonArray3 = new JsonArray();
			foreach (string item in readOnlyList)
			{
				jsonArray3.Add(item);
			}
			jsonArray.Add(new JsonObject
			{
				["domain_suffix"] = jsonArray3,
				["outbound"] = "proxy"
			});
		}
		if (options.ContentFilter != ContentFilterCategories.None)
		{
			jsonArray2.Add(new JsonObject
			{
				["type"] = "local",
				["tag"] = "blocked",
				["format"] = "source",
				["path"] = options.EffectiveRuleSetPath
			});
			jsonArray.Add(new JsonObject
			{
				["rule_set"] = new JsonArray((JsonNode?)"blocked"),
				["outbound"] = "block"
			});
		}
		if (options.RouteIranDirect)
		{
			JsonArray jsonArray4 = new JsonArray();
			foreach (string domain in IranRoutes.Domains)
			{
				jsonArray4.Add(domain);
			}
			if (jsonArray4.Count > 0)
			{
				jsonArray.Add(new JsonObject
				{
					["domain_suffix"] = jsonArray4,
					["outbound"] = "direct"
				});
			}
			JsonArray jsonArray5 = new JsonArray();
			foreach (string network in IranRoutes.Networks)
			{
				jsonArray5.Add(network);
			}
			if (jsonArray5.Count > 0)
			{
				jsonArray.Add(new JsonObject
				{
					["ip_cidr"] = jsonArray5,
					["outbound"] = "direct"
				});
			}
		}
		if (options.SplitTunnelBypassSites.Count > 0)
		{
			JsonArray jsonArray6 = new JsonArray();
			foreach (string splitTunnelBypassSite in options.SplitTunnelBypassSites)
			{
				jsonArray6.Add(splitTunnelBypassSite);
			}
			jsonArray.Add(new JsonObject
			{
				["domain_suffix"] = jsonArray6,
				["outbound"] = "direct"
			});
		}
		if (options.Mode == TunnelMode.Tun && options.SplitTunnelBypassApps.Count > 0)
		{
			JsonArray jsonArray7 = new JsonArray();
			foreach (string splitTunnelBypassApp in options.SplitTunnelBypassApps)
			{
				jsonArray7.Add(splitTunnelBypassApp);
			}
			jsonArray.Add(new JsonObject
			{
				["process_name"] = jsonArray7,
				["outbound"] = "direct"
			});
		}
        bool wireGuard = server.Protocol == VpnProtocol.WireGuard;
        if (wireGuard)
        {
            var allowedSubnets = Transport(server, "allowed_ips", "").Split(',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(prefix => prefix is not ("0.0.0.0/0" or "::/0")).ToArray();
            if (allowedSubnets.Length > 0) jsonArray.Add(new JsonObject
            {
                ["ip_cidr"] = new JsonArray(allowedSubnets.Select(prefix => (JsonNode?)JsonValue.Create(prefix)).ToArray()),
                ["outbound"] = "proxy"
            });
        }
		jsonArray.Add(new JsonObject
		{
			["ip_is_private"] = true,
			["outbound"] = "direct"
		});
        if (!wireGuard || !WireGuardSupportsIpv6(server))
            jsonArray.Add(new JsonObject { ["ip_version"] = 6, ["outbound"] = "block" });
		JsonObject jsonObject = new JsonObject
		{
			["rules"] = jsonArray,
			["find_process"] = options.TrackApplicationTraffic || options.SplitTunnelBypassApps.Count > 0,
			["final"] = "proxy",
			["auto_detect_interface"] = true,
			["default_domain_resolver"] = new JsonObject { ["server"] = wireGuard ? "remote" : "local" }
		};
		if (jsonArray2.Count > 0)
		{
			jsonObject["rule_set"] = jsonArray2;
		}
		return jsonObject;
	}

	public static string BuildBlockRuleSet(ContentFilterCategories categories)
	{
		IReadOnlyList<string> readOnlyList = ContentFilter.DomainsFor(categories);
		JsonArray jsonArray = new JsonArray();
		foreach (string item in readOnlyList)
		{
			jsonArray.Add(item);
		}
		return new JsonObject
		{
			["version"] = 3,
			["rules"] = new JsonArray((JsonNode)new JsonObject { ["domain_suffix"] = jsonArray })
		}.ToJsonString();
	}

	private static JsonObject BuildProxyOutbound(VpnServer server, VpnOptions options)
	{
		JsonObject jsonObject = new JsonObject
		{
			["tag"] = "proxy",
			["server"] = string.IsNullOrWhiteSpace(options.ResolvedServerAddress) ? server.Host : options.ResolvedServerAddress,
			["server_port"] = server.Port
		};
        if (UseSystemBootstrapDns(options))
            jsonObject["domain_resolver"] = "bootstrap";
        if (options.Mode == TunnelMode.Tun && !string.IsNullOrEmpty(options.TransportInterface))
            jsonObject["bind_interface"] = options.TransportInterface;

		switch (server.Protocol)
		{
		case VpnProtocol.VLess:
			jsonObject["type"] = "vless";
			jsonObject["uuid"] = server.Credential;
			ApplyVlessFlow(jsonObject, server);
			break;
		case VpnProtocol.V2Ray:
			// A bare v2ray:// link is either a VMess or a VLESS endpoint; the
			// parser records which one in the v2ray_kind transport hint.
			if (Transport(server, "v2ray_kind", "vless").Equals("vmess", StringComparison.OrdinalIgnoreCase))
			{
				jsonObject["type"] = "vmess";
				jsonObject["uuid"] = server.Credential;
				jsonObject["security"] = Transport(server, "encryption", "auto");
				jsonObject["alter_id"] = ParseInt(Transport(server, "alterId", "0"));
			}
			else
			{
				jsonObject["type"] = "vless";
				jsonObject["uuid"] = server.Credential;
				ApplyVlessFlow(jsonObject, server);
			}
			break;
		case VpnProtocol.VMess:
			jsonObject["type"] = "vmess";
			jsonObject["uuid"] = server.Credential;
			jsonObject["security"] = Transport(server, "encryption", "auto");
			jsonObject["alter_id"] = ParseInt(Transport(server, "alterId", "0"));
			break;
		case VpnProtocol.Trojan:
			jsonObject["type"] = "trojan";
			jsonObject["password"] = server.Credential;
			break;
		case VpnProtocol.Shadowsocks:
			jsonObject["type"] = "shadowsocks";
			jsonObject["method"] = Transport(server, "method", "aes-256-gcm");
			jsonObject["password"] = server.Credential;
			break;
		case VpnProtocol.WireGuard:
			jsonObject["type"] = "wireguard";
			ApplyWireGuardFields(jsonObject, server);
			return jsonObject;
		case VpnProtocol.Hysteria2:
			jsonObject["type"] = "hysteria2";
			jsonObject["password"] = FirstNonEmpty(server.Credential, Transport(server, "password", string.Empty));
			ApplyRequiredTls(jsonObject, server, options);
			ApplyObfs(jsonObject, server);
			ApplyBandwidth(jsonObject, server);
			return jsonObject;
		case VpnProtocol.SSH:
			jsonObject["type"] = "ssh";
			ApplySshCredentials(jsonObject, server);
			return jsonObject;
		case VpnProtocol.Socks5:
			jsonObject["type"] = "socks";
			jsonObject["version"] = "5";
			string socksUser = FirstNonEmpty(Transport(server, "username", string.Empty), Transport(server, "user", string.Empty));
			string socksPassword = FirstNonEmpty(Transport(server, "password", string.Empty), Transport(server, "passwd", string.Empty));
			if (!string.IsNullOrWhiteSpace(socksUser)) jsonObject["username"] = socksUser;
			if (!string.IsNullOrWhiteSpace(socksPassword)) jsonObject["password"] = socksPassword;
			return jsonObject;
		case VpnProtocol.Tuic:
			jsonObject["type"] = "tuic";
			ApplyTuicCredentials(jsonObject, server);
			jsonObject["congestion_control"] = Transport(server, "congestion_control", "bbr");
			jsonObject["udp_relay_mode"] = Transport(server, "udp_relay_mode", "native");
			string overStream = Transport(server, "udp_over_stream", string.Empty);
			if (!string.IsNullOrWhiteSpace(overStream))
			{
				jsonObject["udp_over_stream"] = overStream.Equals("true", StringComparison.OrdinalIgnoreCase) || overStream == "1";
			}
			ApplyRequiredTls(jsonObject, server, options);
			return jsonObject;
		default:
			throw new VpnException(VpnErrorCode.UnsupportedProtocol, $"No sing-box outbound is defined for protocol {server.Protocol}.");
		}
		ApplyTls(jsonObject, server, options);
		ApplyTransport(jsonObject, server);
		return jsonObject;
	}

	private static JsonObject BuildWireGuardEndpoint(VpnServer server, VpnOptions options)
	{
		JsonObject peer = new JsonObject
		{
			["address"] = string.IsNullOrWhiteSpace(options.ResolvedServerAddress) ? server.Host : options.ResolvedServerAddress,
			["port"] = server.Port,
			["public_key"] = FirstNonEmpty(Transport(server, "public_key", string.Empty), Transport(server, "publickey", string.Empty), Transport(server, "peer_public_key", string.Empty), Transport(server, "pubkey", string.Empty))
		};
		string preshared = FirstNonEmpty(Transport(server, "preshared_key", string.Empty), Transport(server, "presharedkey", string.Empty), Transport(server, "pre_shared_key", string.Empty));
		if (!string.IsNullOrWhiteSpace(preshared))
		{
			peer["pre_shared_key"] = preshared;
		}
		peer["allowed_ips"] = AddressList(Transport(server, "allowed_ips", string.Empty), "0.0.0.0/0,::/0");
		string keepAlive = Transport(server, "persistent_keepalive_interval", string.Empty);
		peer["persistent_keepalive_interval"] = (int.TryParse(keepAlive, out int parsedKeepAlive) ? parsedKeepAlive : 25);
		JsonObject endpoint = new JsonObject
		{
			["type"] = "wireguard",
			["tag"] = "proxy",
			["address"] = AddressList(FirstNonEmpty(Transport(server, "address", string.Empty), Transport(server, "ip", string.Empty), Transport(server, "local_address", string.Empty)), "10.0.0.2/32"),
			["private_key"] = FirstNonEmpty(Transport(server, "private_key", string.Empty), Transport(server, "privatekey", string.Empty), server.Credential),
			["peers"] = new JsonArray((JsonNode)peer)
		};
        endpoint["domain_resolver"] = UseSystemBootstrapDns(options) ? "bootstrap" : "local";
        string effectiveHost = string.IsNullOrWhiteSpace(options.ResolvedServerAddress) ? server.Host : options.ResolvedServerAddress;
        string bind = IPAddress.TryParse(effectiveHost, out var endpointAddress) && IPAddress.IsLoopback(endpointAddress)
            ? options.LoopbackInterface : options.TransportInterface;
        if (!string.IsNullOrWhiteSpace(bind)) endpoint["bind_interface"] = bind;
		int mtu = ParseInt(Transport(server, "mtu", string.Empty));
		endpoint["mtu"] = ((mtu >= 576 && mtu <= 9000) ? mtu : 1408);
        if (int.TryParse(Transport(server, "listen_port", string.Empty), out int listenPort)) endpoint["listen_port"] = listenPort;
		string reserved = Transport(server, "reserved", string.Empty);
		if (!string.IsNullOrWhiteSpace(reserved))
		{
			JsonArray reservedValues = new JsonArray();
			string[] parts = reserved.Split(',', StringSplitOptions.RemoveEmptyEntries);
			foreach (string part in parts)
			{
				reservedValues.Add(ParseInt(part.Trim()));
			}
			if (reservedValues.Count == 3)
			{
				peer["reserved"] = reservedValues;
			}
		}
		return endpoint;
	}

	private static void ApplyWireGuardFields(JsonObject outbound, VpnServer server)
	{
		outbound["private_key"] = FirstNonEmpty(Transport(server, "private_key", string.Empty), Transport(server, "privatekey", string.Empty), server.Credential);
		outbound["peer_public_key"] = FirstNonEmpty(Transport(server, "public_key", string.Empty), Transport(server, "publickey", string.Empty), Transport(server, "peer_public_key", string.Empty), Transport(server, "pubkey", string.Empty));
		string preshared = FirstNonEmpty(Transport(server, "preshared_key", string.Empty), Transport(server, "presharedkey", string.Empty), Transport(server, "pre_shared_key", string.Empty));
		if (!string.IsNullOrWhiteSpace(preshared))
		{
			outbound["pre_shared_key"] = preshared;
		}
		string localKey = FirstNonEmpty(Transport(server, "local_key", string.Empty), Transport(server, "localkey", string.Empty));
		if (!string.IsNullOrWhiteSpace(localKey))
		{
			outbound["local_key"] = localKey;
		}
		outbound["local_address"] = AddressList(FirstNonEmpty(Transport(server, "address", string.Empty), Transport(server, "ip", string.Empty), Transport(server, "local_address", string.Empty)), "10.0.0.2/32");
		string reserved = Transport(server, "reserved", string.Empty);
		if (!string.IsNullOrWhiteSpace(reserved))
		{
			JsonArray reservedValues = new JsonArray();
			string[] parts = reserved.Split(',', StringSplitOptions.RemoveEmptyEntries);
			foreach (string part in parts)
			{
				reservedValues.Add(ParseInt(part.Trim()));
			}
			if (reservedValues.Count == 3)
			{
				outbound["reserved"] = reservedValues;
			}
		}
		int mtu = ParseInt(Transport(server, "mtu", string.Empty));
		outbound["mtu"] = ((mtu >= 576 && mtu <= 9000) ? mtu : 1408);
		string keepAlive = Transport(server, "persistent_keepalive_interval", string.Empty);
		if (!string.IsNullOrWhiteSpace(keepAlive))
		{
			outbound["persistent_keepalive_interval"] = ParseInt(keepAlive);
		}
		outbound["network"] = "udp";
	}

	private static JsonArray AddressList(string value, string fallback)
	{
		string source = (string.IsNullOrWhiteSpace(value) ? fallback : value);
		JsonArray jsonArray = new JsonArray();
		string[] parts = source.Split(',', StringSplitOptions.RemoveEmptyEntries);
		foreach (string part in parts)
		{
			string trimmed = part.Trim();
			if (trimmed.Length > 0)
			{
				jsonArray.Add(trimmed);
			}
		}
		if (jsonArray.Count == 0)
		{
			jsonArray.Add(fallback);
		}
		return jsonArray;
	}

	private static void ApplyObfs(JsonObject outbound, VpnServer server)
	{
		string password = Transport(server, "obfs-password", string.Empty);
		if (string.IsNullOrWhiteSpace(password))
		{
			return;
		}
		string type = FirstNonEmpty(Transport(server, "obfs", string.Empty), "salamander");
		outbound["obfs"] = new JsonObject
		{
			["type"] = type,
			["password"] = password
		};
	}

	private static void ApplyBandwidth(JsonObject outbound, VpnServer server)
	{
		int up = ParseInt(Transport(server, "upmbps", string.Empty));
		if (up <= 0)
		{
			up = ParseInt(Transport(server, "up_mbps", string.Empty));
		}
		int down = ParseInt(Transport(server, "downmbps", string.Empty));
		if (down <= 0)
		{
			down = ParseInt(Transport(server, "down_mbps", string.Empty));
		}
		if (up > 0)
		{
			outbound["up_mbps"] = up;
		}
		if (down > 0)
		{
			outbound["down_mbps"] = down;
		}
	}

	private static void ApplyTuicCredentials(JsonObject outbound, VpnServer server)
	{
		string uuid = FirstNonEmpty(Transport(server, "uuid", string.Empty), Transport(server, "id", string.Empty));
		string password = FirstNonEmpty(Transport(server, "password", string.Empty), Transport(server, "passwd", string.Empty));
		string credential = server.Credential ?? string.Empty;
		int separator = credential.IndexOf(':', StringComparison.Ordinal);
		if (separator > 0)
		{
			if (string.IsNullOrWhiteSpace(uuid))
			{
				uuid = credential.Substring(0, separator);
			}
			if (string.IsNullOrWhiteSpace(password))
			{
				password = credential.Substring(separator + 1);
			}
		}
		else if (string.IsNullOrWhiteSpace(uuid))
		{
			uuid = credential;
		}
		outbound["uuid"] = uuid;
		outbound["password"] = password;
	}

	private static void ApplySshCredentials(JsonObject outbound, VpnServer server)
	{
		string text = FirstNonEmpty(Transport(server, "user", string.Empty), Transport(server, "username", string.Empty));
		string password = FirstNonEmpty(Transport(server, "password", string.Empty), Transport(server, "passwd", string.Empty));
		string credential = server.Credential ?? string.Empty;
		int separator = credential.IndexOf(':', StringComparison.Ordinal);
		if (separator > 0)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				text = credential.Substring(0, separator);
			}
			if (string.IsNullOrWhiteSpace(password))
			{
				password = credential.Substring(separator + 1);
			}
		}
		else if (string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(credential))
		{
			text = credential;
		}
		outbound["user"] = text;
		string privateKey = FirstNonEmpty(Transport(server, "private_key", string.Empty), Transport(server, "privatekey", string.Empty));
		if (!string.IsNullOrWhiteSpace(privateKey))
		{
			outbound["private_key"] = privateKey;
			string passphrase = FirstNonEmpty(Transport(server, "private_key_passphrase", string.Empty), Transport(server, "passphrase", string.Empty));
			if (!string.IsNullOrWhiteSpace(passphrase))
			{
				outbound["private_key_passphrase"] = passphrase;
			}
		}
		else if (!string.IsNullOrWhiteSpace(password))
		{
			outbound["password"] = password;
		}
		string hostKey = FirstNonEmpty(Transport(server, "host_key", string.Empty), Transport(server, "hostkey", string.Empty));
		if (!string.IsNullOrWhiteSpace(hostKey))
		{
			outbound["host_key"] = new JsonArray((JsonNode?)hostKey);
		}
		outbound["client_version"] = Transport(server, "client_version", "SSH-2.0-OpenSSH_9.6");
	}

	private static void ApplyRequiredTls(JsonObject outbound, VpnServer server, VpnOptions options)
	{
		string serverName = FirstNonEmpty(Transport(server, "sni", string.Empty), Transport(server, "peer", string.Empty), Transport(server, "host", string.Empty), server.Host);
		JsonObject tls = new JsonObject
		{
			["enabled"] = true,
			["server_name"] = serverName,
			["insecure"] = (options.AllowInsecure || IsTruthy(Transport(server, "insecure", string.Empty)) || IsTruthy(Transport(server, "allowinsecure", string.Empty)))
		};
		string alpn = Transport(server, "alpn", string.Empty);
		if (!string.IsNullOrWhiteSpace(alpn))
		{
			JsonArray jsonArray = new JsonArray();
			string[] parts = alpn.Split(',', StringSplitOptions.RemoveEmptyEntries);
			foreach (string part in parts)
			{
				jsonArray.Add(part.Trim());
			}
			if (jsonArray.Count > 0)
			{
				tls["alpn"] = jsonArray;
			}
		}
		outbound["tls"] = tls;
	}

	private static bool IsTruthy(string value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}
		if (!value.Equals("true", StringComparison.OrdinalIgnoreCase))
		{
			return value == "1";
		}
		return true;
	}

	private static void ApplyVlessFlow(JsonObject outbound, VpnServer server)
	{
		string text = Transport(server, "flow", string.Empty);
		string text2 = Transport(server, "security", "none");
		if (!string.IsNullOrWhiteSpace(text) && (text2.Equals("tls", StringComparison.OrdinalIgnoreCase) || text2.Equals("reality", StringComparison.OrdinalIgnoreCase)))
		{
			outbound["flow"] = text;
		}
	}

	private static void ApplyTls(JsonObject outbound, VpnServer server, VpnOptions options)
	{
		string text = Transport(server, "security", "none");
		if (text.Equals("none", StringComparison.OrdinalIgnoreCase) || text.Length == 0)
		{
			return;
		}
		string text2 = FirstNonEmpty(Transport(server, "sni", string.Empty), Transport(server, "peer", string.Empty), Transport(server, "host", string.Empty), server.Host);
		JsonObject jsonObject = new JsonObject
		{
			["enabled"] = true,
			["server_name"] = text2,
			["insecure"] = options.AllowInsecure || IsTruthy(Transport(server, "insecure", string.Empty)) || IsTruthy(Transport(server, "allowinsecure", string.Empty))
		};
		string text3 = Transport(server, "alpn", string.Empty);
		if (!string.IsNullOrWhiteSpace(text3))
		{
			JsonArray jsonArray = new JsonArray();
			string[] array = text3.Split(',', StringSplitOptions.RemoveEmptyEntries);
			foreach (string text4 in array)
			{
				jsonArray.Add(text4.Trim());
			}
			if (jsonArray.Count > 0)
			{
				jsonObject["alpn"] = jsonArray;
			}
		}
		string text5 = Transport(server, "fp", string.Empty);
		if (!string.IsNullOrWhiteSpace(text5) && !text5.Equals("unsafe", StringComparison.OrdinalIgnoreCase))
		{
			jsonObject["utls"] = new JsonObject
			{
				["enabled"] = true,
				["fingerprint"] = text5
			};
		}
		if (text.Equals("reality", StringComparison.OrdinalIgnoreCase))
		{
			string text6 = Transport(server, "pbk", string.Empty);
			if (!string.IsNullOrWhiteSpace(text6))
			{
				jsonObject["reality"] = new JsonObject
				{
					["enabled"] = true,
					["public_key"] = text6,
					["short_id"] = Transport(server, "sid", string.Empty)
				};
			}
		}
		outbound["tls"] = jsonObject;
	}

	private static void ApplyTransport(JsonObject outbound, VpnServer server)
	{
		switch (Transport(server, "type", "tcp").ToLowerInvariant())
		{
        case "tcp": case "raw": case "none": return;
		case "ws":
		{
			JsonObject jsonObject = new JsonObject();
			jsonObject["type"] = "ws";
			jsonObject["path"] = FirstNonEmpty(Transport(server, "path", string.Empty), "/");
			JsonObject jsonObject3 = jsonObject;
			string text2 = Transport(server, "host", string.Empty);
			if (!string.IsNullOrWhiteSpace(text2))
			{
				jsonObject3["headers"] = new JsonObject { ["Host"] = text2 };
			}
			outbound["transport"] = jsonObject3;
			break;
		}
		case "grpc":
			outbound["transport"] = new JsonObject
			{
				["type"] = "grpc",
				["service_name"] = Transport(server, "serviceName", string.Empty)
			};
			break;
		case "http":
		case "h2":
		{
			JsonObject jsonObject = new JsonObject();
			jsonObject["type"] = "http";
			jsonObject["path"] = FirstNonEmpty(Transport(server, "path", string.Empty), "/");
			JsonObject jsonObject2 = jsonObject;
			string text = Transport(server, "host", string.Empty);
			if (!string.IsNullOrWhiteSpace(text))
			{
				jsonObject2["host"] = new JsonArray((JsonNode?)text);
			}
			outbound["transport"] = jsonObject2;
			break;
		}
        default:
            throw new VpnException(VpnErrorCode.UnsupportedProtocol, "This transport is not supported by the selected core: " + Transport(server, "type", "tcp"));
		}
	}

	private static string Transport(VpnServer server, string key, string fallback)
	{
		if (!server.Transport.TryGetValue(key, out string value) || string.IsNullOrWhiteSpace(value))
		{
			return fallback;
		}
		return value;
	}

	private static string FirstNonEmpty(params string[] candidates)
	{
		foreach (string text in candidates)
		{
			if (!string.IsNullOrWhiteSpace(text))
			{
				return text;
			}
		}
		return string.Empty;
	}

	private static int ParseInt(string value)
	{
		if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			return 0;
		}
		return result;
	}
}
