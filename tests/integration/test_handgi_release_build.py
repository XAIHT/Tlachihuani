"""Exercise the real release orchestrator with a private installation and tiny package doubles."""
import os
import re
from pathlib import Path
import shutil
import subprocess
import tempfile
import unicodedata
import unittest

ROOT = Path(__file__).resolve().parents[2]
BUNDLE = "Tlachihuani-1.3.0-windows-x64.zip"
MASTER = "HandGI.ReleaseSettings.json"

# The builder invokes these project scripts normally. Only expensive leaf operations
# are substituted; sequencing, input selection, hashing, progress and dist are real.
SCRIPTS = {
    "scripts/release_version.py":
        'print(\'{"version":"1.3.0","tag":"v1.3.0","commit":"fixture","working_tree_modified":false}\')',
    "scripts/Build.ps1": r"""
param($Mode, $PublishDirectory, [switch]$Rebuild)
if ($Mode -eq 'Check') { [IO.File]::WriteAllText((Join-Path $PWD 'build-mode.txt'), $Rebuild.IsPresent.ToString()) }
if ($Mode -eq 'Publish') { [void][IO.Directory]::CreateDirectory((Join-Path $PublishDirectory 'HandGI')) }
""",
    "scripts/Build-Setup.ps1": r"""
param($PublishDirectory, $WorkDirectory, $OutputDirectory)
if ($env:HANDGI_TEST_CASE -eq 'source-replaced') {
    [IO.File]::WriteAllText((Join-Path $PWD 'config\HandGI.ReleaseSettings.json'), 'replacement')
}
[void][IO.Directory]::CreateDirectory($WorkDirectory)
[IO.File]::WriteAllText((Join-Path $WorkDirectory 'Tlachihuani.msi'), 'fixture MSI')
$dir = Join-Path $OutputDirectory '1.3.0'
[void][IO.Directory]::CreateDirectory($dir)
$archive = Join-Path $dir 'Tlachihuani-1.3.0-windows-x64.zip'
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
param($HandGIUserDirectory, $OutputPath, $InstallDirectory, $CompareDirectory, [switch]$VerifyOnly)
# Record exactly what the builder requested; fixtures deliberately use different data roots.
if (!$HandGIUserDirectory) { throw 'Missing explicit HandGI user directory.' }
$installed = [IO.File]::ReadAllText((Join-Path $HandGIUserDirectory 'settings.json'))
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
        for name in ("Build-Release.ps1", "Assert-Visible.ps1"):
            shutil.copyfile(ROOT / "scripts" / name, scripts / name)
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
        for file in ("Tlachihuani.HandGI.dll", "Tlachihuani.HandGI.Core.dll", "Tlachihuani.HandGI.exe"):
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
        env = dict(os.environ, LOCALAPPDATA=str(local), PROGRAMFILES=str(programs),
                   TLACHIHUANI_USER_DIR=str(sandbox.parent), HANDGI_TEST_CASE=scenario)
        capture = scenario != "ordinary-build"
        success = scenario in ("success", "ordinary-build")
        command = ["powershell.exe", "-NoProfile", "-ExecutionPolicy", "RemoteSigned", "-File", str(scripts / "Build-Release.ps1")]
        if capture:
            command.append("-CaptureInstalledHandGI")
        result = subprocess.run(command, cwd=repo, env=env)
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

    def test_ordinary_build_keeps_existing_master_and_does_not_capture(self):
        self.run_build("ordinary-build")

    def test_captures_installed_profile_and_verifies_final_msi(self):
        self.run_build("success")

    def test_master_replaced_before_packaging_blocks_dist(self):
        self.run_build("source-replaced")

    def test_installed_runtime_disagreement_blocks_dist(self):
        self.run_build("recognition-differs")


if __name__ == "__main__":
    unittest.main()
