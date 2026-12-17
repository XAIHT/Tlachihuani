"""Exercise the real release orchestrator with a private installation and tiny package doubles."""
import hashlib
import os
import re
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unicodedata
import unittest

ROOT = Path(__file__).resolve().parents[2]
BUNDLE = "Tlachihuani_Release_v1.3.0_Win11x64.zip"
MASTER = "HandGI.ReleaseSettings.json"

# The builder invokes these project scripts normally. Only expensive leaf operations
# are substituted; sequencing, input selection, hashing, progress and dist are real.
SCRIPTS = {
    "scripts/release_version.py":
        'print(\'{"version":"1.3.0","tag":"v1.3.0","commit":"fixture","working_tree_modified":false}\')',
    "scripts/Build.ps1": r"""
param($Mode, $PublishDirectory, [switch]$Rebuild)
if ($Mode -eq 'Check') { [IO.File]::WriteAllText((Join-Path $PWD 'build-mode.txt'), $Rebuild.IsPresent.ToString()) }
if ($Mode -eq 'Publish') {
    $app=Join-Path $PublishDirectory 'HandGI'
    [void][IO.Directory]::CreateDirectory($app)
    [IO.File]::WriteAllText((Join-Path $app 'Tlachihuani.HandGI.dll'), 'published')
}
""",
    "scripts/Build-Setup.ps1": r"""
param($PublishDirectory, $WorkDirectory, $OutputDirectory)
if ($env:HANDGI_TEST_CASE -eq 'source-replaced') {
    [IO.File]::WriteAllText((Join-Path $PWD 'config\HandGI.ReleaseSettings.json'), 'replacement')
}
if ($env:HANDGI_TEST_CASE -eq 'uninstalled-edited') {
    [IO.File]::WriteAllText((Join-Path $env:LOCALAPPDATA 'XAIHT\Tlachihuani\HandGI\settings.json'), 'changed')
}
[void][IO.Directory]::CreateDirectory($WorkDirectory)
[IO.File]::WriteAllText((Join-Path $WorkDirectory 'Tlachihuani.msi'), 'fixture MSI')
$dir = Join-Path $OutputDirectory '1.3.0'
[void][IO.Directory]::CreateDirectory($dir)
$archive = Join-Path $dir 'Tlachihuani_Release_v1.3.0_Win11x64.zip'
[IO.File]::WriteAllText($archive, 'new archive')
[IO.File]::WriteAllText(($archive+'.sha256'), 'new checksum')
""",
    "tests/integration/test_release_version.py": r"""
import json, subprocess, sys, unittest

class FixtureRelease(unittest.TestCase):
    def test_fixture_stamp_returns_the_tag_used_by_the_package_double(self):
        stamp = json.loads(subprocess.check_output([sys.executable, "scripts/release_version.py", "--stamp"]))
        self.assertEqual(stamp["tag"], "v" + stamp["version"])
""",
    "tests/integration/check_setup_payload.py": r"""
from pathlib import Path
import shutil, sys
layout = Path(sys.argv[2]) / "installed-layout"
(layout / "HandGI").mkdir(parents=True)
(layout / "Setup").mkdir()
shutil.copyfile("config/HandGI.ReleaseSettings.json", layout / "Setup/HandGI.ReleaseSettings.json")
""",
    "tests/integration/check_setup_zip.py": "pass",
    "scripts/Capture-HandGIReleaseSettings.ps1": r"""
param($HandGIUserDirectory, $OutputPath, $InstallDirectory, $CompareDirectory, [switch]$VerifyOnly, [switch]$RequireSaved)
# Record exactly what the builder requested; fixtures deliberately use different data roots.
if (!$HandGIUserDirectory) { throw 'Missing explicit HandGI user directory.' }
$installed = [IO.File]::ReadAllText((Join-Path $HandGIUserDirectory 'settings.json'))
$reader = [IO.File]::ReadAllText((Join-Path $InstallDirectory 'Tlachihuani.HandGI.dll'))
if ($env:HANDGI_TEST_CASE -like 'uninstalled*') {
    if (!$RequireSaved -or $reader -ne 'published') { throw 'Expected fresh HandGI and retained settings.' }
} elseif ($RequireSaved -or $reader -ne 'fixture') { throw 'Expected original installed reader.' }
if ($VerifyOnly) {
    [IO.File]::WriteAllText((Join-Path $PWD 'verified.path'), $OutputPath)
    if (!(Test-Path -LiteralPath $CompareDirectory -PathType Container)) { throw 'Missing packaged directory.' }
    if ($env:HANDGI_TEST_CASE -eq 'recognition-differs') { throw 'Fixture installed and packaged readers disagree.' }
    if ([IO.File]::ReadAllText($OutputPath) -cne $installed) { throw 'Wrong settings supplied for final comparison.' }
} else {
    [IO.File]::WriteAllText((Join-Path $PWD 'captured.path'), $HandGIUserDirectory)
    [IO.File]::WriteAllText((Join-Path $PWD 'capture-output.path'), $OutputPath)
    [IO.File]::WriteAllText($OutputPath, $installed)
}
""",
}


@unittest.skipUnless(os.name == "nt", "The release builder uses a verified foreground Windows console")
class HandGIReleaseBuildTests(unittest.TestCase):
    def run_build(self, scenario):
        scratch = ROOT / "artifacts/verification/handgi-release-build-tests"
        scratch.mkdir(parents=True, exist_ok=True)
        isolated = tempfile.TemporaryDirectory(dir=scratch)
        self.addCleanup(isolated.cleanup)
        repo = Path(isolated.name)
        scripts = repo / "scripts"
        scripts.mkdir()
        shutil.copyfile(ROOT / "scripts/Assert-Visible.ps1", scripts / "Assert-Visible.ps1")
        shutil.copyfile(ROOT / "scripts/Build-Release.ps1", scripts / "ReleaseUnderTest.ps1")
        # Windows can recreate ProgramFiles when cmd starts PowerShell. Set the
        # fixture path inside that process so a real installation is never used.
        (scripts / "Build-Release.ps1").write_text(r"""
param([switch]$CaptureInstalledHandGI)
$env:ProgramFiles=Join-Path $PWD 'Program Files'
& "$PSScriptRoot\ReleaseUnderTest.ps1" -CaptureInstalledHandGI:$CaptureInstalledHandGI
if (!$?) { exit 1 }
""", encoding="utf-8")
        for name in ("Build-Release.cmd", "Build-Release-With-Installed-HandGI.cmd"):
            shutil.copyfile(ROOT / name, repo / name)
        for relative, source in SCRIPTS.items():
            target = repo / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(source, encoding="utf-8")
        local = repo / "Windows user data"
        installed = local / "XAIHT/Tlachihuani/HandGI"
        sandbox = repo / "artifacts/release-cache/user-state/HandGI"
        programs = repo / "Program Files"
        app = programs / "XAIHT/Tlachihuani/HandGI"
        app.mkdir(parents=True)
        if not scenario.startswith("uninstalled"):
            for file in ("Tlachihuani.HandGI.dll", "Tlachihuani.HandGI.Core.dll", "Tlachihuani.HandGI.exe"):
                if scenario == "partial" and file == "Tlachihuani.HandGI.dll":
                    continue
                (app / file).write_bytes(b"fixture")
        for directory, value in ((installed, "installed settings"), (sandbox, "sandbox settings")):
            directory.mkdir(parents=True)
            (directory / "settings.json").write_text(value, encoding="utf-8")
        (repo / "config").mkdir()
        (repo / "config" / MASTER).write_text("previous settings", encoding="utf-8")
        dist = repo / "dist"
        dist.mkdir()
        (dist / BUNDLE).write_bytes(b"previous archive")
        (dist / (BUNDLE + ".sha256")).write_bytes(b"previous checksum")
        env = dict(os.environ, LOCALAPPDATA=str(local),
                   TLACHIHUANI_USER_DIR=str(sandbox.parent), HANDGI_TEST_CASE=scenario)
        capture = scenario != "ordinary-build"
        success = scenario in ("success", "ordinary-build", "uninstalled")
        launcher = "Build-Release-With-Installed-HandGI.cmd" if capture else "Build-Release.cmd"
        command = ["cmd.exe", "/d", "/c", launcher]
        result = subprocess.run(command, cwd=repo, env=env)
        if scenario == "partial":
            self.assertNotEqual(result.returncode, 0)
            self.assertFalse((repo / "captured.path").exists())
            self.assertFalse((repo / "build-mode.txt").exists())
            self.assertEqual((repo / "config" / MASTER).read_bytes(), b"previous settings")
            self.assertEqual((dist / BUNDLE).read_bytes(), b"previous archive")
            return
        if capture:
            self.assertEqual(Path((repo / "captured.path").read_text(encoding="utf-8-sig")), installed)
        else:
            self.assertFalse((repo / "captured.path").exists())
            self.assertFalse((repo / "verified.path").exists())
        self.assertEqual((sandbox / "settings.json").read_text(), "sandbox settings")
        runs = list((repo / "artifacts/release-builds").iterdir())
        self.assertEqual(len(runs), 1)
        transcript = (runs[0] / "build.log").read_text(encoding="utf-8-sig", errors="replace").upper()
        transcript = "".join(c for c in unicodedata.normalize("NFD", transcript) if not unicodedata.combining(c))
        planned = re.findall(r"\[PENDIENTE\] (\d+/\d+)", transcript)
        running = list(dict.fromkeys(re.findall(r"\[EN CURSO\] (\d+/\d+)", transcript)))
        finished = re.findall(r"\[TERMINADA\] (\d+/\d+)", transcript)
        failures = re.findall(r"\[FALLIDA\] (\d+/\d+)", transcript)
        self.assertGreater(len(planned), 2)
        if success:
            self.assertEqual(running, planned)
            self.assertEqual(finished, planned)
            self.assertEqual(failures, [])
        else:
            self.assertEqual(running, planned[:len(running)])
            self.assertEqual(finished, running[:-1])
            self.assertEqual(failures, running[-1:])
            self.assertLess(len(running), len(planned))
            self.assertLess(transcript.rfind("[TERMINADA]"), transcript.rfind("[EN CURSO]"))
            self.assertLess(transcript.rfind("[EN CURSO]"), transcript.rfind("[FALLIDA]"))
        self.assertEqual((repo / "build-mode.txt").read_text(encoding="utf-8-sig"), str(capture))
        archive, checksum = (dist / BUNDLE).read_bytes(), (dist / (BUNDLE + ".sha256")).read_bytes()
        if success:
            self.assertEqual(result.returncode, 0)
            if capture:
                self.assertEqual(Path((repo / "capture-output.path").read_text(encoding="utf-8-sig")), runs[0] / MASTER)
                self.assertEqual((runs[0] / MASTER).read_bytes(), (repo / "config" / MASTER).read_bytes())
            else:
                self.assertFalse((runs[0] / MASTER).exists())
                self.assertEqual((repo / "config" / MASTER).read_bytes(), b"previous settings")
                self.assertEqual((runs[0] / "payload-check/installed-layout/Setup" / MASTER).read_bytes(), b"previous settings")
            self.assertIn("COMPILACION COMPLETA", transcript)
            self.assertEqual(archive, b"new archive")
            self.assertEqual(checksum, b"new checksum")
        else:
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("FALLIDA", transcript)
            self.assertNotIn("COMPILACION COMPLETA", transcript)
            self.assertEqual((archive, checksum), (b"previous archive", b"previous checksum"))
        if capture and scenario != "source-replaced":
            self.assertEqual(Path((repo / "verified.path").read_text(encoding="utf-8-sig")),
                             runs[0] / "payload-check/installed-layout/Setup" / MASTER)

    def test_renamed_zip_requires_matching_checksum_filename(self):
        scratch = ROOT / "artifacts/verification/handgi-release-build-tests"
        scratch.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=scratch) as folder:
            archive = Path(folder) / BUNDLE
            archive.write_bytes(b"fixture")
            digest = hashlib.sha256(archive.read_bytes()).hexdigest()
            archive.with_suffix(".zip.sha256").write_text(f"{digest}  old.zip\n", encoding="ascii")
            output = Path(folder) / "unpacked"
            result = subprocess.run([sys.executable, ROOT / "tests/integration/check_setup_zip.py",
                                     archive, output], capture_output=True, text=True)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("SHA-256 or ZIP filename mismatch", result.stderr)
            self.assertFalse(output.exists())

    def test_ordinary_build_keeps_existing_master_and_does_not_capture(self):
        self.run_build("ordinary-build")

    def test_captures_installed_profile_and_verifies_final_msi(self):
        self.run_build("success")

    def test_uninstalled_captures_retained_settings_using_this_publication(self):
        self.run_build("uninstalled")

    def test_uninstalled_changed_settings_block_dist(self):
        self.run_build("uninstalled-edited")

    def test_partial_installation_does_not_fall_back_to_fresh_reader(self):
        self.run_build("partial")

    def test_master_replaced_before_packaging_blocks_dist(self):
        self.run_build("source-replaced")

    def test_installed_runtime_disagreement_blocks_dist(self):
        self.run_build("recognition-differs")


if __name__ == "__main__":
    unittest.main()
