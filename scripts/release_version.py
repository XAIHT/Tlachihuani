"""Resolve release tags numerically and stamp only product-owned version fields."""
import argparse
import json
import re
import subprocess
from pathlib import Path
import xml.etree.ElementTree as ET

TAG = re.compile(r"v?(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\Z")
JSON_DECODER = json.JSONDecoder()
JSON_SEPARATOR = re.compile(r"[\s,:]*")
PROJECT_RANGE = re.compile(r"(\[\s*)\d+\.\d+\.\d+(?:[-+][\w.+-]+)?(\s*,\s*\))")


def latest_tag(tags):
    candidates = [(tuple(map(int, m.groups())), tag) for tag in tags if (m := TAG.fullmatch(tag))]
    if not candidates:
        raise ValueError("No stable release tag found. Expected vX.Y.Z (or X.Y.Z) in the local repository.")
    parts, tag = max(candidates)
    if parts[0] > 255 or parts[1] > 255 or parts[2] > 65535:
        raise ValueError("Latest tag exceeds Windows Installer version limits: " + tag)
    return tag, ".".join(map(str, parts))


def object_fields(text, start):
    """Yield each member and its original value offsets in an already validated JSON object."""
    cursor = JSON_SEPARATOR.match(text, start + 1).end()
    while text[cursor] != "}":
        key, key_end = JSON_DECODER.raw_decode(text, cursor)
        value_start = JSON_SEPARATOR.match(text, key_end).end()
        value, value_end = JSON_DECODER.raw_decode(text, value_start)
        yield key, value, value_start, value_end
        cursor = JSON_SEPARATOR.match(text, value_end).end()


def stamp_lock(text, version):
    json.loads(text)  # Reject malformed input before accepting any edits.
    root_start = len(text) - len(text.lstrip())
    edits = []
    for key, frameworks, groups_start, _ in object_fields(text, root_start):
        if key != "dependencies":
            continue
        for _, packages, group_start, _ in object_fields(text, groups_start):
            projects = {name.casefold() for name, package in packages.items()
                        if name.casefold().startswith("tlachihuani.") and package.get("type") == "Project"}
            for owner, record, record_start, _ in object_fields(text, group_start):
                if owner.casefold() not in projects or "dependencies" not in record:
                    continue
                for field, _, deps_start, _ in object_fields(text, record_start):
                    if field != "dependencies":
                        continue
                    for name, value, start, end in object_fields(text, deps_start):
                        if name.casefold() not in projects:
                            continue
                        match = PROJECT_RANGE.fullmatch(value)
                        if match is None:
                            raise ValueError(f"Unexpected internal project version range for {owner} → {name}: {value}")
                        stamped = match[1] + version + match[2]
                        if stamped != value:
                            edits.append((start, end, json.dumps(stamped)))
    for start, end, value in reversed(edits):
        text = text[:start] + value + text[end:]
    return text


def stamp(root, version):
    # Preserve the BOM, line endings and formatting. Prepare all edits before writing any file.
    props = root / "Directory.Build.props"
    original = props.read_bytes()
    source = original.decode("utf-8-sig")
    if len(ET.fromstring(source).findall(".//Version")) != 1:
        raise ValueError("Expected exactly one product Version in Directory.Build.props")
    edits = [(props, original, re.sub(r"<Version>[^<]+</Version>", "<Version>" + version + "</Version>", source))]
    for base in (root / "src", root / "tests", root / "tools"):
        for path in base.rglob("packages.lock.json"):
            original = path.read_bytes()
            edits.append((path, original, stamp_lock(original.decode("utf-8-sig"), version)))
    for path, original, text in edits:
        encoding = "utf-8-sig" if original.startswith(b"\xef\xbb\xbf") else "utf-8"
        stamped = text.encode(encoding)
        if stamped != original:
            path.write_bytes(stamped)


def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args], text=True, encoding="utf-8").strip()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument("--stamp", action="store_true")
    args = parser.parse_args()
    root = args.root.resolve()
    if Path(git(root, "rev-parse", "--show-toplevel")).resolve() != root:
        raise ValueError("Run against the Tlachihuani repository root.")
    tag, version = latest_tag(git(root, "tag", "--list").splitlines())
    ancestor = subprocess.run(["git", "-C", str(root), "merge-base", "--is-ancestor", tag + "^{commit}", "HEAD"])
    if ancestor.returncode:
        raise ValueError("The latest tag is not an ancestor of this checkout: " + tag)
    record = {"tag": tag, "version": version, "commit": git(root, "rev-parse", "HEAD"),
              "working_tree_modified": bool(git(root, "status", "--porcelain"))}
    if args.stamp:
        stamp(root, version)
    print(json.dumps(record))


if __name__ == "__main__":
    import sys
    try:  # Verbose script log (script-logs, copied into Tlachihuani.log by XT); see script_trace.py.
        sys.path.insert(0, str(Path(__file__).resolve().parent))
        import script_trace
        script_trace.start(__file__)
    except ImportError:
        pass
    main()
