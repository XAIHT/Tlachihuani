"""Release ordering and product stamping must not loosen dependency pins."""
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("release_version", ROOT / "scripts/release_version.py")
release = importlib.util.module_from_spec(spec)
spec.loader.exec_module(release)


class ReleaseVersionTests(unittest.TestCase):
    def test_numeric_order_and_prereleases(self):
        self.assertEqual(release.latest_tag(["v0.9.9", "v0.10.0", "v1.0.0-rc1", "notes"]), ("v0.10.0", "0.10.0"))
        self.assertEqual(release.latest_tag(["v0.2.1", "1.2.0"]), ("1.2.0", "1.2.0"))

    def test_new_tag_is_selected_on_every_call(self):
        tags = ["v0.2.0"]
        self.assertEqual(release.latest_tag(tags)[1], "0.2.0")
        tags.append("v0.2.1")
        self.assertEqual(release.latest_tag(tags)[1], "0.2.1")

    def test_missing_and_unsupported_versions_fail(self):
        for tags in ([], ["v1.2.3.4"], ["v01.2.3"], ["v256.0.0"], ["v1.256.0"], ["v1.0.65536"]):
            with self.subTest(tags=tags), self.assertRaises(ValueError):
                release.latest_tag(tags)

    def test_stamp_preserves_external_dependencies_and_is_repeatable(self):
        scratch = ROOT / "artifacts/verification/version-tests"
        scratch.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=scratch) as directory:
            root = Path(directory)
            (root / "src/Example").mkdir(parents=True)
            props = root / "Directory.Build.props"
            original_props = "<Project>\r\n<PropertyGroup><Version>1.3.0</Version></PropertyGroup>\r\n</Project>".encode("utf-8-sig")
            props.write_bytes(original_props)
            lock = root / "src/Example/packages.lock.json"
            packages = {
                "tlachihuani.core": {"type": "Project"},
                "tlachihuani.contracts": {"type": "Project"},
                "tlachihuani.client": {"type": "Project", "dependencies": {
                    "Tlachihuani.Core": "[1.3.0-preview.1, )", "Tlachihuani.Contracts": "[1.3.0, )",
                    "Tlachihuani.External": "[1.3.0-preview.1, )", "Microsoft.Extensions.Hosting": "[10.0.12, )"}},
                "Tlachihuani.External": {"type": "Transitive", "resolved": "1.3.0-preview.1", "contentHash": "unchanged",
                                         "dependencies": {"Tlachihuani.Core": "[1.3.0-preview.1, )"}},
            }
            document = {"version": 1, "dependencies": {"net10.0-windows7.0": packages, "net10.0-windows7.0/win-x64": {}}}
            original = json.dumps(document, indent=3).replace("\n", "\r\n").encode("utf-8-sig")
            lock.write_bytes(original)
            release.stamp(root, "1.4.0")
            first = lock.read_bytes()
            release.stamp(root, "1.4.0")
            self.assertEqual(first, lock.read_bytes())
            expected = original.replace(b'"Tlachihuani.Core": "[1.3.0-preview.1, )"', b'"Tlachihuani.Core": "[1.4.0, )"', 1)
            expected = expected.replace(b'"Tlachihuani.Contracts": "[1.3.0, )"', b'"Tlachihuani.Contracts": "[1.4.0, )"')
            self.assertEqual(first, expected)
            self.assertEqual(props.read_bytes(), original_props.replace(b"1.3.0", b"1.4.0"))


if __name__ == "__main__":
    unittest.main()
