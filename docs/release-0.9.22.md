# 0.9.22 — 2026-12-11

The app automatically opens in a normal window after successful updates (small patches and full setup), from its installation folder. This is a release invariant covered by execution tests.

Persian server labels translate `new` to «جدید». Duplicate translated location labels receive display numbers based on server IDs across the complete list, independent of filtering and sorting. Existing provider numbers are reserved to prevent collisions. Original server names, configuration links and credentials remain unchanged.

`2.5X` keeps its exact spelling, with «ضریب مصرف 2.5 برابر» in parentheses; the explanation is localized to the selected display language. Disabling translation preserves the original provider label.

Validation: 529 regression checks passed on x64 and x86; both production patch applications from 0.9.21 passed, preserving 528/527 unrelated files. All 32 exact-base packages were validated against final application payloads. The original 0.9.20 downloader successfully fetched and validated the live 0.9.21 update using both proxy and direct routes. Two earlier x64 runs stopped in pre-existing timing-sensitive traffic/core tests; isolated checks and a subsequent complete run passed.

The existing download redirect hotfix remains in the site worker. Initial setup remains 0.9.18; the in-app feed supplies 0.9.22 as a small update.
