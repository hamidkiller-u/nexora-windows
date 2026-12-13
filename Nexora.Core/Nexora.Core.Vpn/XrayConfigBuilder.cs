using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nexora.Core.Configuration;
using Nexora.Core.Errors;
using Nexora.Core.Models;

namespace Nexora.Core.Vpn;

public static class XrayConfigBuilder
{
	private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	public static string Build(VpnServer server, VpnOptions options)
	{
		ArgumentNullException.ThrowIfNull(server, "server");
		ArgumentNullException.ThrowIfNull(options, "options");
		if (options.Mode == TunnelMode.Tun)
		{
			throw new VpnException(VpnErrorCode.UnsupportedProtocol, "\"" + server.Name + "\" can only run on the Xray core, which has no TUN support. Switch to proxy mode, or choose a server that works with sing-box.");
		}
		JsonObject jsonObject = new JsonObject { ["log"] = new JsonObject { ["loglevel"] = "warning" } };
		InlineArray3<JsonNode> buffer = default;
		buffer[0] = new JsonObject
		{
			["tag"] = "socks-in",
			["listen"] = options.ListenAddress,
			["port"] = options.SocksPort,
			["protocol"] = "socks",
			["settings"] = new JsonObject
			{
				["auth"] = "noauth",
				["udp"] = true
			},
			["sniffing"] = Sniffing()
		};
		buffer[1] = new JsonObject
		{
			["tag"] = "http-in",
			["listen"] = options.ListenAddress,
			["port"] = options.HttpPort,
			["protocol"] = "http",
			["sniffing"] = Sniffing()
		};
		buffer[2] = new JsonObject
		{
			["tag"] = "metrics-in",
			["listen"] = "127.0.0.1",
			["port"] = options.StatsPort,
			["protocol"] = "dokodemo-door",
			["settings"] = new JsonObject { ["address"] = "127.0.0.1" }
		};
		jsonObject["inbounds"] = new JsonArray(buffer);
		InlineArray3<JsonNode> buffer2 = default;
		buffer2[0] = BuildProxyOutbound(server, options);
		buffer2[1] = new JsonObject
		{
			["tag"] = "direct",
			["protocol"] = "freedom"
		};
		buffer2[2] = new JsonObject
		{
			["tag"] = "block",
			["protocol"] = "blackhole"
		};
		jsonObject["outbounds"] = new JsonArray(buffer2);
        if (options.FragmentTls && Transport(server, "security", "none").Equals("tls", StringComparison.OrdinalIgnoreCase))
        {
            jsonObject["outbounds"]![0]!["streamSettings"]!["sockopt"] = new JsonObject { ["dialerProxy"] = "fragment" };
            jsonObject["outbounds"]!.AsArray().Add(new JsonObject {
                ["tag"] = "fragment", ["protocol"] = "freedom",
                ["settings"] = new JsonObject { ["fragment"] = new JsonObject {
                    ["packets"] = "tlshello", ["length"] = "100-200", ["interval"] = "10-20" } }
            });
        }
		jsonObject["routing"] = BuildRouting(options);
		jsonObject["dns"] = BuildDns(options);
		jsonObject["stats"] = new JsonObject();
		jsonObject["metrics"] = new JsonObject { ["tag"] = "metrics-out" };
		jsonObject["policy"] = BuildPolicy(options);
		return jsonObject.ToJsonString(WriteOptions);
	}

	private static JsonObject BuildPolicy(VpnOptions options)
	{
		JsonObject value = new JsonObject
		{
			["statsOutboundUplink"] = true,
			["statsOutboundDownlink"] = true
		};
		return new JsonObject { ["system"] = value };
	}

	private static JsonObject BuildDns(VpnOptions options)
	{
		JsonObject jsonObject = new JsonObject();
		InlineArray2<JsonNode> buffer = default;
		buffer[0] = options.DirectDns;
		buffer[1] = "1.1.1.1";
		jsonObject["servers"] = new JsonArray(buffer);
		jsonObject["queryStrategy"] = QueryStrategy(options.DirectDomainStrategy);
		return jsonObject;
	}

	private static string QueryStrategy(DomainStrategy strategy)
	{
		return strategy switch
		{
			DomainStrategy.Ipv6Only => "UseIPv6", 
			DomainStrategy.PreferIpv6 => "UseIP", 
			_ => "UseIPv4", 
		};
	}

	private static JsonObject BuildRouting(VpnOptions options)
	{
		JsonArray jsonArray = new JsonArray
		{
			new JsonObject
			{
				["type"] = "field",
				["inboundTag"] = new JsonArray((JsonNode?)"metrics-in"),
				["outboundTag"] = "metrics-out"
			}
		};
		IReadOnlyList<string> readOnlyList = ContentFilter.AllowedFor(options.ContentFilter);
		if (readOnlyList.Count > 0)
		{
			JsonArray jsonArray2 = new JsonArray();
			foreach (string item in readOnlyList)
			{
				jsonArray2.Add("domain:" + item);
			}
			jsonArray.Add(new JsonObject
			{
				["type"] = "field",
				["domain"] = jsonArray2,
				["outboundTag"] = "proxy"
			});
		}
		IReadOnlyList<string> readOnlyList2 = ContentFilter.DomainsFor(options.ContentFilter);
		if (readOnlyList2.Count > 0)
		{
			JsonArray jsonArray3 = new JsonArray();
			foreach (string item2 in readOnlyList2)
			{
				jsonArray3.Add("domain:" + item2);
			}
			jsonArray.Add(new JsonObject
			{
				["type"] = "field",
				["domain"] = jsonArray3,
				["outboundTag"] = "block"
			});
		}
		if (options.RouteIranDirect)
		{
			JsonArray jsonArray4 = new JsonArray();
			foreach (string domain in IranRoutes.Domains)
			{
				jsonArray4.Add("domain:" + domain);
			}
			if (jsonArray4.Count > 0)
			{
				jsonArray.Add(new JsonObject
				{
					["type"] = "field",
					["domain"] = jsonArray4,
					["outboundTag"] = "direct"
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
					["type"] = "field",
					["ip"] = jsonArray5,
					["outboundTag"] = "direct"
				});
			}
		}
		if (options.SplitTunnelBypassSites.Count > 0)
		{
			JsonArray jsonArray6 = new JsonArray();
			foreach (string splitTunnelBypassSite in options.SplitTunnelBypassSites)
			{
				jsonArray6.Add("domain:" + splitTunnelBypassSite);
			}
			jsonArray.Add(new JsonObject
			{
				["type"] = "field",
				["domain"] = jsonArray6,
				["outboundTag"] = "direct"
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
				["type"] = "field",
				["process"] = jsonArray7,
				["outboundTag"] = "direct"
			});
		}
		JsonObject jsonObject = new JsonObject { ["type"] = "field" };
		InlineArray8<JsonNode> buffer = default;
		buffer[0] = "127.0.0.0/8";
		buffer[1] = "10.0.0.0/8";
		buffer[2] = "172.16.0.0/12";
		buffer[3] = "192.168.0.0/16";
		buffer[4] = "169.254.0.0/16";
		buffer[5] = "::1/128";
		buffer[6] = "fc00::/7";
		buffer[7] = "fe80::/10";
		jsonObject["ip"] = new JsonArray(buffer);
		jsonObject["outboundTag"] = "direct";
		jsonArray.Add(jsonObject);
		jsonArray.Add(new JsonObject
		{
			["type"] = "field",
			["ip"] = new JsonArray((JsonNode?)"::/0"),
			["outboundTag"] = "block"
		});
		return new JsonObject
		{
			["domainStrategy"] = "AsIs",
			["rules"] = jsonArray
		};
	}

	private static JsonObject Sniffing()
	{
		JsonObject jsonObject = new JsonObject { ["enabled"] = true };
		InlineArray2<JsonNode> buffer = default;
		buffer[0] = "http";
		buffer[1] = "tls";
		jsonObject["destOverride"] = new JsonArray(buffer);
		return jsonObject;
	}

	private static JsonObject BuildProxyOutbound(VpnServer server, VpnOptions options)
	{
		JsonObject jsonObject = new JsonObject { ["tag"] = "proxy" };
		switch (server.Protocol)
		{
		case VpnProtocol.VLess:
			jsonObject["protocol"] = "vless";
			jsonObject["settings"] = new JsonObject { ["vnext"] = new JsonArray((JsonNode)new JsonObject
			{
				["address"] = string.IsNullOrWhiteSpace(options.ResolvedServerAddress) ? server.Host : options.ResolvedServerAddress,
				["port"] = server.Port,
				["users"] = new JsonArray((JsonNode)BuildVlessUser(server))
			}) };
			break;
        case VpnProtocol.Trojan:
            jsonObject["protocol"] = "trojan";
            jsonObject["settings"] = new JsonObject { ["servers"] = new JsonArray(new JsonObject {
                ["address"] = string.IsNullOrWhiteSpace(options.ResolvedServerAddress) ? server.Host : options.ResolvedServerAddress, ["port"] = server.Port, ["password"] = server.Credential }) };
            break;
		case VpnProtocol.VMess:
			jsonObject["protocol"] = "vmess";
			jsonObject["settings"] = new JsonObject { ["vnext"] = new JsonArray((JsonNode)new JsonObject
			{
				["address"] = string.IsNullOrWhiteSpace(options.ResolvedServerAddress) ? server.Host : options.ResolvedServerAddress,
				["port"] = server.Port,
				["users"] = new JsonArray((JsonNode)new JsonObject
				{
					["id"] = server.Credential,
					["alterId"] = ParseInt(Transport(server, "alterId", "0")),
					["security"] = Transport(server, "encryption", "auto")
				})
			}) };
			break;
		default:
			throw new VpnException(VpnErrorCode.UnsupportedProtocol, $"The Xray core is used for VLESS, VMess and Trojan, not {server.Protocol}.");
		}
		jsonObject["streamSettings"] = BuildStreamSettings(server, options);
		return jsonObject;
	}

	private static JsonObject BuildVlessUser(VpnServer server)
	{
		JsonObject jsonObject = new JsonObject
		{
			["id"] = server.Credential,
			["encryption"] = Transport(server, "encryption", "none")
		};
		string text = Transport(server, "flow", string.Empty);
		if (!string.IsNullOrWhiteSpace(text))
		{
			jsonObject["flow"] = text;
		}
		return jsonObject;
	}

	private static JsonObject BuildStreamSettings(VpnServer server, VpnOptions options)
	{
		string text = Transport(server, "type", "tcp").ToLowerInvariant();
        if (text == "splithttp") text = "xhttp";
        if (text == "raw") text = "tcp";
        if (text is not ("tcp" or "ws" or "grpc" or "xhttp" or "httpupgrade" or "kcp"))
            throw new VpnException(VpnErrorCode.UnsupportedProtocol, "Unsupported Xray transport: " + text);
		string text2 = Transport(server, "security", "none").ToLowerInvariant();
		JsonObject jsonObject = new JsonObject
		{
			["network"] = text,
			["security"] = text2
		};
		if (!(text == "ws"))
		{
			if (text == "grpc")
			{
				jsonObject["grpcSettings"] = new JsonObject { ["serviceName"] = Transport(server, "serviceName", string.Empty) };
			}
			else if (text == "xhttp" || text == "splithttp")
			{
				JsonObject jsonObject4 = new JsonObject
				{
					["path"] = FirstNonEmpty(Transport(server, "path", string.Empty), "/")
				};
				string text5 = Transport(server, "host", string.Empty);
				if (!string.IsNullOrWhiteSpace(text5))
				{
					jsonObject4["host"] = text5;
				}
				string text6 = Transport(server, "mode", string.Empty);
				if (!string.IsNullOrWhiteSpace(text6))
				{
					jsonObject4["mode"] = text6;
				}
				string text7 = Transport(server, "extra", string.Empty);
				if (!string.IsNullOrWhiteSpace(text7))
				{
					try
					{
						if (JsonNode.Parse(text7) is JsonObject jsonObject5)
						{
							jsonObject4["extra"] = jsonObject5;
						}
					}
					catch (JsonException)
					{
					}
				}
				jsonObject["xhttpSettings"] = jsonObject4;
			}
            else if (text == "httpupgrade")
            {
                jsonObject["httpupgradeSettings"] = new JsonObject { ["host"] = Transport(server, "host", ""), ["path"] = Transport(server, "path", "/") };
            }
            else if (text == "kcp")
            {
                jsonObject["kcpSettings"] = new JsonObject { ["seed"] = Transport(server, "seed", ""),
                    ["header"] = new JsonObject { ["type"] = Transport(server, "headerType", "none") } };
            }
			else if (Transport(server, "headerType", "none").Equals("http", StringComparison.OrdinalIgnoreCase))
			{
				string text3 = Transport(server, "host", string.Empty);
				JsonObject jsonObject2 = new JsonObject { ["path"] = new JsonArray((JsonNode?)Transport(server, "path", "/")) };
				if (!string.IsNullOrWhiteSpace(text3))
				{
					jsonObject2["headers"] = new JsonObject { ["Host"] = new JsonArray((JsonNode?)text3) };
				}
				jsonObject["tcpSettings"] = new JsonObject { ["header"] = new JsonObject
				{
					["type"] = "http",
					["request"] = jsonObject2
				} };
			}
		}
		else
		{
			JsonObject jsonObject3 = new JsonObject { ["path"] = Transport(server, "path", "/") };
			string text4 = Transport(server, "host", string.Empty);
			if (!string.IsNullOrWhiteSpace(text4))
			{
				jsonObject3["headers"] = new JsonObject { ["Host"] = text4 };
			}
			jsonObject["wsSettings"] = jsonObject3;
		}
		ApplySecurity(jsonObject, server, options, text2);
		return jsonObject;
	}

	private static void ApplySecurity(JsonObject stream, VpnServer server, VpnOptions options, string security)
	{
		if ((security == "none" || (security != null && security.Length == 0)) ? true : false)
		{
			return;
		}
		string text = FirstNonEmpty(Transport(server, "sni", string.Empty), Transport(server, "peer", string.Empty), Transport(server, "host", string.Empty), server.Host);
		string text2 = Transport(server, "fp", string.Empty);
		if (security == "reality")
		{
			stream["realitySettings"] = new JsonObject
			{
				["serverName"] = text,
				["publicKey"] = Transport(server, "pbk", string.Empty),
				["shortId"] = Transport(server, "sid", string.Empty),
				["spiderX"] = Transport(server, "spx", "/"),
				["fingerprint"] = (string.IsNullOrWhiteSpace(text2) ? "chrome" : text2)
			};
			return;
		}
        string pin = FirstNonEmpty(Transport(server, "pcs", ""), Transport(server, "pinnedPeerCertSha256", ""));
        string verifyName = FirstNonEmpty(Transport(server, "vcn", ""), Transport(server, "verifyPeerCertByName", ""));
        bool insecure = options.AllowInsecure || new[] { "insecure", "allowinsecure" }.Any(key =>
            Transport(server, key, "").Equals("true", StringComparison.OrdinalIgnoreCase) || Transport(server, key, "") == "1");
        if (insecure && pin.Length == 0 && verifyName.Length == 0)
            throw new VpnException(VpnErrorCode.CertificatePinRequired, "This Xray version requires pcs or vcn instead of allowInsecure.");
		JsonObject jsonObject = new JsonObject { ["serverName"] = text };
        if (pin.Length > 0) jsonObject["pinnedPeerCertSha256"] = pin;
        if (verifyName.Length > 0) jsonObject["verifyPeerCertByName"] = verifyName;
		if (!string.IsNullOrWhiteSpace(text2))
		{
			jsonObject["fingerprint"] = text2;
		}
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
		stream["tlsSettings"] = jsonObject;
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
