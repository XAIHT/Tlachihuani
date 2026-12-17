"""Verify the public download independently of the bundle builder."""
import hashlib
import json
import mmap
from pathlib import Path
import struct
import sys
import zipfile


def verify_installer_msi(installer, verified_msi):
    """Compare the MSI inside the extracted .NET wizard with the cabinet-checked MSI."""
    with verified_msi.open("rb") as msi, installer.open("rb") as exe, mmap.mmap(exe.fileno(), 0, access=mmap.ACCESS_READ) as image:
        if msi.read(8) != bytes.fromhex("D0CF11E0A1B11AE1"):
            raise ValueError(f"Invalid MSI header in {verified_msi}")
        msi.seek(0)
        expected = hashlib.sha256()
        for chunk in iter(lambda: msi.read(1024 * 1024), b""):
            expected.update(chunk)
        expected_size = msi.tell()

        # Restrict the search to length-prefixed resources in the CLR header.
        # Native icons, overlays and unrelated bytes in the EXE cannot satisfy it.
        pe = struct.unpack_from("<I", image, 0x3c)[0]
        if image[pe:pe + 4] != b"PE\0\0":
            raise ValueError(f"Invalid PE executable: {installer}")
        optional = pe + 24
        magic = struct.unpack_from("<H", image, optional)[0]
        directories = optional + {0x10b: 96, 0x20b: 112}[magic]
        section_count = struct.unpack_from("<H", image, pe + 6)[0]
        sections = optional + struct.unpack_from("<H", image, pe + 20)[0]

        def file_offset(rva, length):
            for n in range(section_count):
                address, size, start = struct.unpack_from("<III", image, sections + 40 * n + 12)
                if address <= rva and length <= size - (rva - address):
                    offset = start + rva - address
                    if offset + length <= len(image):
                        return offset
            raise ValueError(f"Invalid managed resource address in {installer}")

        cli_rva = struct.unpack_from("<I", image, directories + 14 * 8)[0]
        cli = file_offset(cli_rva, 32)
        rva, length = struct.unpack_from("<II", image, cli + 24)
        start = file_offset(rva, length)
        # build.py gives the installer a single managed resource, package.msi.
        # The CLR stores its length in the first four bytes, followed by its contents.
        if (length < 4 or struct.unpack_from("<I", image, start)[0] != expected_size
                or length < expected_size + 4 or length > expected_size + 4 + 7):
            raise ValueError("Embedded MSI length differs from the verified package")
        with memoryview(image)[start + 4:start + 4 + expected_size] as data:
            actual = hashlib.sha256(data).digest()
        if actual != expected.digest():
            raise ValueError("Embedded MSI content differs from the verified package")
        print("PASS: extracted Installer.exe embeds the verified MSI; SHA-256", actual.hex())


if len(sys.argv) not in (3, 4):
    raise SystemExit("Usage: check_setup_zip.py <zip> <new extraction folder> [verified MSI]")
archive, output = map(Path, sys.argv[1:3])
expected = {"Installer.exe", "Uninstaller.exe", "START-HERE.html",
            "READ-ME-FIRST.txt", "manifest.json", "SHA256SUMS.txt"}
digest = hashlib.sha256(archive.read_bytes()).hexdigest()
record = Path(str(archive) + ".sha256").read_text(encoding="ascii").splitlines()
if record != [f"{digest}  {archive.name}"]:
    raise ValueError("SHA-256 or ZIP filename mismatch")
assert not output.exists(), "Use a fresh application-owned extraction folder"
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
    names = z.namelist()
    assert len(names) == len(expected)
    prefix = names[0].split("/")[0]
    assert {n.removeprefix(prefix + "/") for n in names} == expected
    assert all(n.startswith(prefix + "/") and ".." not in Path(n).parts for n in names)
    z.extractall(output)
bundle = output / prefix
manifest = json.loads((bundle / "manifest.json").read_text())
assert prefix == "Tlachihuani-" + manifest["version"]
assert manifest["architecture"] == "x64" and manifest["self_contained"] is True
for line in (bundle / "SHA256SUMS.txt").read_text().splitlines():
    sha, name = line.split("  ", 1)
    assert name in expected
    assert hashlib.sha256((bundle / name).read_bytes()).hexdigest() == sha, name
for name, entry in manifest["files"].items():
    content = (bundle / name).read_bytes()
    assert len(content) == entry["size"]
    assert hashlib.sha256(content).hexdigest() == entry["sha256"]
guide = (bundle / "START-HERE.html").read_text(encoding="utf-8")
assert "{{VERSION}}" not in guide and manifest["version"] in guide
assert "<script" not in guide and '<link ' not in guide
if len(sys.argv) == 4:
    verify_installer_msi(bundle / "Installer.exe", Path(sys.argv[3]))
print("PASS: ZIP CRC, exact public contents, extraction, versions, sizes and SHA-256 hashes")
print("Extracted customer package:", bundle)
