# Windows changed-file updates

The application checks `https://hamidgogoli.ir/windows-update.json` at startup and through Settings > Updates > Check now. The user accepts the download and restart. Windows update feeds use `mandatory: true` and `deltaOnly: true`. The app downloads only a matching changed-file package. If validation fails, it reports the failure and leaves user data intact. Clean installers are offered separately on the website.

## Release files

- `Nexora-Windows-Files-x64.json` and `Nexora-Windows-Files-x86.json` list the version, architecture, length and SHA-256 of published application files. They contain no user settings.
- `eng/package-update.ps1 -CurrentPath dist/app-x64 -Architecture x64 -OutputDirectory dist/update-x64 -BaselineManifest previous-x64.json` compares the new files with the previous release inventory. It writes only changed/new files plus a bounded `_nexora-patch.json`; removed files have deletion records.
- A `deltas` entry in the HTTPS update feed supplies `fromVersion`, `architecture` (`x64`, `x86`, or an explicitly verified `any`), `url`, `sha256` and `size`. It is offered only to that base version and architecture.
- Each patch file records its new checksum and size plus the acceptable previous checksum(s). This is a file-level update: unchanged runtime/core files are omitted. A changed DLL is replaced as a file; this is not a binary byte-range patch.

## Apply and recovery

The download checksum, archive paths, expansion limits, listed entries, individual file checksums, architecture, version and installed base are checked before application. The helper waits for Nexora to exit, verifies again, backs up affected files, then copies/deletes only listed application files. If a replacement fails, already changed files are restored. User state such as settings, subscriptions and credentials is neither packaged nor replaced. Successful updates restart Nexora and remove the downloaded ZIP and staging data.

## 0.9.3 bootstrap

0.9.3 already supports `appUrl`, `appSha256` and `appSize`. The 0.9.4 feed uses those fields for a small ZIP containing the three managed Nexora assemblies compiled as AnyCPU. Both x64 and x86 keep their existing native host, .NET runtime and VPN cores. The same package must be tested against both original 0.9.3 payloads before publication. Later clients use explicit version-matched `deltas` entries instead of assuming a generic light package is compatible.

## Publication sequence

### Upload size versus download size

A compatible installed client needs only its changed-file ZIP and updated HTTPS feed. A new version number is still required to discover the update. Publishing a full 200 MB installer is not a technical prerequisite for every compatible update: the existing feed schema can retain the last verified full installer as a repair fallback while version-matched deltas point at the newer application. Such a release must clearly distinguish the latest in-app version from the clean-installer version, retain the older inventory, and provide a tested upgrade path for every supported base. Never label an old installer as the new version.

The current public-release policy in `RELEASING.md` still requires two full installers for a normal GitHub release. A small-update-only publication should use the service-data branch and website feed, and avoid creating a misleading installer release. No server-side build or publication was performed by the local 0.9.19 recovery work. Its 0.9.18-to-0.9.19 package is about 3.54 MiB per architecture.

1. Run regression checks for x64 and x86, publish the app outputs locally, and generate file inventories. Build and inspect both installers when publishing a separate clean-install release.
2. Generate and test the changes ZIP against the previous installed payload, including rejection and rollback tests.
3. Publish verified updater data on the `windows-update-data` service branch. Upload only the two architecture-specific installers to the matching GitHub release; see `RELEASING.md`.
4. Publish the HTTPS feed only after the referenced assets are available and hashes match.
5. Update only the Windows portion of the live website. Reuse the current live Android module and existing static asset set; never overwrite Android with a saved snapshot from this repository.

CI writes the next inventory on every build. If the service branch has a baseline inventory and the source version is newer, it also generates the next changed-file package.
