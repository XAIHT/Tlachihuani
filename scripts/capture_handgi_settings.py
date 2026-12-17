"""Capture the current operator's HandGI configuration for a future package."""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import stat
import subprocess
import sys
import tempfile

LIBRARY_NAMES = tuple(base + slot for base in ("gestures.library.json", "move-window.gesture.json")
                      for slot in (".slot-a", ".slot-b"))
ASSEMBLIES = ("Tlachihuani.HandGI.dll", "Tlachihuani.HandGI.Core.dll")
# Persisted GestureDesktopAction numbers, independent of their order in the editor.
MOVE_WINDOW, RESIZE_WINDOW = 1, 9
OPPOSITE_FRAMES = (("Front Left Hand Frame", "Back Right Hand Frame"),
                   ("Back Left Hand Frame", "Front Right Hand Frame"))


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def digest(data):
    return hashlib.sha256(data).hexdigest()


def file_exists(path):
    try:
        mode = path.stat().st_mode
    except FileNotFoundError:
        return False
    if not stat.S_ISREG(mode):
        raise ValueError("Expected a HandGI file at " + str(path))
    return True


def inputs(user_dir):
    files = {}
    for name in ("settings.json", *LIBRARY_NAMES):
        path = user_dir / name
        if file_exists(path):
            files[name] = path
    try:
        profile_paths = sorted((user_dir / "profiles").iterdir())
    except FileNotFoundError:
        profile_paths = []
    for path in profile_paths:
        if path.suffix.lower() != ".json" or path.is_dir():
            continue
        try:
            document = read_json(path)
        except (ValueError, UnicodeError) as error:
            raise ValueError("Unreadable JSON in the HandGI profiles folder: " + str(path)) from error
        # Both the Trainer and the dynamic gesture exporter use *.handgi.json. The latter
        # writes a FormatVersion/Gesture document and the library already owns those definitions.
        if not isinstance(document, dict) or ("FormatVersion" in document and "Classes" not in document):
            continue
        if not path.name.lower().endswith(".handgi.json") and not isinstance(document.get("Classes"), list):
            continue
        files["profiles/" + path.name] = path
    if "settings.json" in files:
        selected = read_json(files["settings.json"]).get("LastProfile")
        if selected:
            path = Path(selected)
            if not path.is_absolute():
                path = user_dir / "profiles" / path
            if not file_exists(path):
                raise ValueError("HandGI's selected profile is missing: " + str(path))
            if path.suffix.lower() != ".json":
                raise ValueError("The selected profile must have a JSON file name: " + path.name)
            key = next((k for k in files if k.casefold() == ("profiles/" + path.name).casefold()), "profiles/" + path.name)
            existing = files.get(key)
            if existing and existing.resolve() != path.resolve() and existing.read_bytes() != path.read_bytes():
                raise ValueError("Two distinct profiles have the same file name: " + path.name)
            files[key] = path
    return files


def assembly_hashes(directory):
    return {name: digest((directory / name).read_bytes()) for name in ASSEMBLIES}


def capture_models(catalog, installed, user_dir):
    """Use the installed model pins and its application-before-user search order."""
    models = {}
    for spec in catalog:
        name = spec["FileName"]
        if Path(name).name != name or not name:
            raise ValueError("Invalid model name in the installed HandGI catalog")
        verified = False
        for root in (installed, user_dir):
            path = root / "models" / name
            try:
                data = path.read_bytes()
            except FileNotFoundError:
                continue
            if len(data) == spec["Bytes"] and digest(data).lower() == spec["Sha256"].lower():
                verified = True
                if root == user_dir:
                    models[name] = base64.b64encode(data).decode("ascii")
            elif root == user_dir and verified:
                print("Ignoring damaged unused camera model cache: " + name, file=sys.stderr)
        if not verified:
            raise ValueError("Installed HandGI has no verified copy of model " + name)
    return models


def capture(installed, user_dir, reader, scratch, compare=None, *, require_saved=False):
    if not user_dir.is_dir():
        raise ValueError("No saved HandGI user data at " + str(user_dir))
    directories = [installed] if compare is None else [installed, compare]
    assemblies = {directory: assembly_hashes(directory) for directory in directories}
    # The chosen HandGI deserializer selects a slot on a private copy. The operator's
    # files stay read-only, including while an open editor saves another revision.
    scratch.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=scratch, prefix="handgi-capture-") as directory:
        snapshot = Path(directory)
        if snapshot.resolve().parent != scratch.resolve():
            raise ValueError("Unexpected capture directory")
        paths = inputs(user_dir)
        # With no installation, never mistake an empty or partially cleared
        # data directory for a request to ship a new user's defaults.
        if require_saved:
            if "settings.json" not in paths:
                raise ValueError("Missing saved HandGI settings.json in " + str(user_dir))
            if not any(name in paths for name in LIBRARY_NAMES):
                raise ValueError("Missing saved HandGI gesture library or legacy diagram in " + str(user_dir))
        hashes = {}
        for key, src in paths.items():
            data = src.read_bytes()
            hashes[key] = digest(data)
            target = snapshot / key
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(data)
        env = dict(os.environ, TLACHIHUANI_USER_DIR=str(snapshot / "reader-logs"))
        readings = []
        for index, directory in enumerate(directories):
            dump = snapshot / f"effective-{index}.json"
            subprocess.run(["dotnet", str(reader), str(directory), str(snapshot), str(dump)], check=True, env=env)
            readings.append(read_json(dump))
        effective = readings[0]
        if compare is not None:
            changed = list(reader_differences(effective, readings[1]))
            if changed:
                raise ValueError("Installed and development readers differ: " + ", ".join(changed[:20]))
        models = capture_models(effective["ModelCatalog"], installed, user_dir)
        if any(assembly_hashes(directory) != assemblies[directory] for directory in directories):
            raise RuntimeError("HandGI was replaced during capture. Run capture again.")
        check = {key: digest(src.read_bytes()) for key, src in inputs(user_dir).items()}
        if hashes != check:
            raise RuntimeError("The saved configuration changed during capture. Run capture again.")
        settings = effective["Settings"]
        if settings.get("LastProfile"):
            settings["LastProfile"] = Path(settings["LastProfile"]).name
        profiles = {key.split("/", 1)[1]: read_json(snapshot / key) for key in paths if key.startswith("profiles/")}
        return {"FormatVersion": 1, "HandGI": {"Settings": settings, "Profiles": profiles,
                                              "Gestures": effective["Gestures"], "Models": models}}


def reader_differences(installed, packaged):
    """Allow only GestureLibrary.Upgrade's one-way migration between readers.

    Keep the original capture intact for the separate, strict comparison with the MSI.
    """
    expected = installed["Gestures"].copy()
    for i, (old, new) in enumerate(zip(expected, packaged["Gestures"])):
        if (type(old.get("Action")) is not int or old["Action"] != MOVE_WINDOW
                or new.get("Action") != RESIZE_WINDOW):
            continue
        finishes = [s for s in old["Sequence"]["States"] if s.get("IsFinish") is True]
        if finishes and all(s.get("LeftLock") is True and s.get("RightLock") is True
                            and (s.get("LeftSign"), s.get("RightSign")) in OPPOSITE_FRAMES
                            for s in finishes):
            expected[i] = {**old, "Action": RESIZE_WINDOW}
    yield from differences({**installed, "Gestures": expected}, packaged)


def differences(left, right, path="$"):
    if isinstance(left, dict) and isinstance(right, dict):
        for key in sorted(left.keys() | right.keys()):
            if key not in left or key not in right:
                yield path + "." + key
            else:
                yield from differences(left[key], right[key], path + "." + key)
    elif isinstance(left, list) and isinstance(right, list):
        if len(left) != len(right):
            yield path + ".length"
        for i, (a, b) in enumerate(zip(left, right)):
            yield from differences(a, b, f"{path}[{i}]")
    elif left != right or isinstance(left, bool) != isinstance(right, bool):
        yield path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--installed", required=True, type=Path)
    parser.add_argument("--user", required=True, type=Path, help="Installed user's HandGI data directory")
    parser.add_argument("--reader", required=True, type=Path)
    parser.add_argument("--compare", type=Path, help="Development HandGI directory for an effective profile, gesture and settings comparison")
    parser.add_argument("--scratch", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--verify-only", action="store_true")
    parser.add_argument("--require-saved", action="store_true",
                        help="After uninstall, require saved settings and a gesture library or legacy diagram")
    args = parser.parse_args()
    try:
        data = capture(args.installed, args.user, args.reader, args.scratch, args.compare,
                       require_saved=args.require_saved)
    except (OSError, ValueError, RuntimeError) as error:
        parser.exit(1, f"HandGI: {error}\n")
    if args.verify_only:
        paths = list(differences(read_json(args.output), data))
        if paths:
            parser.exit(1, f"HandGI: {len(paths)} differences from the saved configuration: " + ", ".join(paths[:20]) + "\n")
    else:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.NamedTemporaryFile(dir=args.output.parent, prefix=".handgi-", suffix=".tmp",
                                         delete=False, mode="w", encoding="utf-8", newline="\n") as f:
            tmp = Path(f.name)
            try:
                json.dump(data, f, ensure_ascii=False, indent=2, allow_nan=False)
                f.write("\n")
                f.flush()
                os.fsync(f.fileno())
            except BaseException:
                f.close()
                tmp.unlink(missing_ok=True)
                raise
        try:
            if list(differences(data, read_json(tmp))):
                raise ValueError("Capture failed its round-trip check.")
            os.replace(tmp, args.output)
        finally:
            tmp.unlink(missing_ok=True)
    print(("Verified" if args.verify_only else "Captured") + f" {len(data['HandGI']['Gestures'])} gestures "
          f"and {len(data['HandGI']['Profiles'])} profiles.  SHA-256 {digest(args.output.read_bytes())}")
    print(args.output)


if __name__ == "__main__":
    main()
