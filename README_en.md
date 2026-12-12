> Windows 0.9.24: full installers and verified in-app updates, with bundled OpenVPN prerequisites.

<a id="english"></a>
<div dir="ltr">

# Nexora for Windows

Manage configurations and subscriptions, test ping and connect with your preferred appearance. **Version 0.9.24** supports Windows 10 and 11 on x64 and x86.

[Download from the website](https://hamidgogoli.ir/?lang=en#windows-download) · [Releases](https://github.com/hamidkiller-u/nexora-windows/releases) · [فارسی](README_fa.md)

## Download

| Windows PC | Installer |
|---|---|
| 64-bit Windows — most PCs | [Download x64](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.24/Nexora-Setup-0.9.24-x64.exe) |
| 32-bit Windows | [Download x86](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.24/Nexora-Setup-0.9.24-x86.exe) |

[Download the source for this version](https://github.com/hamidkiller-u/nexora-windows/archive/refs/tags/v0.9.24.zip). The .NET desktop runtime is bundled with setup.

## Features

- **Configuration and subscription imports:** individual links, WireGuard and OpenVPN profiles, and supported Clash, sing-box and Xray formats. Manual configurations stay separate from online subscriptions.
- **Ping and display order:** test one server or a selected group, see each result immediately, cancel the queue and sort by ping, name or server order. Lower ping comes first by default.
- **Connection continuity:** browsing another server preserves the active tunnel; reconnect uses the saved configuration.
- **Connection modes:** System Proxy or whole-system TUN, with DNS and routing settings.
- **Transfers:** move selected configurations, groups or original subscription links with a QR code, link or file between compatible clients. No shared network is required.
- **Appearance and languages:** multiple themes, six server layouts, Persian and English interfaces. Server-name translation preserves email addresses and links.
- **Subscription and IP details:** provider titles, usage and expiry when supplied; the last confirmed IP stays visible during temporary lookup failures.
- **In-app updates:** SHA-256 verification, retained settings and configurations, and changed-file packages for compatible versions. This release is mandatory for earlier versions.

## Get started

1. Run the installer for your Windows architecture.
2. Import your configuration or subscription.
3. Select a server and press Connect.

Nexora is a client and includes no personal subscription or VPN service. WireGuard profiles support one Interface and one Peer; multiple peers and routing scripts are not supported. Nexora setup includes and installs the verified OpenVPN Community client and TAP driver. Existing installations prepare them on the first OpenVPN connection. OpenVPN operates in whole-system TUN mode.

[Protocol details](docs/PROTOCOLS.md) · [Changes](CHANGELOG.md) · [Build guide](docs/BUILD.md) · [Report an issue](https://github.com/hamidkiller-u/nexora-windows/issues/new) · [Watch the introduction](https://hamidgogoli.ir/?lang=en#windows)

The owner has not selected a source-code licence. Third-party components retain their own licences; see [notices](THIRD_PARTY_NOTICES.md).

</div>
