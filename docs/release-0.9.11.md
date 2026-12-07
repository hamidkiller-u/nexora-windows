# Nexora Windows 0.9.11

The 0.9.9 to 0.9.10 small update assumed an exact previous installation. Older managed-only updates left different app host, dependency manifest or satellite-resource files alongside matching primary assemblies. Validation correctly refused to apply that patch, but InvalidDataException was not caught by the updater and reached the global error handler, which stopped the connection.

This release retains strict patch validation and falls back to a separately length- and SHA-256-verified full installer. The public feed offers full installers so older clients can recover too. The fallback updates displayed package size, supports cancellation and handles invalid archives without an application-wide crash.

Full-setup scheduling now uses the bundled installer’s supported /silent and /nolaunch flags and passes the existing installation folder. The client relaunches only after setup reports success. Tests use isolated program stubs and synthetic downloads; no test modifies the user’s active installation, subscriptions or settings.
