# Third-party components

The Nexora application is separate from these components. Preserve their licences and notices when distributing source or binaries.

| Component | Project | Licence / source |
| --- | --- | --- |
| OpenVPN Community 2.7.10 / TAP-Windows | https://github.com/OpenVPN/openvpn | GPL-2.0 and upstream component notices; unmodified official signed MSI files, see licenses/openvpn |
| sing-box | https://github.com/SagerNet/sing-box | GPL-3.0 and upstream notices; source for the bundled version must remain available under its terms |
| Xray-core | https://github.com/XTLS/Xray-core | MPL-2.0 and upstream notices |
| CommunityToolkit.Mvvm | https://github.com/CommunityToolkit/dotnet | MIT |
| QRCoder | https://github.com/codebude/QRCoder | MIT |
| ZXing.Net | https://github.com/micjahn/ZXing.Net | Apache-2.0 |
| YamlDotNet | https://github.com/aaubry/YamlDotNet | MIT |
| Microsoft .NET / Extensions | https://github.com/dotnet | MIT and runtime third-party notices |

Exact NuGet versions are pinned in project files. Core versions, download locations and executable checksums are in `eng/cores.json`. The release packager retains .NET's runtime notices and copies component licence texts into the published `licenses` directory. Embedded IPv4 country data is adapted from DB-IP IP-to-Country Lite, CC BY 4.0; see `licenses/geoip/NOTICE.md` for attribution and source. Country flag art and embedded blocklist data predate this change; the owner must establish their provenance and redistribution terms before public release. No ownership or licence of those assets is inferred here.

