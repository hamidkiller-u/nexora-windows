# Nexora Windows 0.9.10

REALITY configurations now use Xray for both connection and ping. In a local comparison using the same eight saved configurations, 0.9.9 verified one and 0.9.10 verified all eight. Network results are observations at test time, not a guarantee for every subscription or network.

Ping follows a snapshot of the visible list from top to bottom, publishes and ranks each result immediately, and supports cancel. Ctrl selects individual servers, Shift selects a range, and the top-count field selects a chosen number. Cancel preserves completed measurements and leaves pending servers unchanged. Single-server ping and Best use the same cancellable queue.

IP lookup races independent HTTPS services and cancels slower responses. It refreshes at connection or local network changes, retries missing addresses after three seconds, and refreshes a known address every ten seconds. Failed lookups clear stale addresses. Generation checks prevent an old connection's response from replacing the new connection's IP.

Subscription cards refresh their own source. The tooltip identifies that subscription. Server counts use separate badges; usage and allowance values use the same technical numeral style as the theme, with separate translated units.

Installers and update packages are built separately under the requested D: directory. Existing release tags and archived installers are retained.
