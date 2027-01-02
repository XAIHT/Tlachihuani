# Build the Windows release ZIP

Latest version: **[1.15.0](releases/v1.15.0.md)**, released 29 December 2026; 1.0.0 was the first official release.

Open a visible Command Prompt in the Tlachihuani repository root and run:

```bat
Build-Release.cmd
```

Keep the console visible and in front until it reports **READY**. From PowerShell use
`.\Build-Release.cmd`, or `& 'C:\Development\XAIHT\repo\Tlachihuani\Build-Release.cmd'`
from any folder. Administrator permission is not needed to build. Use an existing
console for `Build-Release.cmd` so its output stays visible.

The builder checks that its own window is in front at several points (when it starts,
before the checks, before publishing, before the Jobs runtime and before setup). If
another window is in front it prints **Waiting for this PowerShell window to be in
front. Click inside it to continue (up to 90 seconds)** and stops if nobody clicks
inside it in time. A capture build also checks visibility before capturing and before
comparing the saved settings with the MSI. Runtime depends on the package cache,
network and machine.

**For the standard 1.15.0 package**, keep the checked-in settings and use the command above. HandGI includes [four palm directions](handgi.md#palm-up-and-palm-down), [two side hands](handgi.md#side-hands), four tilted signs, Tab actions and adaptive noise filtering. No profile capture is needed. The [standard profile](#handgi-release-settings) has eight sequences, seven enabled. See [the two release files](#files-for-version-1150).

## Compilar con la configuración guardada de HandGI

Abre `Build-Release-With-Installed-HandGI.cmd` con doble clic en el Explorador, o
ejecuta este comando desde una consola de PowerShell visible en la raíz del repositorio.

```powershell
.\Build-Release-With-Installed-HandGI.cmd
```

Este acceso ejecuta `Build-Release.cmd -CaptureInstalledHandGI`. Al elegirlo,
autorizas que la configuración guardada de HandGI de tu usuario de Windows, incluidos
sus perfiles y gestos, actualice [el archivo maestro](../config/HandGI.ReleaseSettings.json)
antes de empaquetar. Para compilar con el maestro que ya está en el proyecto,
ejecuta `.\Build-Release.cmd`. Los cuatro signos con la palma hacia arriba o hacia abajo, los dos signos de perfil,
los cuatro signos inclinados, el filtro adaptativo de ruido, **Alt+Tab**,
**Ctrl+Tab** y los bloqueos de tecla ya forman parte de HandGI. La versión
1.15.0 incluye ocho secuencias. Siete están activadas y **Move Window 2**
está desactivada. Todas tienen un umbral de confianza del 55 % y un tiempo
de bloqueo de 25 ms. En **Statics**, la palma derecha hacia arriba sube el
volumen y hacia abajo lo baja. **Peace and love** activa o desactiva el silencio.
Los dos signos del pulgar están desactivados. El control por gestos empieza
en pausa. No hace falta capturar un perfil para incluir estas funciones.

**Si ya desinstalaste Tlachihuani, usa el mismo comando.** El lanzador lee
`%LOCALAPPDATA%\XAIHT\Tlachihuani\HandGI` con la cuenta que configuró los gestos.
Si HandGI sigue instalado, la captura se hace en la etapa 2. Si se desinstaló,
la captura pasa a la etapa 4 y usa el lector de HandGI que se acaba de compilar
en la etapa 3. Puedes hacerlo sin reinstalar la versión anterior y sin encender
la cámara.

Después de desinstalar, conserva `settings.json`, la carpeta `profiles` y las
copias de la biblioteca de gestos o del diagrama anterior. Una biblioteca
guardada vacía es válida. Si faltan los ajustes o ambas copias de la biblioteca
y del diagrama, la captura se detiene y conserva el maestro anterior.

La etiqueta estable local de mayor versión numérica determina el número de la
distribución. Se compila el árbol de trabajo actual, incluidos sus cambios locales.
La etapa `restore` recupera las dependencias. Al iniciar, la consola enumera las
nueve etapas. Marca cada una como **EN CURSO**, muestra el tiempo transcurrido
cada 20 segundos y registra **TERMINADA** o **FALLIDA**. El registro queda en
`artifacts\release-builds\<ejecución>\build.log`.

Antes de entregar el ZIP, el compilador extrae del MSI el archivo de HandGI,
comprueba su SHA-256 contra la captura inicial y vuelve a leer tus datos con el
lector de la captura y con el del MSI. Si guardas parámetros distintos después
de la captura, la comparación indica el campo que cambió y conserva el ZIP anterior.
La captura ya habrá actualizado `config/HandGI.ReleaseSettings.json`. Si una etapa
posterior falla, el archivo maestro conserva los ajustes capturados.

Cuando veas **READY**, tendrás `dist\Tlachihuani_Release_v<versión>_Win11x64.zip` y
su archivo `.zip.sha256`. Si abriste el lanzador con doble clic, pulsa una tecla
después de leer el resultado. Desde PowerShell o CI, el lanzador devuelve el
código de salida de la compilación, disponible en PowerShell como `$LASTEXITCODE`.

## Hosted prompt integration · 23 November review

The website path now carries real prompts and answers to an explicitly approved
running Tlamatini account through XT's outgoing HTTPS connection and the local
Remote-Controller adapter. It does not open an inbound port or add website launch,
shutdown or phone-audio controls. Diagnostics remain inert and separate from typed
commands. Retries retain identity, receipts survive reload, and full answers use
validated account-bound chunks. Ask Execs follows the existing selective policy;
Netstat is exempt, whereas the tested Executer action displayed approval.

Physical-phone English prompt/answer, reload and approval display were observed.
Real denial/no-execution and cancellation were not completed before tests stopped.
The wording-only website candidate was built but not promoted. Read the
[current integration guide](xaiht-link.md) and [dated evidence](verification/2026-11-23-hosted-prompts.md) before making
installation or release-acceptance claims. This pass changes documentation only;
existing version identifiers and installed services remain unchanged.

## Build-machine prerequisites

Use Windows x64 with Git, Python 3.10 or later on PATH, the .NET SDK pinned in
`global.json`, and the Windows .NET Framework 4.x compiler. Dependency restore,
the pinned WiX tool and private CPython/libtorrent downloads need network access
on their first use. Caches and scratch space stay inside `artifacts`; client
machines need none of these development tools.

The builder keeps its own NuGet package folder, `artifacts\release-cache\packages`,
separate from your usual `%USERPROFILE%\.nuget\packages`. A package your development
builds already have is therefore downloaded again the first time a release build
needs it. HandGI's graphics-card packages are large: `Microsoft.ML.OnnxRuntime.DirectML`,
`Microsoft.AI.DirectML`, `Microsoft.ML.OnnxRuntime.Managed`, `System.Numerics.Tensors`
and the Windows SDK projection `Microsoft.Windows.SDK.NET.Ref`.

## When restore stalls

Restore resolves packages and writes generated build files. It does not revert
source edits. A long wait at `Tlachihuani.slnx  Restore (…s)` can indicate a slow
download. If you cancel the run, wait for it to stop before changing the cache.
To reuse packages already present in the development cache, copy the matching
versions into the builder's folder, then run `Build-Release.cmd` again.

```powershell
$from = "$env:USERPROFILE\.nuget\packages"; $to = 'C:\Development\XAIHT\repo\Tlachihuani\artifacts\release-cache\packages'; foreach ($p in 'microsoft.ai.directml\1.15.4','microsoft.ml.onnxruntime.directml\1.24.4','microsoft.ml.onnxruntime.managed\1.24.4','system.numerics.tensors\9.0.0','microsoft.windows.sdk.net.ref\10.0.19041.57') { robocopy "$from\$p" "$to\$p" /E /R:2 /W:2 /NFL /NDL /NJH /NJS /NP | Out-Null; if ($LASTEXITCODE -lt 8) { "OK      $p" } else { "FAILED  $p (code $LASTEXITCODE)" } }
```

Check [HandGI's package lock](../src/Tlachihuani.HandGI/packages.lock.json)
for the four managed and graphics dependencies. The Windows SDK reference pack
is separate. The example includes the pack used in the recorded recovery.
Locked restore checks the dependency graph. If a copy is incomplete or damaged,
replace it from a trusted source. For the 27 November 2026 incident, see the
[verification record](verification/2026-11-27-handgi.md#the-101-package-with-handgi).

If an earlier run was cancelled with Ctrl+C, its failure can read "SDK could not be
resolved by the SDK resolver because the worker node was shut down". That message
comes from the cancellation itself, not from a fault in the build.

## Compiler marker sharing errors in older checks

An older Flow Pills check could fail with an `IOException` while reading
`compiler.pid`, even after compilation succeeded. The fixture now publishes a
closed, complete process identity atomically, and the observer handles transient
file locks within its deadline. Use the repaired checkout and rerun
`Build-Release.cmd`; do not disable the lifetime checks or kill processes by name.
See the [reproduction and regression evidence](verification/2026-11-30-release-compiler-marker.md).

## Files for version 1.15.0

For the eight packaged HandGI gestures, run `Build-Release.cmd` with the standard master and `v1.15.0` as the highest stable local tag. Use the capture launcher only to replace that master with saved user settings. Check that the build reports `READY` and both filenames below. Ángela publishes the files together on GitHub.

- `dist/Tlachihuani_Release_v1.15.0_Win11x64.zip`
- `dist/Tlachihuani_Release_v1.15.0_Win11x64.zip.sha256`

Use the [1.15.0 release notes](releases/v1.15.0.md#download-checksum) for the download check. A checksum belongs to one exact ZIP and must be regenerated when the archive changes.

## Version and source

The product version is **1.15.0**. Confirm the builder reports `v1.15.0` or
`1.15.0` for this package. A documentation edit or GitHub channel label does
not stamp the binary version. A suffixed tag such as `v1.15.0-rc.1` is ignored.

Each invocation reads local Git tags again. The highest numeric stable tag in
`vX.Y.Z` or `X.Y.Z` form supplies the version; creation dates and lexical sorting
do not determine it. Prerelease tags are ignored. There must be a stable tag,
its commit must be an ancestor of HEAD, and its version must fit MSI's
255.255.65535 limits. Keep your local tags current before building; the command
does not fetch, create or move them.

The current working tree supplies the code, including local edits. The builder
stamps `Directory.Build.props` and internal Tlachihuani project dependency ranges
in lockfiles to the selected stable version, including internal ranges previously
pinned to a prerelease. On 7 December the documentation audit found 56 internal
preview entries across 12 lockfiles. The 1.15.0 version update also covers those ranges.
External package versions and hashes retain their locked values.
The build makes no Git commit, push or upload. The local `source.json` records the tag, checkout commit and whether Git reported edits before stamping or capturing settings. A capture run saves `HandGI.ReleaseSettings.json` in the run folder and prints its SHA-256 in the build log. A successful capture replaces the repository master immediately. If a later check fails, the previous ZIP stays in `dist` and the new master remains in the checkout.

## HandGI release settings

The release builder takes HandGI's initial configuration from [config/HandGI.ReleaseSettings.json](../config/HandGI.ReleaseSettings.json). The version 1 document contains the effective HandGI settings, named profiles, gesture definitions with their enabled states, and any captured copies of the three supported product models. `LastProfile` stores a filename so that HandGI can resolve the profile on another PC.

The [standard configuration](handgi.md#gestures-on-first-use) has eight
sequences. Seven are enabled and **Move Window 2** is disabled. All eight use
55% sign confidence and a 25 ms lock. None holds Alt or Ctrl. The enabled
static signs are **Right-Palm-Up Hand** (volume up), **Right-Palm-Down Hand**
(volume down) and **Peace and love** (mute toggle). Both thumb signs are off.
Hand control starts paused.

Existing gesture libraries take precedence, including deliberately empty ones.
Review custom shortcuts before distributing a captured profile. A saved key
lock chooses the hand and modifier for a future [Tab gesture](handgi.md#cycle-through-applications-or-tabs).
Startup never restores a key in the pressed state.

Use `Build-Release-With-Installed-HandGI.cmd` to capture and build even after
uninstalling. Both paths read the signed-in Windows user's saved files under
`%LOCALAPPDATA%\XAIHT\Tlachihuani\HandGI`. If HandGI has been removed, the
launcher uses the DLLs and models from this run's fresh `publish\HandGI` folder.
Only the post-uninstall path requires saved settings and a gesture library or
legacy diagram. An incomplete reader installation stops the build. The ordinary
`Build-Release.cmd` continues to use the versioned master.

For a standalone capture while HandGI is installed, run the first command from the repository root in a visible PowerShell window. It replaces the master using the installed HandGI reader and a private copy of the signed-in operator's data. The second command compares the current installation with the master, reports differing JSON paths and leaves the master intact.

```powershell
.\scripts\Capture-HandGIReleaseSettings.ps1
.\scripts\Capture-HandGIReleaseSettings.ps1 -VerifyOnly
```

To compare another build with the installed reader, add `-CompareDirectory` to `-VerifyOnly` and supply the directory containing that build's `Tlachihuani.HandGI.dll` and `Tlachihuani.HandGI.Core.dll`.

Older HandGI builds saved a two-hand resize as **Move window** (1). On first use,
HandGI reads it as **Resize window** (9) only when every finish stage locks
both hands on opposite corners. The first-use and reader checks allow this
one-way migration. A one-hand claw stays **Move window**. The captured file
and its copy in the MSI must still match byte for byte. Gesture order, enabled
states, timings, confidence and ordered transitions must match as well.

Ordinary builds read the versioned file directly. The MSI installs exactly one copy under `Setup/HandGI.ReleaseSettings.json`. Before copying the ZIP to `dist`, the builder verifies the installed path and cabinet bytes against the master, then tests first-run behavior with the HandGI binaries extracted from that MSI and the camera off. See [how HandGI handles existing profiles and gestures](handgi.md#gestures-on-first-use).

## What the command does

1. Acquires a build lock and creates fresh staging under `artifacts/release-builds`.
2. Tests numeric tag selection and version stamping, then stamps the product.
3. For a capture build with HandGI installed, reads the saved settings and replaces
   the master. After uninstall this step moves to immediately after step 5.
4. Restores locked dependencies, builds and runs the lifecycle checks and the
   Remote-Controller checks.
5. Runs the publish build for Service, Control, Tray, Jobs, RCServer and HandGI
   (with its three models) for Windows x64 with private runtimes. This step also
   prepares the hash-pinned CPython and libtorrent runtime for Jobs.
6. Creates the offline guide, MSI, wizards, ZIP and checksum.
7. Checks every MSI cabinet file against the published bytes, the startup-choice
   condition, shortcuts, service startup types, Windows registration metadata, the
   packaged HandGI settings bytes and HandGI's first start with the camera off.
8. Checks the ZIP name and digest in the checksum file, the six-file ZIP allowlist, CRC, manifest, file sizes and SHA-256 hashes,
   and that Installer.exe embeds exactly the verified MSI.
9. For a capture build, verifies the MSI settings against the initial capture
   and compares how the original capture reader and the MSI reader interpret
   the saved data.
10. Copies the verified ZIP and checksum into `dist`. Failed builds leave previous
    release files intact. Each successful rebuild replaces the same version's ZIP;
    other versions remain. Logs and staging are retained for inspection.

The console counts 7 stages for `Build-Release.cmd` and 9 for
`Build-Release-With-Installed-HandGI.cmd`.

Ángela uploads `dist/Tlachihuani_Release_v<version>_Win11x64.zip` and its `.zip.sha256` to the
corresponding GitHub release together. Keep both filenames unchanged. Do not upload the checkout or `artifacts` directory.

## New-user experience

The user extracts the ZIP and opens Installer.exe from their normal Windows
session. **Show XT at Windows sign-in (all users of this PC)** starts checked.
This optional common Startup shortcut applies to all Windows users. Start menu and
Desktop shortcuts are always installed. The review page shows the exact choice.
UAC is requested only for installation/removal; the original Windows operator
remains the delegated service operator when another administrator approves it.

After successful interactive setup without a restart requirement, the original
unelevated wizard tries to launch XT once. All three services remain stopped.
Unattended setup skips that launch. If the entire wizard was run elevated, the
result directs the user to the normal Desktop shortcut instead of launching an
elevated tray. Login startup never starts services. All three services are Manual
and stay stopped after reboot. **Start Services** attempts the primary service,
Jobs/Torrenter, Remote-Controller, HandGI and Flow Pills. Opening Flow Pills runs
no flow. A fresh installed HandGI launch opens the selected or available camera
and applies the saved hand-control setting. Pausing leaves capture running. **Stop Services**
stops the components and leaves XT available. **Exit Tray…** lets the user hide
XT and keep background work running, end everything and exit, or cancel.

Windows Installed apps and Control Panel offer native removal. Uninstall removes
package-owned shortcuts, registry entries, services and binaries, while keeping
downloads, protected identities and job history. See the [setup guide](../packaging/setup/README.md).

## Release acceptance

Package verification is automatic. On a visible clean Windows QA machine, also
test installation with startup checked and unchecked, ordinary-user XT launch,
Desktop/Start reopening, a real reboot, service start/stop, and Control Panel
removal. The [visible setup harness](../scripts/Test-Setup.ps1) supports isolated
SCM tests and Windows Sandbox. `Test-Setup.ps1` tests
`artifacts\setup\<version>\windows-x64`, which `scripts\Build-Setup.ps1` writes (with
`-Isolated` it builds and tests a separate QA package); it does not test the `dist` ZIP
from `Build-Release.cmd`. Run `.\scripts\Build.ps1 -Mode Publish` and
`.\scripts\Build-Setup.ps1` first. An isolated fixture does not certify the real
Torrenter engine. The package is unsigned until the publisher supplies a signing
certificate; checksums are integrity checks, not publisher authentication.
