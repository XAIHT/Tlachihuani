# Configuration design

This directory is reserved for shared non-secret defaults and schemas. The services keep machine configuration in their owned ProgramData directories. XT preferences and HandGI gesture profiles belong to the signed-in user. See the [installation and data guide](../docs/security-and-installation.md) and [HandGI guide](../docs/handgi.md).

Keep service identity fixed, bound every timeout/size, and never accept an executable/PID/shell command from a configuration field intended for status or lifecycle control.
