# Configuration design

The [HandGI release master](HandGI.ReleaseSettings.json) defines first-use settings, profiles, gesture sequences and optional model overrides. The release builder packages it once under `Setup/`. See [how to capture saved HandGI settings before or after uninstall](../docs/release-building.md#handgi-release-settings). The services keep machine configuration in their owned ProgramData directories. XT preferences and HandGI gesture profiles belong to the signed-in user. See the [installation and data guide](../docs/security-and-installation.md) and [HandGI guide](../docs/handgi.md).

Keep service identity fixed, bound every timeout/size, and never accept an executable/PID/shell command from a configuration field intended for status or lifecycle control.
