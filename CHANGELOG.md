# Changelog

[تغییرات به فارسی](CHANGELOG_fa.md) · [English guide](README_en.md)

## 0.9.31

- Show subscription names on source tabs and usage cards. The All view hides subscription cards and configuration rows.
- Refresh each subscription when its own interval expires. Try alternate routes for unreachable subscription URLs and distinguish account, quota, expiration, and network failures.
- Offer a subscription refresh after repeated group tests with few responsive configurations.
- Use DNS from imported WireGuard profiles and wait for listener and route readiness on first connection and mode changes.
- Enable the kill switch by default in proxy and whole-system modes and retain protection through reconnects and mode changes.
- Stream group ping results and bound retries for unresponsive configurations.

## 0.9.30

- Use the active theme for the language confirmation dialog and refresh theme labels immediately when the language changes.
- Verify whole-system HTTPS traffic using the adapter created by the active Xray or sing-box session.
- Recognize the TAP adapter used by OpenVPN 2.7 after the tunnel initializes.
- Use native Windows PowerShell for the kill switch when the x86 app runs on 64-bit Windows.
- Show the disconnecting state immediately and wait only for the session's own adapter to release.
- Measure an active server through its live connection and display that measurement in the list and connection panel.
- Resolve named sing-box proxy endpoints through Windows DNS with the default resolver settings. Keep parallel ping listeners on separate local ports, limit the x86 build to eight simultaneous cores, identify binding failures specifically, and retry one missing HTTPS response.

## 0.9.29

- Allow more time for core startup and HTTPS responses in group ping tests.
- Use the virtual adapter DNS in whole-system mode and verify traffic before reporting a connection.
- Reconnect the active server after settings changes while retaining the separately selected server.
- Show numbered subscription tags, countries and protocols in the dashboard and tray.
- Require the compatible changed-file package for in-app updates and retain user settings, subscriptions and credentials.

## 0.9.28 — 2026-12-16

- Run up to sixteen isolated configuration probes concurrently and publish each completed response immediately, with bounded timeouts and cancellation.
- Measure real HTTPS responses through each configuration, including its initial handshake. OpenVPN host-only checks remain explicitly labelled.
- Rank failed or unanswered configurations below untested servers in ping order without losing selection.
- Show protocol badges in the Windows tray menu, including WG for WireGuard, and countries inside each group's submenu. Retain the original subscription layout.
- Redesign usage with period totals, separate download/upload, hourly or daily stacked charts and readable configuration and application cards.
- Repair missing chart details, hourly average labels, server percentages across all recorded configurations, and zero-byte session presentation.
- Reuse the first available subscription number after deletion and allocate names and duplicate checks atomically for concurrent imports and transfers.

## 0.9.26 — 2026-12-16

- Compare reconnect requirements against effective active-session settings and clear the banner when changes are reverted.
- Keep the tray icon available; confirm a saved full-exit preference and retain the app when confirmation is dismissed.

## 0.9.25 — 2026-12-13

- Repair small-update compatibility for published 0.9.18 app hosts retained by managed-only upgrades, avoiding unnecessary full downloads from 0.9.23 and 0.9.24.

- Resolve tunnel endpoints before enabling TUN while preserving TLS/SNI and transport host names; verify internet access after DNS and routing are ready.
- Fix native file import in Administrator windows and accept copied Explorer files with Ctrl+V.
- Confirm group deletion, disconnect its active tunnel safely and return the filter to All.
- Preserve OpenVPN profile names and clarify endpoint reachability and missing credentials.
- Mandatory update for earlier versions, checked at startup and every two minutes while the app is open. Settings and configurations are retained.

Both architectures passed regression and OpenVPN workflow checks. Elevated live Xray and sing-box TUN traffic and DNS recovery were verified locally before release.

## 0.9.24 — 2026-12-12

- Test OpenVPN endpoint reachability without starting a tunnel or installing a driver: TCP for TCP profiles and ICMP for UDP profiles.
- Confirm switching to whole-system mode before an OpenVPN connection; continue after approval.
- Edit an OpenVPN host or IP address and port while preserving the remaining profile.
- Fix the native Windows file-import path, remove redundant IP addresses from server labels, and simplify the subscription refresh header.
- Require earlier versions to upgrade to 0.9.24 while preserving settings and configurations. Future releases may be optional.

OpenVPN endpoint ping measures host reachability; it does not verify a VPN tunnel. Physical Explorer drag-and-drop into an elevated window has not been verified end to end.

## 0.9.23 — 2026-12-12

- Bundle verified official OpenVPN Community installers and prepare the client/TAP driver automatically during setup or the first OpenVPN connection.
- Correct protected OpenVPN management authentication and shutdown; verify real TLS, tunnel packet transfer and session credential cleanup locally.

- Confirm language and name translation changes in place without closing the window or reconnecting.
- Queue multiple manual ping requests and atomically retain the latest results across launches, tied to connection parameters.
- Read and parse saved configurations away from the UI thread; render the main window before online update checks.
- Accept Explorer file drops into the elevated client through the native shell drop path; import WireGuard and OpenVPN as manual profiles.
- Show the subscription update clock without seconds, with elapsed minutes, hours or days; name subscriptions that failed to update.
- Verify live English display with and without name translation and real local VLESS, VMess, Reality, TUIC and Hysteria2 traffic.

## 0.9.22 — 2026-12-11

- Relaunch the application in a normal window after both small and full updates, using the installation folder as the working directory.
- Translate the `new` server qualifier as «جدید» in Persian.
- Give duplicate translated location names stable display numbers based on server identity; retain existing provider numbers and avoid collisions. Filtering and sorting use the full list for numbering.
- Preserve multiplier labels such as `2.5X` and append a localized parenthetical traffic multiplier explanation.
- Retain original configuration names and links when translation is disabled.

## 0.9.21 — 2026-12-11

- Close a declined mandatory update once, without another confirmation or polling offer during exit.
- Detect trickling update routes, even when individual reads keep arriving before the idle timeout.
- Retry first-party updates through a direct connection after a slow/stalled proxy route, without changing system proxy settings.
- Retain strict size, Range, SHA-256 and cancellation checks on both routes.

## 0.9.20 — 2026-12-11

- Bound release manifest checks to 20 seconds; verify overlap suppression and polling recovery after a stalled request.
- Remove TUIC/Hysteria2 from manual-add choices, retaining link/file import and existing configurations.
- Accept a dropped configuration file in the Add dialog using the same path as the file picker.
- Remove the OpenVPN implementation badge and explanatory text from its editor.
- Update a server row from newer verified connected latency; reject older/unverified samples.
- Clone frozen dialog transforms before the closing animation.

## 0.9.19 — 2026-12-11

- Check for new releases at startup and every two minutes while running; show a tray notification and update dialog without reopening the app. Suppress duplicate optional offers and serialize manual/automatic dialogs.
- Mandatory updates start downloading automatically; leaving the update closes the old application. Retain the verified 0.9.18 clean installer for this small-update-only publication.
- Add cancelable subscription refresh, retaining existing rows and last successful refresh on cancellation.
- Use the same warmed HTTPS measurement for list and connected latency; exclude initial DNS/TCP/TLS setup.
- Add manual parameter forms and protocol-specific editors for SSH, OpenVPN, DNSTT, TUIC and Hysteria2, preserving full OpenVPN profiles and separate account credentials.
- Verify real TUIC and Hysteria2 TLS handshakes and HTTP traffic with isolated loopback servers on x64 and x86.
- Bound stalled update response bodies and headers, resume partial downloads with strict Range and SHA-256 checks, and cap retries.
- Add visible download cancellation and retry/verification status in both languages.
- Buffer and verify small website update packages from bounded upstream ranges so older clients can download them.

## 0.9.18 — 2026-12-10 (local audit build)

- Validate WireGuard keys, addresses and numeric options before importing; preserve keepalive, IPv6, listen port and inline comments. Reject multiple peers and unsupported routing options instead of silently merging them.
- Use the validated manual import route for raw client profiles; reject unknown input, keep manual configs separate from HTTP subscriptions, and preserve case-sensitive subscription tokens.
- Preserve source identity across cached loads, validate transfers and edits, clear outdated subscription usage when a source changes, and show partial batch import results.
- Preserve complete email addresses, hostnames and protocol links during translation and country recognition; show the handle hint once and cache repeated translations with a bounded language-specific cache.
- Prepare and validate installer files before replacing the current application; roll back if activating the prepared folder fails.

## 0.9.17 — 2026-12-10 (local build)

- Rank successful pings numerically, lowest first by default, without favorite or selection priority.
- Add a bordered source toolbar and an explicit display-order selector for ping, name and server order; keep the selected mode through retests.
- Bound IP requests even when a provider ignores cancellation.
- Increase app, updater and installer versions together so existing installations identify the upgrade.

## 0.9.16 — 2026-12-10 (local test build)

- Ignore generic profile titles such as Subscription and use the provider filename or account summary for usage cards.
- Mark the entire selected ping queue as testing immediately, then replace each pending indicator with its own result.
- Reconnect the last working saved configuration when list selection has been cleared.
- Keep tunnel readiness independent of probe-site availability; accept successful IP responses through the active tunnel as internet evidence.
- Preserve a confirmed IP across transient lookup failures, coalesce network event bursts, and ignore stale results after route changes.

## 0.9.15 — 2026-12-10

- Queue subscription refreshes behind active ping tests; preserve completed results after refresh and release queued refreshes when ping is canceled.
- Display provider subscription names in usage cards using profile-title headers or body metadata, including encoded titles, while preserving local group names.
- Validate subscription titles and cover refresh failure, ping failure, timeout and cancellation with isolated tests.
- Keep the last successful refresh time after subscription download failures, and avoid negative expiry values for far-future dates.

## 0.9.14 — 2026-12-10

- Restrict imported OpenVPN runtime options to reviewed client directives; reject ambiguous option spelling, unsupported executable hooks and malformed inline blocks. Escape generated Windows paths.
- Reject null or malformed update manifest and patch fields without crashing the updater.
- Allocate distinct statistics ports even when proxy ports reach 65535.
- Report DNS/firewall command failures and retain recovery backups on failed restoration. Preserve block-all inbound policy and remove rules for every tunnel executable.
- Flush the DNS resolver cache instead of deleting the ARP cache. Bound network helper execution and drain both output streams.
- Add isolated regression checks for unsafe profiles, update corruption, port boundaries and DNS/firewall failure recovery.


## 0.9.13 — 2026-12-09

- Continue the ping queue after individual probe failures or timeouts; bound each probe and ignore late results after cancellation.
- Recover total and per-app traffic polling after HTTP timeouts and temporary outages; query local stats directly, bypassing system proxy settings.
- Display IP countries in the app language. Replace approximate /16 country data with exact offline IPv4 ranges, including Germany for 91.107.249.7 and Iranian networks.
- Embed GeoIP data in the main assembly instead of an unintended Bini-language satellite; bound external IP lookups and use the active connection's mode.
- List all subscriptions and manual groups in the Windows tray, page large server lists, mark the active server and offer proxy/whole-system mode selection.
- Fix tray Disconnect switching servers when another server was selected, and connect configurations across source filters.
- Correct the Persian selection hint to explain that no selection tests the whole visible list.

## 0.9.12 — 2026-12-07

- Remove numeric top-selection and all-servers toolbar controls; retain Ctrl/Shift selection, incremental ping and cancellation.
- Count usable server configurations in subscription badges; omit account counters and service-status notices.
- Add manual configurations immediately from saved data and fetch only new or changed URL subscriptions.
- Show days, hours and minutes for exact subscription expiry; preserve uncertainty in rounded provider counters.
- Translate Arvan and common network/hosting providers, preserve channel handles and URLs, and explain @ labels without changing original links.
- Import embedded configuration links even when other lines already parsed; recognise v2ray/ipsec during text extraction.
- Repair canceled connection state and automatic reconnection retries; cancel delayed retries before a new user connection.
- Require old clients to update using 1.48 MiB managed-only patches from 0.9.4–0.9.11 and an AnyCPU 0.9.3 bootstrap. Accept only known published assembly hashes, including known mixed installations.


## 0.9.11 — 2026-12-07

- Recover from mixed older installation files by downloading the independently checksum-verified full installer when a small update does not apply.
- Handle invalid update archives locally so an update error cannot reach the application-wide tunnel shutdown handler.
- Refresh the download size and progress when switching packages; closing the update dialog cancels without scheduling installation.
- Use the bundled setup executable’s actual silent and no-launch switches, preserve the existing installation folder, and relaunch only after a successful setup exit.
- Publish a full-installer feed for existing clients that do not yet contain this recovery fix.


## 0.9.10 — 2026-12-07

- Run REALITY with Xray, matching Xray-based clients; the same eight saved configurations improved from one verified ping to eight in a local comparison.
- Test the visible list from top to bottom, publish and rank each result immediately, and cancel active and queued probes without discarding completed results.
- Support Ctrl and Shift selection and a selectable count from the top of the list, including Persian and Arabic digits.
- Use concurrent IP lookup providers, refresh after connection/network changes, retry unavailable lookups quickly, and reject stale results.
- Refresh only the subscription belonging to the card, with a source-specific tooltip, a vector refresh icon, separate count badges and themed numeric values.


## 0.9.9 — 2026-12-06

- Replace download-based quality scores with quick HTTPS ping in milliseconds, up to four isolated probes at once and incremental results. No speed downloads.
- Reuse recent ping results for Best and rank verified response time.
- Show hours and minutes below one day, distinguish expired service, and preserve uncertainty in provider day-only counters.
- Preview Android connection-button artwork immediately, consistently with Apply and Cancel.


## 0.9.8 — 2026-12-06

- Test configurations through isolated proxy cores using HTTPS success, bounded download throughput, response time and jitter; select Best by measured quality and verify candidate traffic.
- Fix whole-system TUN DNS peer routing, bind the Xray SOCKS bridge to loopback, exclude resolved transport endpoints to prevent routing loops, and capture IPv6 with the bundled gVisor stack.
- Keep the ready local proxy distinct from verified internet access; bound startup and avoid sharing HTTP clients between verification calls.
- Refresh subscriptions over a direct route with local proxy fallback, independently of quality sweeps or connection startup.
- Retain and display provider notices such as disabled or expired service configurations.
- Save language and server-name translation preferences before a mandatory clean restart.
- Show large usage/allowance values, an explicit used percentage and a rounded consumption bar.
- Provide x64/x86 installers and small in-app upgrades from 0.9.3–0.9.7.

# 0.9.7

- Keep only x64 and x86 installers in public release downloads.
- Move updater service files to an immutable service branch and preserve in-app upgrades.
- Add a strict installer-only publication tool and release policy.

# 0.9.6

- Report settings write failures and retain the last committed settings; show validation errors in Settings.
- Save all appearance preset dimensions and apply presets correctly during theme preview.
- Accept Persian and Arabic port digits.
- Stamp installer file properties with the actual product version.
- Expand operator and label translations while preserving provider URLs and handles; improve country matching and tolerate malformed Unicode.
- Add isolated persistence, appearance, bilingual UI key and eight-protocol grouped import checks to CI.

# 0.9.5

- Restore the missing Updates section as the first group in Settings in Persian and English.
- Connect the manual update button to the existing updater; show progress, current-version and offline status in the view, and disable repeated checks while a request is running.
- Exercise the compiled settings UI with controlled current/newer/offline manifests and verify that a manual check never downloads or installs an update on its own.

# 0.9.4

- Bulk paste, dropped text files, base64 lists and structured configuration lists create one manual group in one settings write, then select and display every imported server offline.
- Exact duplicate links are skipped without lowercasing case-sensitive credentials. Concurrent additions preserve all entries.
- One-time upgrade repair consolidates duplicate unnumbered default manual groups from the old import loop; custom groups, real subscriptions, favourites, selection and overrides are retained.
- Compatible updates download only changed application files. Packages are matched to the installed base version and architecture, checked with SHA-256, and installed after Nexora exits.
- Patch installation backs up affected files and rolls back on replacement failure. Personal settings and subscriptions are excluded from packages.
- Published an architecture-neutral managed-code update for 0.9.3 clients; the existing in-app updater can install 0.9.4 without downloading the full setup when the original runtime and cores are present.
- Added reusable file inventories and change-package generation to Windows CI for subsequent releases.

# 0.9.3

- Ping measures and displays connection latency only; it does not measure download speed. Best server selection uses ping latency.
- Added optional or mandatory Windows updates from a SHA-256-verified HTTPS manifest and verified setup packages.
- Added x86 and x64 Windows setup builds.
- Removed the public free-config shortcut; supported protocols are listed in the add-source dialog.
- Updated Persian and English country, operator and numbered server-name translations.

# 0.9.2-preview.6

- Added six compact server-list/card layouts with illustrated choices in Themes, immediate application and saved preferences. Long labels are bounded and their full text remains available as a tooltip.
- Fixed missing server names in Compact/FourColumns, restored bundled country flags, and kept row actions inside responsive card widths.
- Translated enclosed country badges and common Iranian operator labels for display. Disabling name translation restores the exact original provider label without modifying stored configuration names.
- Added a pinned, source-built DNSTT Windows client with a free DoH resolver default, public-key validation and SSH/SOCKS5 upstream bridges through sing-box.
- Added secure DNSTT process cleanup and kept its bundled client source, Go build version and third-party dependency licences traceable.
- Imported and exported full OpenVPN `.ovpn` profiles without flattening inline certificates or credentials into profile text.
- Added process-managed OpenVPN whole-system TUN sessions with loopback management shutdown and short-lived username/password files.
- Blocked OpenVPN profile directives that can run local commands or replace the management channel; relative certificate paths require self-contained profiles or absolute paths.
- OpenVPN connection requires the free OpenVPN Community command-line client and a working Windows TUN driver; System Proxy mode remains unsupported.
- Kept MasterDNS separate and unsupported; it is not interchangeable with DNSTT.
- Added regression coverage for DNSTT SSH/SOCKS bridging, profile round trips, DoH validation, OpenVPN profile preservation, credential handling and script-directive rejection.

# 0.9.2-preview.5

- Removed the green square outline around the active connection button.
- Completed the Android Gold theme preview with its matching layout, shapes and single-column server list.
- Fixed server-name translation for lower-case `de`, Germany, Deutschland, and the «نیم بها» label.
- Show ping only after real tunnel traffic is measured. Best server now requires a successful traffic and download measurement, and ranks measured speed ahead of latency alone.
- Kept regular System Proxy startup independent of weak or absent internet responses.
- The installer now starts Nexora after Finish when the launch option remains selected.
- Regression checks cover themes, country labels, weak-network connection readiness, measured ping and best-server ranking.

# 0.9.2-preview.4

- Added the Android Gold theme, including its own button design and one-column server layout; theme selection now applies layout and spacing alongside colours.
- Refined the four-step Persian setup and the compact/expanded server views.
- Added link-based configuration and subscription transfer, with import preview and confirmation.
- Added dual-language labels for common server names, country flags, VPN options and the ping control.
- Confirmed six local Trojan, VMess and VLESS handshakes across the bundled cores.

# 0.9.2-preview.3

- System Proxy activates immediately after local core readiness; weak or absent internet no longer blocks startup or triggers teardown solely on failed verification.
- Added separate proxy-ready / background-check / verified-traffic status with cancellation that rejects stale results.
- Added an explicit isolated quality test using HTTP time to first byte and up to 1 MiB download, with measured throughput shown separately from TCP reachability.
- Best measures up to three candidates and prefers fresh measured throughput; a low-latency slow tunnel receives poor quality.
- Normalised NimBaha/نیم‌بها variants to «نیم بها» in Persian, preserving 1.2/1.3 and original credentials.

# 0.9.2-preview.2

- Added selected configuration/group/subscription transfer through QR, original single links, portable Nexora links and `.nexora` files; no shared network needed.
- Added receive preview and explicit confirmation, bounded decompression, version validation and atomic additive data/preference import.
- Retained original imported links before display localisation and preserved the original subscription URL for refresh.
- New manual groups appear offline; transfer confirmation never fetches a subscription.
- Removed the disabled Barry-Far repository from the opt-in free-source list.
- Server selection no longer switches an active connection or starts a latency check; connection/switching uses the Connect button.
- Fixed default TLS for Trojan links, SNI `peer` aliases and explicit per-config certificate preferences.
- Mapped fp=unsafe to native TLS without uTLS in sing-box, retaining certificate validation.
- Fixed a setup compilation error in the Back button handler.
- Added specific TLS, DNS, timeout, authentication, port and configuration diagnostics.
- Replaced removed Xray allowInsecure emission with supported pcs/vcn verification fields and a specific error for incompatible insecure-only settings.
- Added real loopback Trojan/VMess/VLESS protocol round trips through sing-box and Xray, separate from public-server availability.
- Replaced the Android handoff with a portable-transfer specification and identified MasterDNS as a separate protocol requiring an adapter.

# 0.9.2-preview.1

- Fixed the missing QR Sync command and added a local phone transfer page.
- Added version 1 sync status/import/export endpoints with a per-session token, expiry and optional portable feature settings.
- Preserved per-source subscription cache during partial refresh failures and made cache writes atomic.
- Preserved nested TLS, Reality, SNI, ALPN and supported transport fields in structured imports; retained Vision flow for Reality.
- Verify the core before switching the Windows system proxy. Verification now tries independent endpoints concurrently.
- Fixed successful return values after a failed connection; automatic selection verifies up to three ranked candidates. Local port conflicts are diagnosed before core launch.
- Added explicit connecting/connected labels and theme-independent state colours.
- Added immediate language changes and improved US flag and common traffic-label localisation while retaining version/provider text.
- Added opt-in Xray TLS fragmentation and recognised VPN-client closure.
- Added opt-in public GitHub source lists. Removed private credentials previously embedded in sample sources.
- Replaced local library references with pinned public NuGet packages and added source publication exclusions and build workflow.
- Redesigned the Persian setup, unified the preview version, disabled automatic launch by default and forced fresh payload packaging.

No real VPN/TUN connection, public free-server availability, installation, Android app or Windows network reset was exercised for this preview. Internal build/regression checks are separate from owner acceptance tests.
