<div align="center">

[**فارسی**](README_fa.md) · **English**

<img src="docs/assets/nexora-banner.png" alt="Nexora — Your connection. Your way." width="900" />

# Nexora for Windows

Your configurations. Your servers. Your connection.

[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?style=flat-square)](https://hamidgogoli.ir/#windows)
[![Release](https://img.shields.io/github/v/release/hamidkiller-u/nexora-windows?style=flat-square&color=25bcd1)](https://github.com/hamidkiller-u/nexora-windows/releases/latest)
[![Build](https://github.com/hamidkiller-u/nexora-windows/actions/workflows/build.yml/badge.svg)](https://github.com/hamidkiller-u/nexora-windows/actions/workflows/build.yml)

[**Download**](#download) · [**Features**](#features) · [**Watch the teaser**](https://hamidgogoli.ir/#windows) · [**Website**](https://hamidgogoli.ir/?lang=en)

</div>

Nexora brings configurations, subscriptions and connections together in a Windows client. Choose a server, make the interface yours, and connect through System Proxy or whole-system TUN. Available in **English and Persian**, for **64-bit and 32-bit Windows**.

<div align="center">
<img src="docs/assets/windows-ocean.png" alt="Nexora Windows interface in the Ocean theme with sample configurations" width="900" />
</div>

## Download

**Version 0.9.8 · Windows 10 / 11**

| Your Windows PC | Installer |
| :--- | :--- |
| **64-bit Windows** — most modern PCs | [**Download Windows x64 (.exe)**](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.8/Nexora-Setup-0.9.8-x64.exe) |
| **32-bit Windows** | [**Download Windows x86 (.exe)**](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.8/Nexora-Setup-0.9.8-x86.exe) |

The .NET desktop runtime is bundled with the installer. You do not need to install it separately.

[All releases](https://github.com/hamidkiller-u/nexora-windows/releases) · [Download from the website](https://hamidgogoli.ir/?lang=en#windows-download)

## Features

- **Configurations in one place.** Import subscription URLs, individual configuration links, and supported Clash, sing-box and Xray formats. Organise servers into groups and keep favourites close.
- **QR, link or file transfer.** Share selected configurations, groups or original subscription links with compatible Nexora clients. No shared network or cloud account is needed. Preview incoming items before adding them.
- **Choose by quality.** Test real internet access, download speed, request failures and response stability through each configuration. Best ranks measured quality and verifies the connection.
- **Your connection mode.** Use System Proxy or whole-system TUN, with DNS settings and routing rules for your connection.
- **Make it yours.** Multiple themes, six server layouts, and Persian and English interfaces with server-name translations.
- **Multiple protocols.** VLESS, VMess, Trojan, Shadowsocks and other supported protocols through sing-box and Xray. DNSTT integration and OpenVPN profile support are included. [See protocol details](docs/PROTOCOLS.md).
- **Verified updates.** Windows update packages are checked over HTTPS with SHA-256 verification.

<div align="center">
<img src="docs/assets/windows-gold.png" alt="Nexora Windows with the Gold interface and sample servers" width="900" />
</div>

## Watch Nexora in action

[![Watch the 30-second Nexora Windows teaser](docs/assets/windows-poster.jpg)](https://hamidgogoli.ir/?lang=en#windows)

**[Watch on the website →](https://hamidgogoli.ir/?lang=en#windows)**

## Get started

1. Download the installer for your Windows architecture and complete setup.
2. Import a configuration or subscription link from your provider.
3. Select a server and press **Connect**. Choose System Proxy or TUN as needed.

To transfer configurations, open **Transfer / QR**, select the items, then create a QR code, copy a link or save a file. Receive them with a compatible Nexora client and confirm the import.

## A few quick answers

<details>
<summary><b>Does Nexora include a VPN subscription?</b></summary>

Nexora is a client. Bring a valid configuration or subscription from your provider. Server availability depends on that provider and your network.

</details>

<details>
<summary><b>Which Windows version should I download?</b></summary>

Choose x64 for most modern PCs. Use x86 only if your Windows installation is 32-bit. This release supports Windows 10 and 11.

</details>

<details>
<summary><b>Can I transfer configurations to my phone?</b></summary>

Yes, with a Nexora client that supports the same transfer format. QR codes, links and files carry selected configurations or subscriptions; this is a transfer, not continuous cloud synchronisation.

</details>

<details>
<summary><b>What does OpenVPN need?</b></summary>

Install the free OpenVPN Community command-line client and a working TUN driver first. OpenVPN uses whole-system TUN mode; it does not use Nexora System Proxy mode.

</details>

## Feedback

Found a problem? [Open an issue](https://github.com/hamidkiller-u/nexora-windows/issues/new) with your Windows version, Nexora version, and steps to reproduce it. Remove private configuration links before posting.

<details>
<summary><b>For developers: build, tests and third-party components</b></summary>

- [Build and isolated regression checks](docs/BUILD.md)
- [Supported protocols](docs/PROTOCOLS.md)
- [Release notes](CHANGELOG.md)
- [Third-party notices](THIRD_PARTY_NOTICES.md)

The owner has not selected a source-code licence. Third-party components retain their own licences.

</details>
