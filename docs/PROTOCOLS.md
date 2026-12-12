# Windows protocol and feature status — 0.9.20

“Native” here means configuration generation and engine integration exist. It does not mean a live service has been verified in this preview.

| Protocol / transport | Proxy | Whole system | Implementation |
| --- | --- | --- | --- |
| VLESS / VMess TCP, WebSocket, gRPC | Native | Native | sing-box; Xray selected for its required transports |
| VLESS Reality + Vision | Native | Native | Reality key, short ID and Vision flow retained |
| VLESS / VMess / Trojan XHTTP | Native | Bridged | Xray transport + sing-box adapter in whole-system mode |
| VLESS Encryption | Native | Bridged | Xray, subject to the bundled version and server parameters |
| Trojan TLS | Native | Native | sing-box; Xray for XHTTP or optional fragmentation |
| Shadowsocks | Native | Native | sing-box; cipher support depends on the core |
| Hysteria2 / TUIC | Native | Native | sing-box QUIC support |
| WireGuard links / .conf | Native | Native | sing-box endpoint representation; endpoint country cannot always be inferred |
| SSH | Native | Native | sing-box SSH outbound, password or private-key options; core compatibility requires manual verification |
| OpenVPN | External export only | Process-managed TUN | Imports/exports full `.ovpn`; whole-system mode launches a local OpenVPN Community CLI process and manages its TUN startup/shutdown. Bundles the free client and TAP driver with automatic prerequisite installation; administrator rights are required; System Proxy mode is unavailable |
| OpenConnect / AnyConnect | External export only | External export only | Import aliases map to the existing Cisco profile exporter; no bundled OpenConnect process |
| IKEv2 / SSTP | External export only | External export only | Exporters exist; native Windows RAS lifecycle is not integrated |
| Hysteria v1 | Unsupported | Unsupported | Must not be silently converted to Hysteria2 |
| DNSTT over DoH | Native | Native | Builds the pinned upstream client from source; a 64-character hex server public key and delegated domain are required. Free HTTPS resolver default; SSH or SOCKS5 bridge through sing-box |
| MasterDNS / MasterDnsVPN | Not integrated | Not integrated | Identified as masterking32/MasterDnsVPN: a separate DNS tunnel protocol with ARQ, not a DNSTT alias; needs its own pinned adapter |

## Features

- TLS fragmentation: opt-in for supported VLESS/VMess/Trojan TLS connections, using an actual Xray fragmentation outbound. It may slow connections. It is not a universal unblocking guarantee.
- Ads/malware/adult filtering: existing local domain/rule lists. It cannot remove all in-app or first-party video advertising.
- Iran direct routing: existing rule-based routing; it does not guarantee an ISP billing category or price.
- “Unlocker” / sanctions bypass: depends on the exit server, routing and the target service; no universal unlock mode is claimed.
- Manual selection and automatic best server: an explicit Best action measures a shortlist of up to three candidates using real HTTP response and a download sample (up to 1 MiB each). Fresh verified throughput is preferred. Core startup failures can try another candidate. This is an estimate, not guaranteed maximum throughput.
- Exclusive client closure is independent from the TUN kill switch. It closes recognised clients/owned helper processes when enabled, without deleting adapters or resetting Windows networking. Unknown clients, independent tunnel services and inaccessible elevated processes may remain active.

## DNSTT setup and runtime

Use a `dnstt://` entry with `pubkey`, optional HTTPS `resolver`, and `service=ssh` or `service=socks5`. SSH also requires `ssh_user` and either `ssh_password` or a local `ssh_key_file` path. The link contains the server's **public key only**. Nexora starts the DNSTT client on a loopback TCP port and sends that stream through the selected SSH or SOCKS5 outbound; its whole-system path is carried by the normal sing-box TUN. DNS tunnel throughput and reachability vary by resolver and server; no public test server or private key is bundled.

## OpenVPN setup and runtime

OpenVPN imports preserve the full profile, inline certificates, TLS options and routes. Profiles that invoke local scripts/plugins or define their own management interface are blocked for in-app use. Self-contained inline certificates or absolute certificate paths are required; relative external files are rejected. When an `auth-user-pass` directive has no file argument, Nexora writes credentials to a short-lived file in its application data directory and removes it when the process stops. Exported profiles do not include account passwords.

Nexora 0.9.23 bundles the unmodified official OpenVPN Community 2.7.10-I001 installers for both Windows architectures, pinned by SHA-256 and checked for the OpenVPN publisher signature during acquisition. Full setup installs the CLI and TAP driver; existing installations prepare them at first OpenVPN connection. No separate manual client or adapter setup is needed. Windows still requires a signed virtual network driver and administrator permission. Nexora waits for OpenVPN tunnel initialization and stops it through a password-protected loopback management channel. System Proxy mode and Nexora kill-switch/split-routing integration are unavailable for this engine; OpenVPN profile/server routes and DNS options govern traffic. A full-system provider profile should supply redirect-gateway and appropriate DNS options. A driver restart requirement is reported without restarting Windows automatically.

## Work for future clients

OpenConnect, IKEv2 and SSTP still require an engine adapter or native Windows RAS lifecycle. MasterDNS needs its own protocol implementation and pinned engine; it is not DNSTT. Adding a menu label or parsing a URI is not sufficient.

Android feature parity must be implemented against Android `VpnService`, its foreground-service and lifecycle rules, and the Android build of the chosen core. Windows registry proxy logic, firewall commands and process closure must not be ported to Android. See the Android handoff for the supported shared preference schema.


## MasterDNS investigation

The upstream [MasterDnsVPN project](https://github.com/masterking32/MasterDnsVPN) describes a custom DNS tunnel carrying TCP and providing a local SOCKS proxy; its protocol differs from DNSTT. [Hiddify documents its own library integration](https://hiddify.com/core/features/protocols/masterdns/). That integration is not present in Nexora's pinned sing-box/Xray binaries. No MasterDNS binary was downloaded or run for this release; upstream performance claims were not measured.

## Portable Nexora transfer

Selected original configurations and subscription URLs transfer through QR, a self-contained `nexora://import?v=1&data=...` link or `.nexora` JSON file. Devices can use different networks. This is an additive snapshot import, not continuous cloud sync. Opening a transfer never connects a VPN.

Pinned Xray 26.11.9 rejects `allowInsecure=true`. TLS certificate pin/name fields (`pcs`/`vcn`) are retained and select Xray. An insecure-only Xray configuration fails before launch with an actionable error; Nexora never silently trusts a fetched certificate. sing-box retains explicit per-config insecure preferences. See [Xray TLS documentation](https://xtls.github.io/en/config/transports/tls.html).

## Fast system proxy and honest quality status

Manual System Proxy activates after the local core listener is ready. Internet verification runs in the background and never tears down that proxy solely because probes fail. The UI distinguishes Proxy ready from verified internet traffic. Real core/configuration/port failures still stop startup. Whole-system TUN verification is unchanged.

Bulk TCP checks are labelled TCP, and do not imply tunnel performance. Clicking a row's measurement action runs an isolated local core, measures HTTP time to first response byte and a bounded download sample, and displays throughput separately. A slow download receives poor quality even when latency is low. The active core's config and Windows proxy/DNS/firewall are not changed by that measurement.

## Verified scope on 2026-12-12

- Real isolated TLS handshakes and HTTP traffic: VLESS, VMess and Trojan through sing-box and Xray; TUIC and Hysteria2 through sing-box on x64/x86.
- Configuration generation, import round trips and pinned core syntax checks: SSH, Shadowsocks, WireGuard and other documented native paths. These checks do not establish internet interoperability.
- OpenVPN: real loopback TLS peer authentication, Windows TAP initialization, encrypted IP packet transfer, protected management shutdown and temporary credential cleanup were checked through the Nexora engine. No public provider OpenVPN configuration was available to verify internet access. Its isolated System Proxy ping is unavailable. SSH and DNSTT end-to-end server connections remain unverified.
- IKEv2, SSTP and Cisco/AnyConnect remain export-only; they are not integrated connection engines.
- TUIC and Hysteria2 accept links/files and existing configuration edits. They are omitted from the manual-add selector in 0.9.20.
- The list ping launches an isolated proxy core sequentially. Its first result includes core/DNS/TLS preparation time before a measured HTTPS response; this startup delay is not the reported latency. A newer verified connected measurement now replaces a previous failed/untested result for the same server. A failed earlier list test and a later successful connection can also reflect changed network conditions.
