# Configuration design

The [HandGI release master](HandGI.ReleaseSettings.json) defines first-use settings, profiles, gesture sequences and optional copies of pinned models. The release builder packages it once under `Setup/`. [HandGIReleaseDefaults](../src/Tlachihuani.HandGI/HandGIReleaseDefaults.cs) checks model names, byte counts and SHA-256 values against the [model catalog](../src/Tlachihuani.HandGI.Core/Engine/ModelCatalog.cs) and fills only missing files. An existing gesture library, including an empty one, takes precedence over the packaged gestures. See [how to capture saved HandGI settings before or after uninstall](../docs/release-building.md#handgi-release-settings).

The services keep machine configuration in their owned ProgramData directories. XT preferences and HandGI gesture profiles belong to the signed-in user. See the [installation and data guide](../docs/security-and-installation.md) and [HandGI guide](../docs/handgi.md).

Keep service identity fixed, bound every timeout/size, and never accept an executable/PID/shell command from a configuration field intended for status or lifecycle control.
