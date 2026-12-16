> Windows 0.9.27: verified changed-file update. The clean installer remains 0.9.28, with bundled OpenVPN prerequisites.

# Nexora for Windows

Windows client for subscription and configuration management, with system proxy and whole-system TUN modes. This source tree targets .NET 10 on Windows x64 and x86. Use a supported Windows 10/11 installation; the historical `windows7.0` target-framework suffix is not a Windows 7 support guarantee.

## Clean installer 0.9.28

Download the [Windows x64 setup](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.28/Nexora-Setup-0.9.28-x64.exe) or [Windows x86 setup](https://github.com/hamidkiller-u/nexora-windows/releases/download/v0.9.28/Nexora-Setup-0.9.28-x86.exe). Installed clients receive the required 0.9.27 update through the existing feed. GitHub displays the SHA-256 digest beside each installer download. Updater service files are separate from public release downloads.

## Build

Install the .NET 10 SDK on Windows, then run:

```powershell
./eng/fetch-cores.ps1 -Architecture x64
./eng/fetch-dnstt.ps1 -Architecture x64
./eng/fetch-openvpn.ps1
dotnet restore nexora/nexora.csproj
dotnet build nexora/nexora.csproj -c Release
./installer/build.ps1 -Architecture x64
./installer/verify.ps1 -Architecture x64
```

The setup is `Nexora-Setup-x64.exe` in the repository root. Use `-Architecture x86` on the core, DNSTT, setup and verification scripts for a 32-bit build. OpenVPN fetching verifies both OS architectures. `build.ps1` always publishes current source before packing; it never installs or starts Nexora. `verify.ps1` only inspects the embedded archive. The final install page offers to start Nexora when setup closes, and the option can be cleared before finishing. Setup never restarts Windows automatically. If the OpenVPN driver requires a restart, it reports this and keeps the previous application intact.

Core downloads are pinned by version and SHA-256 in `eng/cores.json`. DNSTT source and its Go toolchain are pinned and hash-checked by `eng/fetch-dnstt.ps1`; the release client is built locally from the upstream public-domain source, with dependency licence texts retained in `licenses/dnstt/`. A mismatching download stops the build. NuGet references replace the old local `lib/` DLL dependency. Existing generated MVVM members are kept, so `Directory.Build.targets` removes the duplicate MVVM source generator.

## Internal checks

```powershell
dotnet run --project Tests/Nexora.RegressionTests.csproj -c Release
```

Regression checks use synthetic configurations and an isolated data directory. They include real Trojan/VMess/VLESS TLS handshakes through loopback core servers and synthetic checks. They do not install the application, change system proxy/DNS/firewall settings, or reset network adapters. Real connections, TUN, driver behaviour and public server availability also require an elevated live check. The regression harness supports `--private-tun DATA_DIRECTORY OUTPUT_DIRECTORY` for local owner diagnostics; personal configurations and its private log must never be published.

## Included changes

- Select individual configurations, groups or original subscription URLs and transfer with QR, a self-contained Nexora link or file. Devices do not need a shared network.
- Selecting a server never changes the active tunnel; connection and switching require the Connect button.
- Trojan TLS defaults, peer/SNI aliases and explicit per-config certificate preferences preserved; specific connection error categories.
- Subscription cache retained per source after temporary HTTP or parsing failures.
- Structured Clash/sing-box/Xray imports preserve TLS, Reality and supported transport fields.
- Separate selected, connecting and connected presentation across themes.
- Language and server-name translation preferences apply to the current window after confirmation; active connections stay running.
- Optional Xray TLS fragmentation and optional closure of recognised competing VPN clients.
- Optional public GitHub subscriptions; no private accounts or subscription credentials on first launch.
- DNSTT links accept a server public key, tunnel domain and HTTPS DNS resolver; Cloudflare DoH is a default, not a bundled service. Choose SSH or SOCKS5 as the service behind the tunnel.
- OpenVPN `.ovpn` profiles import/export intact and can connect through the free OpenVPN Community command-line client in whole-system TUN mode. Setup bundles verified OpenVPN Community 2.7.10 and installs the client plus TAP driver; existing installations prepare them on first use with administrator permission. OpenVPN does not support Nexora System Proxy mode yet.

See [protocol support](PROTOCOLS.md), [Android implementation handoff](ANDROID-SYNC-fa.md), and [release notes](../CHANGELOG.md).

## Publication

Commit source and project metadata. `.gitignore` excludes application data, test output, compiled packages and core executables. Publish the installer through GitHub Releases after owner testing. CI builds an artifact; it does not publish a release automatically.

Do not upload `%APPDATA%/nexora`, personal subscriptions, logs, credentials, caches, or generated connection files. Old local `Tests/_*` directories are excluded. A source distribution should follow the same exclusions.

The project owner has not selected a source-code licence in this preview. Third-party components retain their own licences; see [third-party notices](../THIRD_PARTY_NOTICES.md).


## Transfer contract

See [the Android handoff](ANDROID-SYNC-fa.md) for the exact GZIP + base64url contract, 16 MiB decompression limit, 1,800-byte QR budget, source selection and import confirmation. A single selected server/subscription uses its original link. Custom Nexora links are accepted inside Windows; registering an OS URL handler is not part of this preview. Legacy LAN transfer remains internal compatibility code and is not used by the primary transfer button.

System Proxy starts as soon as its local core listener is ready; internet checks run in the background. Ping tests launch isolated loopback proxies, race two empty HTTPS 204 endpoints and report the first valid response time, including the initial connection handshake. They perform no speed downloads. Tests run on demand with at most sixteen cores at once, an eight-second probe budget and incremental results; unanswered configurations sort below untested ones in ping order. OpenVPN endpoint-only responses retain their explicit host label and do not claim verified VPN traffic. Best reuses pings measured within two minutes, ranks verified response time and verifies the selected connection, trying up to three candidates. Windows updates are checked at startup; the published release manifest marks required versions mandatory. A failed internet probe does not tear down a manually activated proxy.

## Small in-app updates

See [UPDATES.md](UPDATES.md) for base-version file inventories, changed-file ZIP generation, rollback and publication. Normal compatible updates carry changed files, rather than re-downloading the complete runtime and cores.

## Usage and tray preview

Run the regression executable with `--usage-design-check <isolated-directory>` to check period totals, zero-byte sessions, protocol tags, menu click identifiers and responsive Persian/English layouts. The check renders previews using synthetic fixtures, leaves the installed application untouched and keeps its notification icon hidden.
