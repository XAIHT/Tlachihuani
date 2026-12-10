# Visible development scripts

[Build.ps1](Build.ps1) supports `-Mode Build`, `Check` and `Publish`. Each mode restores locked packages and builds the Release solution. Check runs the core lifecycle/IPC and Remote-Controller suites, including a temporary console-mode service host. Publish produces six self-contained Windows x64 components: Service, Control, Tray, Jobs, RC.Server and HandGI. It also prepares the private Jobs runtime. `Assert-Visible.ps1` refuses a missing, minimized, hidden or non-foreground console. Run in one visible classic PowerShell console with `-NoExit`; keep its output open and monitor long checks every 5–15 seconds.

For a complete 1.4.0 distribution, use [Build-Release.cmd](../Build-Release.cmd) as described in the [release build guide](../docs/release-building.md). To build just the versioned installer and uninstaller from published outputs, use `Build-Setup.ps1`. `Test-Setup.ps1` opens the production wizards for a visible Review and Cancel check. The [setup guide](../packaging/setup/README.md) describes the isolated SCM and Windows Sandbox tests.

These checks apply to developer execution, not extra end-user service consoles. See [development policy](../docs/development-execution.md).
