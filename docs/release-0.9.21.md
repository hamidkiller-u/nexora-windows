# Windows 0.9.21

Fix slow update transfers through system proxies: detect throughput below 16 KiB/s over a ten-second window, plus idle/header stalls. Retry first-party update downloads once using a client with UseProxy=false, without changing OS proxy settings. The direct route retains bounded retries, cancellation, HTTPS, Range, size and final SHA-256 validation. A rejected range, digest mismatch or user cancellation does not trigger direct retry. Direct means bypassing the Windows HTTP proxy; it does not bypass an OS VPN/TUN route.

Closing the mandatory dialog now exits the old app without another confirmation and stops release polling during exit.

Both architectures pass deterministic trickle/header/body stall and integrity/cancellation tests, automatic discovery/overlap/timeout tests, and mandatory close/deduplication tests. Local runtime checks also exercise the actual configured Windows proxy and the live production endpoint. Publish only changed managed files; retain existing installers and historical bridge.
