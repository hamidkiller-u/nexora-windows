# Windows 0.9.21

Fix slow update transfers through system proxies: detect throughput below 16 KiB/s over a ten-second window, plus idle/header stalls. Retry first-party update downloads once using a client with UseProxy=false, without changing OS proxy settings. The direct route retains bounded retries, cancellation, HTTPS, Range, size and final SHA-256 validation. A rejected range, digest mismatch or user cancellation does not trigger direct retry. Direct means bypassing the Windows HTTP proxy; it does not bypass an OS VPN/TUN route.

Closing the mandatory dialog now exits the old app without another confirmation and stops release polling during exit.

Both architectures pass deterministic trickle/header/body stall and integrity/cancellation tests, automatic discovery/overlap/timeout tests, and mandatory close/deduplication tests. Local runtime checks also exercise the actual configured Windows proxy and the live production endpoint. Publish only changed managed files; retain existing installers and historical bridge.

## Delivery hotfix after 0.9.21 publication

The installed 0.9.20 downloader was unable to complete site-hosted binary responses through the active Windows proxy. HTTP/1.1, HTTP/2 and small/large Range requests reproduced the failure, while the same immutable archive on raw.githubusercontent.com completed through that proxy and directly. The site now answers supported update ZIP requests with an uncached HTTPS 307 to the existing immutable, commit-pinned file URL. Range requests survive the redirect. Manifest, archive bytes, published sizes and hashes are unchanged; no new application build is needed to receive this delivery fix.

Validation used the exact 0.9.20 infrastructure DLL installed on the machine (hash matched), rather than the new downloader. Full production transfers passed for x64/x86 both with the active system proxy and with UseProxy=false. Manifest retrieval and resumed bytes=65536-end passed on both routes. A separate probe using unchanged 0.9.20 assemblies completed CheckAsync, delta selection, DownloadAsync, SHA-256 and installed-base validation in about 10–11 seconds, selected the small ZIP and never fell back to the full installer. The user's running app and network settings were not modified.
