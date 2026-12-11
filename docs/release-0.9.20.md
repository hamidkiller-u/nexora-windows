# Windows 0.9.20 — small in-app update

Mandatory changed-file release. Clean installers stay at 0.9.18 and upgrade using an exact-base package. Direct deltas cover the same 13 previous bases as 0.9.19 plus 0.9.19 itself, for x64/x86; each contains only three managed application assemblies. The 0.9.3 legacy bridge is retained.

Release checks run at startup and every two minutes while open. Checks serialize and time out after 20 seconds. A subsequent poll recovers after a failed check. Mandatory discovery shows the update dialog and starts download. Transfers retain bounded header/body timeouts, three attempts, exact Range validation and final SHA-256 verification.

Manual TUIC/Hysteria2 choices are removed; link/file import remains supported. The Add dialog accepts file drops. OpenVPN editor implementation text is removed. Newer verified connection latency updates the matching row. Frozen dialog transforms are cloned before animation.

Validation: 512 regression checks on each architecture; automatic discovery, overlap suppression and recovery; stalled headers/bodies, resume, cancellation and digest rejection; installation of both patches onto the exact published 0.9.19 base with unrelated files retained. Public production downloads and hashes checked after deployment. No new full installer is published.
