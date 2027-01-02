"""Windows erasure. Never turn a suggested destination into permission to delete."""
from contextlib import contextmanager, ExitStack
import hashlib
import json
import os
from pathlib import Path
import stat

from delivery import plain_path
from storage import Problem, io_path, packed, require, safe_file

if os.name == "nt":
    import ctypes as ct
    from ctypes import wintypes as win
    import msvcrt

    class BasicInfo(ct.Structure):
        _fields_ = [("created", ct.c_int64), ("accessed", ct.c_int64), ("written", ct.c_int64),
                    ("changed", ct.c_int64), ("attributes", win.DWORD)]

    kernel = ct.WinDLL("kernel32", use_last_error=True)
    kernel.CreateFileW.argtypes = (win.LPCWSTR, win.DWORD, win.DWORD, win.LPVOID, win.DWORD, win.DWORD, win.HANDLE)
    kernel.CreateFileW.restype = win.HANDLE
    kernel.CloseHandle.argtypes = (win.HANDLE,)
    kernel.GetFinalPathNameByHandleW.argtypes = (win.HANDLE, win.LPWSTR, win.DWORD, win.DWORD)
    kernel.GetFinalPathNameByHandleW.restype = win.DWORD
    kernel.GetFileInformationByHandleEx.argtypes = (win.HANDLE, ct.c_int, win.LPVOID, win.DWORD)
    kernel.SetFileInformationByHandle.argtypes = (win.HANDLE, ct.c_int, win.LPVOID, win.DWORD)

    GENERIC_READ, DELETE, FILE_SHARE_READ, OPEN_EXISTING = 0x80000000, 0x10000, 1, 3
    OPEN_REPARSE_POINT, FILE_BASIC_INFO, FILE_DISPOSITION_INFO = 0x200000, 0, 4


class PartialErasure(Problem):
    """At least one pending file disposition could not be withdrawn."""


@contextmanager
def locked(path, deleting=False):
    """Deny concurrent writers and renames. Never follow a link at the leaf."""
    require(os.name == "nt", 409, "File erasure requires Windows file handles.")
    handle = kernel.CreateFileW(str(io_path(path)), GENERIC_READ | (DELETE if deleting else 0),
                                FILE_SHARE_READ, None, OPEN_EXISTING, OPEN_REPARSE_POINT, None)
    if handle == win.HANDLE(-1).value:
        raise ct.WinError(ct.get_last_error())
    try:
        fd = msvcrt.open_osfhandle(handle, os.O_RDONLY | os.O_BINARY)
    except BaseException:
        kernel.CloseHandle(handle)
        raise
    with os.fdopen(fd, "rb") as stream:
        yield stream


def identity(stream, path):
    handle = msvcrt.get_osfhandle(stream.fileno())
    name = ct.create_unicode_buffer(32768)
    length = kernel.GetFinalPathNameByHandleW(handle, name, len(name), 0)
    basic = BasicInfo()
    if not length or not kernel.GetFileInformationByHandleEx(
            handle, FILE_BASIC_INFO, ct.byref(basic), ct.sizeof(basic)):
        raise ct.WinError(ct.get_last_error())
    info = os.fstat(stream.fileno())
    require(length < len(name) and name.value == str(io_path(path))
            and not basic.attributes & (stat.FILE_ATTRIBUTE_REPARSE_POINT | stat.FILE_ATTRIBUTE_READONLY)
            and stat.S_ISREG(info.st_mode) and info.st_nlink == 1 and info.st_ino and basic.changed,
            409, "Cannot erase a redirected, shared, read-only or unidentified file.")
    # ChangeTime also detects in-place writes followed by restoration of LastWriteTime.
    return dict(bytes=info.st_size, mtime_ns=str(info.st_mtime_ns), file_id=str(info.st_ino),
                volume=str(info.st_dev), created=str(basic.created), changed=str(basic.changed))


def targets(journal, delivery, row, files):
    """Only the selected working files and a recorded, successfully published destination."""
    selected = set(json.loads(row["selection"]))
    wanted = {file["id"]: file for file in files if file["id"] in selected}
    published = journal.db.execute("SELECT manifest FROM published WHERE job=?", (row["id"],)).fetchone()
    hashes = {f["path"]: f["sha256"] for f in json.loads(published[0])} if published else {}
    service = journal.files_root(row)
    for file in wanted.values():
        yield "service", service, file, hashes.get(file["path"])

    saved = journal.db.execute(
        "SELECT d.*,l.kind FROM deliveries d LEFT JOIN delivery_locations l ON d.job=l.job WHERE d.job=?",
        (row["id"],)).fetchone()
    if not saved or saved["error"] is not None:
        return
    # status() can return a *candidate*. Require the durable destination and
    # positive evidence of publication, even across retries and older journals.
    delivered = [f for f in json.loads(saved["files"])
                 if f["id"] in selected and f.get("created_by_worker") is True]
    if not delivered:
        return
    primary, _, fallback, _ = delivery.roots(row)
    destination = {"downloads": primary, "content_generated": fallback}.get(saved["kind"])
    require(destination and destination == saved["path"], 409, "The delivery destination changed.")
    root = plain_path(destination)
    for entry in delivered:
        file = wanted.get(entry["id"])
        require(file and file["path"] == entry["path"] and file["size"] == entry["size"]
                and entry["sha256"] == hashes.get(entry["path"]),
                409, "The delivery record no longer matches this job.")
        yield "downloads", root, entry, entry["sha256"]


def review(journal, delivery, row, files, *, pin=None):
    result = []
    seen = set()
    for location, root, entry, sha in targets(journal, delivery, row, files):
        path = safe_file(root, entry["path"])
        try:
            # Missing files need no new approval. A disappearance after approval
            # changes the complete manifest and blocks the entire pending request.
            io_path(path).lstat()
        except FileNotFoundError:
            continue
        if pin is None:
            with locked(path) as stream:
                details = identity(stream, path)
        else:
            details = identity(pin(path), path)
        key = (details["volume"], details["file_id"])
        require(key not in seen, 409, "Duplicate file in erasure request.")
        seen.add(key)
        if location == "downloads":
            require([details["bytes"], int(details["mtime_ns"]), int(details["file_id"])] == entry["fingerprint"],
                    409, "The delivered copy was changed or replaced.")
        result.append(dict(path=entry["path"], location=location, absolute_path=str(path), sha256=sha, **details))
    require(result, 409, "There are no matching files to erase.")
    return result


def verify_contents(entries, closing):
    """Run on the publication pool. Large downloads must not block the worker's request loop."""
    for entry in entries:
        if not entry["sha256"]:  # An incomplete working file has no published digest.
            continue
        path = Path(entry["absolute_path"])
        with locked(path) as stream:
            require(all(entry[k] == v for k, v in identity(stream, path).items()), 409, "File changed since review.")
            sha = hashlib.sha256()
            while block := stream.read(1024 * 1024):
                if closing.is_set():
                    raise InterruptedError("Verification interrupted.")
                sha.update(block)
            require(sha.hexdigest() == entry["sha256"], 409, "File differs from the verified download.")


def preview_files(entries):
    """Keep the native message budget for names, not private verification data."""
    keys = ("path", "location", "absolute_path", "bytes", "mtime_ns", "file_id")
    return [{key: file[key] for key in keys} for file in entries]


def disposition(stream, delete):
    handle = msvcrt.get_osfhandle(stream.fileno())
    flag = win.BOOL(delete)
    if not kernel.SetFileInformationByHandle(handle, FILE_DISPOSITION_INFO, ct.byref(flag), ct.sizeof(flag)):
        raise ct.WinError(ct.get_last_error())


def erase(journal, delivery, row, files, approved):
    # Open every target with delete access before marking even one. Keep the exact
    # validated handles until close. There is deliberately no unlink-by-name fallback.
    with ExitStack() as locks:
        streams = []

        def pin(path):
            stream = locks.enter_context(locked(path, deleting=True))
            streams.append(stream)
            return stream

        current = review(journal, delivery, row, files, pin=pin)
        require(packed(current) == approved, 409, "Files changed after approval.")
        marked = []
        try:
            for stream, entry in zip(streams, current, strict=True):
                details = identity(stream, entry["absolute_path"])
                require(all(entry[k] == v for k, v in details.items()), 409, "File changed during erasure.")
                disposition(stream, True)
                marked.append(stream)
        except (OSError, Problem) as exc:
            # Windows has no atomic multi-file delete. Withdraw pending marks while
            # we still own the handles if a later file refuses disposition.
            partial = False
            for stream in reversed(marked):
                try:
                    disposition(stream, False)
                except OSError:
                    partial = True
            if partial:
                raise PartialErasure(409, "Some approved files may have been erased. Review the remaining files again.") from exc
            raise
