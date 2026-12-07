# Nexora Windows 0.9.12

The server toolbar keeps ping, cancellation and Ctrl/Shift selection. It no longer contains a numeric selection count, Select top or All servers reset button. Subscription badges count usable configurations, excluding account metadata and disabled-service notices.

Adding manual configs reloads cached configurations without network requests or ping. Changes to URL subscriptions fetch only the changed source. Fetch operations use independent provider instances and queue rather than losing source changes while another refresh is active.

Exact subscription expiry includes days, hours and minutes; rounded day-only provider counters retain their approximate meaning. Provider labels include Arvan, Shatel, Cloudflare, Hetzner and other common networks. Handles and URLs survive translation and country-name cleanup; @ handles carry an explanatory note. Country labels containing a channel/support name remain usable configurations.

Parsing also imports links embedded in otherwise unrecognised lines when another line has already parsed. Pre-canceled connection requests cannot strand the state machine. Reconnection uses the same bounded startup, proxy, DNS, firewall and traffic initialization as a normal connection; failed attempts continue up to the configured limit and delayed retries are canceled on disconnect.

## Update compatibility

The mandatory HTTPS feed contains 16 version/architecture-specific changed-file packages for 0.9.4 through 0.9.11. Each contains only nexora.dll, Nexora.Core.dll and Nexora.Infrastructure.dll (about 1.48 MiB compressed). This release does not change runtime dependencies or VPN engines. Existing app hosts, runtime/dependency manifests and satellite resources stay installed, as in the existing managed-only bootstrap. This avoids the installed-base mismatch caused by generated host/manifest files left by older managed-only upgrades.

Patch metadata accepts only the assembly hashes recorded in published inventories up to the source version, plus the replacement hash. Arbitrary modified assemblies are rejected. Both download and per-file hashes are checked, and the transactional helper backs up affected files and rolls back a failed replacement. User settings, subscriptions and cores are never part of these packages. The 0.9.3 client receives its supported three-assembly AnyCPU ZIP through appUrl; later clients select exact deltas. Full installers remain available for new installations and unsupported/damaged bases.

The packaging helper supports -ManagedOnly and -CompatibleManifests for this release process. Publish complete file inventories for clean installs, and use managed-only mode only when runtime/core dependencies have not changed.

## Validation

- 369 regression checks on each of x64 and x86, including targeted import, expiry, translation and reconnect checks.
- 948 isolated settings/protocol/group-import audit checks and installer-publication policy checks.
- Compiled WPF ping selection/cancellation workflow and rendered Persian/English layouts.
- All installer payload entries checked against the published application files by extraction without installing.
- All 16 delta payloads and metadata checked; production transactional apply exercised using original known assembly files, preserving synthetic user data and unrelated host/core files.
- Legacy AnyCPU payload exercised with the 32-bit regression runtime.
