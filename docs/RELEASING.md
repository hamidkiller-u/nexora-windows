# Windows publication policy

Every in-app release is mandatory and changed-file only. Publish the code and verified update packages to GitHub before activating the website feed. A delta-only publication does not create a public installer release. Keep the existing clean-install download explicitly labeled with its actual version.

Public GitHub Releases must contain exactly two uploaded assets:

- `Nexora-Setup-VERSION-x64.exe`
- `Nexora-Setup-VERSION-x86.exe`

Use `eng/publish-installers.py --version VERSION --directory PATH --commit COMMIT --publish` with `GITHUB_TOKEN` in the environment. Without `--publish`, it validates and lists the two installers. It uses an explicit allowlist, verifies uploaded hashes and rejects unexpected existing assets. Never upload all files in a build directory.

File inventories, small update packages and manifests belong on the `windows-update-data` service branch, addressed by immutable commit URLs. The website serves the update feed. Publish and verify service data before changing the feed or removing old release attachments. Keep existing update URLs working through the website routing map. Android modules and shared assets must be preserved from the current live deployment.

GitHub automatically provides Source code ZIP and TAR.GZ links for tagged releases. These are not uploaded assets and cannot be removed individually through the release assets API.
