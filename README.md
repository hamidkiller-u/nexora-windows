# Nexora Windows

A Windows client for managing proxy configurations and subscriptions, testing latency, and connecting through System Proxy or whole-system TUN.

[Download the latest release](https://github.com/hamidkiller-u/nexora-windows/releases/latest) · [Website](https://hamidgogoli.ir/?lang=en#windows-download) · [Persian documentation](README_fa.md)

## Download

**Current version: v0.9.24** · Windows 10 and 11

| Architecture | Installer |
| --- | --- |
| 64-bit Windows | [Nexora-Setup-0.9.24-x64.exe](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.24/Nexora-Setup-0.9.24-x64.exe) |
| 32-bit Windows | [Nexora-Setup-0.9.24-x86.exe](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.24/Nexora-Setup-0.9.24-x86.exe) |

Download an installer to use the app. The Code tab contains source code. The .NET desktop runtime and OpenVPN prerequisites are included with setup.

## Features

- Import individual configuration links, subscriptions, WireGuard and OpenVPN profiles, and supported Clash, sing-box and Xray configuration formats.
- Test individual servers or selected groups, see incremental ping results, cancel queued tests, and retain results across restarts.
- Sort servers by latency, name or original order. Browsing a different server preserves the active connection.
- Choose System Proxy or whole-system TUN and configure DNS, routing and application exceptions.
- Transfer selected configurations, groups or subscription links using QR, a link or a file.
- View subscription usage, expiry and provider titles when supplied, plus the last confirmed public IP.
- Choose themes and six server layouts; switch between English and Persian without closing the app.
- Receive verified in-app updates while retaining personal settings and configurations. Compatible upgrades download changed files.

## Get started

1. Install the package for your Windows architecture.
2. Import your own configuration or subscription.
3. Select a server and press Connect.

Nexora is a client; it does not include a VPN subscription or ready-to-use servers. OpenVPN requires whole-system mode and Windows administrator permission for its prerequisites. WireGuard profiles support one Interface and one Peer.

## Source and documentation

[Changes](CHANGELOG.md) · [Protocol support](docs/PROTOCOLS.md) · [Build guide](docs/BUILD.md) · [Report an issue](https://github.com/hamidkiller-u/nexora-windows/issues/new)

Source files and build scripts are provided in this repository. Compiled installers are distributed through Releases. Promotional videos, posters and screenshots are hosted separately on the website.

The project owner has not selected a source-code licence. Third-party components retain their own licences; see [third-party notices](THIRD_PARTY_NOTICES.md).
