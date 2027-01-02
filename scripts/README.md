# Visible development scripts

[Build.ps1](Build.ps1) restores locked packages and builds the Release solution in all three modes. `-Rebuild` cleans the six self-contained Windows x64 component builds and turns off incremental solution compilation.

- `-Mode Build` stops after compilation.
- `-Mode Check` is the default. It runs the core lifecycle and IPC checks, including a temporary console-mode service host, and the Remote-Controller suite. Run the [controller catalog and HandGI checks](../tests/README.md) separately.
- `-Mode Publish` produces six self-contained Windows x64 folders (`Service`, `Control`, `Tray`, `Jobs`, `RCServer` and `HandGI`) and prepares the private Jobs runtime. `-PublishDirectory` overrides `artifacts/publish`.

[Assert-Visible.ps1](Assert-Visible.ps1) checks the foreground console or selected Windows Terminal tab. If the check needs you to bring PowerShell forward, it waits up to 90 seconds by default. Keep the console open and monitor long checks every 5–15 seconds.

For a complete 1.15.1 distribution, use [Build-Release.cmd](../Build-Release.cmd) as described in the [release build guide](../docs/release-building.md). `Build-Setup.ps1` builds the MSI, Installer.exe and Uninstaller.exe from published outputs and writes the offline bundle and ZIP under `artifacts/setup/<version>/`. Use `Build-Release.cmd` for tag selection and package verification. The setup script's `-PublishDirectory`, `-WorkDirectory` and `-OutputDirectory` override the default `artifacts/publish`, `artifacts/setup-build` and `artifacts/setup` folders.

All [Test-Setup.ps1](Test-Setup.ps1) modes require both wizard executables under `artifacts/setup/<version>/windows-x64`. The default opens the production wizards for a visible Review and Cancel check. The [setup guide](../packaging/setup/README.md) describes the separate `-Isolated` and `-WindowsSandbox` modes.

[Build-Release.ps1](Build-Release.ps1) runs the release steps. The [installed-HandGI launcher](../Build-Release-With-Installed-HandGI.cmd) sets `-CaptureInstalledHandGI`, requests a clean rebuild and adds capture and comparison stages. It reads the signed-in user's saved settings. When HandGI has been uninstalled it uses the newly published reader and requires saved settings and a library or legacy diagram. A partial reader installation stops the build.

[Capture-HandGIReleaseSettings.ps1](Capture-HandGIReleaseSettings.ps1) writes `config/HandGI.ReleaseSettings.json`. When run directly, it defaults to the installed reader and the HandGI folder under `TLACHIHUANI_USER_DIR` or `%LOCALAPPDATA%\XAIHT\Tlachihuani`. Choose other paths with `-InstallDirectory`, `-HandGIUserDirectory` and `-OutputPath`. Use `-RequireSaved` to require saved data, `-VerifyOnly` to compare without replacing the file and `-CompareDirectory` to check another build's interpretation.

`python scripts/release_version.py` reports the highest numeric stable local tag, its version, the checkout commit and whether the working tree has changes. The tag must be an ancestor of the checkout. `--stamp` writes the version to the product's version fields. `--root` selects the repository root.

[Build-HandGI-Preview.ps1](Build-HandGI-Preview.ps1) is for a matching standalone prerelease checkout. Its example validator accepts action numbers 0–6 and rejects the current two-hand resize example (9). Use the release launcher for 1.15.1.

See the [hosted development guide](../docs/hosted-development.md) for [Test-HostedDevelopment.ps1](Test-HostedDevelopment.ps1). The [foreground policy](../docs/development-execution.md) covers development work. Installed services keep their normal Windows hosting model.

## HandGI calibration

The offline trainers use reviewed observations from specific recordings. [train_handgi_palms.py](train_handgi_palms.py) fits the [initial classifiers](../docs/verification/2026-12-29-handgi-networks.md). [train_handgi_sweeps.py](train_handgi_sweeps.py) adds [palm-down and background checks](../docs/verification/2026-12-29-handgi-six-recordings.md). [train_handgi_claw.py](train_handgi_claw.py) fits the [palm and open-claw comparison](../docs/verification/2026-12-29-handgi-palm-continuity.md).

The labels and frame ranges apply only to the matching private logs. Keep those logs local. The release uses the exported C# weights in [Vision](../src/Tlachihuani.HandGI.Core/Vision). Building the application does not require the recordings or a training run.
