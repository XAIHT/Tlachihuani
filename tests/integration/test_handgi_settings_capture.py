"""Exercise release capture on private fixtures, through HandGI's real camera-free readers."""
import base64
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("capture_handgi", ROOT / "scripts/capture_handgi_settings.py")
capture = importlib.util.module_from_spec(spec)
spec.loader.exec_module(capture)
APP = Path(os.environ.get("HANDGI_CAPTURE_TEST_APP", Path(os.environ.get("ProgramFiles", ".")) / "XAIHT/Tlachihuani/HandGI"))
READER = ROOT / "tools/ReleaseSettingsReader/bin/Release/net10.0-windows/ReleaseSettingsReader.dll"


class ReaderParityTests(unittest.TestCase):
    def setUp(self):
        self.finish = {"IsFinish": True, "LeftSign": "Front Left Hand Frame", "RightSign": "Back Right Hand Frame",
                       "LeftLock": True, "RightLock": True}
        self.gesture = {"Action": 1, "Enabled": True, "MinimumConfidence": 0.55,
                        "Sequence": {"States": [{"IsFinish": False}, self.finish],
                                     "Transitions": [{"From": "a", "To": "b"}, {"From": "b", "To": "c"}]}}

    def compare(self, **changes):
        old = {"Gestures": [self.gesture]}
        new = {"Gestures": [{**self.gesture, "Action": 9, **changes}]}
        return list(capture.reader_differences(old, new))

    def test_only_two_locked_opposite_frames_migrate_and_capture_stays_original(self):
        self.assertEqual(self.compare(), [])
        self.assertEqual(self.gesture["Action"], 1)
        second = {**self.finish, "LeftSign": "Back Left Hand Frame", "RightSign": "Front Right Hand Frame"}
        self.gesture["Sequence"]["States"].append(second)
        self.assertEqual(self.compare(), [])
        second["RightLock"] = False
        self.assertEqual(self.compare(), ["$.Gestures[0].Action"])

    def test_other_actions_and_nonqualifying_finishes_still_fail(self):
        self.assertEqual(self.compare(Action=3), ["$.Gestures[0].Action"])
        for change in ({"LeftLock": False}, {"RightLock": False}, {"LeftSign": "Claw closed"},
                       {"RightSign": "Front Right Hand Frame"}, {"IsFinish": False}):
            with self.subTest(change=change), patch.dict(self.finish, change):
                self.assertEqual(self.compare(), ["$.Gestures[0].Action"])
        self.gesture["Action"] = 9
        self.assertEqual(self.compare(Action=1), ["$.Gestures[0].Action"])

    def test_migration_cannot_hide_other_changes(self):
        seq = self.gesture["Sequence"]
        changed = self.compare(Enabled=False, MinimumConfidence=0.7,
                               Sequence={**seq, "Transitions": seq["Transitions"][::-1]})
        self.assertIn("$.Gestures[0].Enabled", changed)
        self.assertIn("$.Gestures[0].MinimumConfidence", changed)
        self.assertIn("$.Gestures[0].Sequence.Transitions[0].From", changed)
        self.assertEqual(list(capture.differences({"Action": 1}, {"Action": 9})), ["$.Action"])


class CaptureTests(unittest.TestCase):
    def setUp(self):
        scratch = ROOT / "artifacts/verification/handgi-capture-tests"
        scratch.mkdir(exist_ok=True, parents=True)
        temp = tempfile.TemporaryDirectory(dir=scratch)
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.user = self.root / "user"
        (self.user / "profiles").mkdir(parents=True)

    def write_slot(self, name, document):
        payload = json.dumps(document)
        (self.user / name).write_text(json.dumps({"Revision": 1, "Payload": payload,
                                                  "Sha256": capture.digest(payload.encode())}), encoding="utf-8")

    def read_installed(self):
        return capture.capture(APP, self.user, READER, self.root)["HandGI"]

    def test_post_uninstall_rejects_missing_inputs_before_reading_defaults(self):
        app = self.root / "app"
        app.mkdir()
        for name in capture.ASSEMBLIES:
            (app / name).write_bytes(b"fixture")
        with self.assertRaisesRegex(ValueError, "settings.json"):
            capture.capture(app, self.user, READER, self.root, require_saved=True)
        (self.user / "settings.json").write_text('{"PalmThreshold": 0.73}')
        with self.assertRaisesRegex(ValueError, "gesture library"):
            capture.capture(app, self.user, READER, self.root, require_saved=True)

    @unittest.skipUnless(READER.is_file() and (APP / capture.ASSEMBLIES[0]).is_file(), "Build ReleaseSettingsReader and select a HandGI installation")
    def test_post_uninstall_accepts_explicit_empty_library_and_preserves_settings(self):
        self.write_slot("gestures.library.json.slot-a", {"FormatVersion": 1, "Gestures": []})
        (self.user / "settings.json").write_text('{"PalmThreshold": 0.73}')
        original = {p: p.read_bytes() for p in self.user.rglob("*") if p.is_file()}
        data = capture.capture(APP, self.user, READER, self.root, require_saved=True)["HandGI"]
        self.assertEqual(data["Gestures"], [])
        self.assertEqual(data["Settings"]["PalmThreshold"], 0.73)
        self.assertEqual(original, {p: p.read_bytes() for p in self.user.rglob("*") if p.is_file()})

    @unittest.skipUnless(READER.is_file() and (APP / capture.ASSEMBLIES[0]).is_file(), "Build ReleaseSettingsReader and select a HandGI installation")
    def test_external_profile_legacy_rows_and_recovered_diagram(self):
        external = self.root / "my-external.json"
        old = {"Version": 1, "Name": "Legacy", "Classes": [{"Name": "Custom", "Action": "VolumeUp"}],
               "Samples": {"Labels": [0], "Data": base64.b64encode(bytes(66 * 4)).decode()}}
        external.write_text(json.dumps(old), encoding="utf-8")
        (self.user / "profiles/inactive.json").write_text(json.dumps(old), encoding="utf-8")
        (self.user / "profiles/unrelated.json").write_text('{"unrelated": true}', encoding="utf-8")
        (self.user / "settings.json").write_text(json.dumps({"LastProfile": str(external)}), encoding="utf-8")
        node = "cdfd828b-12e6-483d-98fe-046e9992b8f6"
        self.write_slot("move-window.gesture.json.slot-b", {"FormatVersion": 2, "StartStateId": node,
                        "States": [{"Id": node, "LeftSign": "Open hand", "RightSign": "Closed fist", "IsFinish": True}], "Transitions": []})
        data = self.read_installed()
        self.assertEqual(data["Settings"]["LastProfile"], external.name)
        self.assertEqual(data["Profiles"], {external.name: old, "inactive.json": old})
        self.assertEqual([(g["Name"], g["Enabled"]) for g in data["Gestures"]], [("Move window", False)])
        self.assertEqual(data["Gestures"][0]["Sequence"]["StartStateId"], node)

    @unittest.skipUnless(READER.is_file() and (APP / capture.ASSEMBLIES[0]).is_file(), "Build ReleaseSettingsReader and select a HandGI installation")
    def test_recovered_empty_library_and_invalid_profile(self):
        self.write_slot("gestures.library.json.slot-b", {"FormatVersion": 1, "Gestures": []})
        (self.user / "gestures.library.json.slot-a").write_bytes(b"broken")
        self.assertEqual(self.read_installed()["Gestures"], [])
        (self.user / "profiles/bad.handgi.json").write_text('{"Version": 2, "Samples": {"Labels": [0]}}', encoding="utf-8")
        with self.assertRaises(subprocess.CalledProcessError):
            self.read_installed()

    def test_model_cache_and_packaged_model_fall_back_by_hash(self):
        app = self.root / "app"
        for root in (app, self.user):
            (root / "models").mkdir(parents=True)
        model = b"pinned"
        catalog = [{"FileName": "test.task", "Bytes": len(model), "Sha256": capture.digest(model)}]
        installed = app / "models/test.task"
        cache = self.user / "models/test.task"
        installed.write_bytes(model)
        cache.write_bytes(b"bad")
        self.assertEqual(capture.capture_models(catalog, app, self.user), {})
        installed.write_bytes(b"bad")
        with self.assertRaisesRegex(ValueError, "no verified copy"):
            capture.capture_models(catalog, app, self.user)
        cache.write_bytes(model)
        self.assertEqual(capture.capture_models(catalog, app, self.user), {"test.task": base64.b64encode(model).decode()})

    def test_changed_core_aborts_capture(self):
        app = self.root / "app"
        app.mkdir()
        for name in capture.ASSEMBLIES:
            (app / name).write_bytes(b"before")

        def switch_core(args, **kwargs):
            (app / "Tlachihuani.HandGI.Core.dll").write_bytes(b"after")
            Path(args[-1]).write_text(json.dumps({"ModelCatalog": []}), encoding="utf-8")

        with patch.object(capture.subprocess, "run", side_effect=switch_core):
            with self.assertRaisesRegex(RuntimeError, "replaced during capture"):
                capture.capture(app, self.user, READER, self.root)


if __name__ == "__main__":
    unittest.main()
