"""Exercise the full console host, XT pipe and REST API against a private local seed."""
import base64
from concurrent.futures import ThreadPoolExecutor
import contextlib
import hashlib
import http.server
import json
import os
from pathlib import Path
import socket
import struct
import subprocess
import sys
import tempfile
import threading
import time
import urllib.error
import urllib.request
import uuid

import libtorrent as lt

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tests/integration"))
sys.path.insert(0, str(ROOT / "workers/torrent"))
from jobs_swarm import eventually, free_port  # noqa: E402
from storage import Journal  # noqa: E402


def queued_read(exe, work):
    """Hold one real web exchange open. Another GET must not take its reply."""
    port = free_port()
    env = dict(os.environ, TLACHIHUANI_LOG_DIR=str(work), TLACHIHUANI_LOG_LEVEL="trace")
    url = f"http://127.0.0.1:{port}/api/v1/health"

    def get():
        client = urllib.request.build_opener(urllib.request.ProxyHandler({}))
        with client.open(url, timeout=8) as response:
            return json.load(response)

    with ThreadPoolExecutor(2) as pool, subprocess.Popen(
        [exe, "--web", str(port)], env=env, stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True
    ) as web:
        try:
            web.stdin.write("START\n")
            web.stdin.flush()
            assert pool.submit(web.stdout.readline).result(timeout=10).strip() == "READY"
            first = pool.submit(get)
            assert json.loads(pool.submit(web.stdout.readline).result(timeout=5))["path"] == "health"
            start = time.monotonic()
            try:
                get()
                raise AssertionError("The queued read unexpectedly succeeded")
            except urllib.error.HTTPError as exc:
                with exc:
                    assert exc.code == 503 and json.load(exc)["retryable"]
            assert time.monotonic() - start < 3 and not first.done()
            web.stdin.write('{"code":200,"body":{"engine":"ready"}}\n')
            web.stdin.flush()
            assert first.result(timeout=4) == {"engine": "ready"}
            print("PASS concurrent GET returned retryable 503 and preserved the original HTTP reply", flush=True)
        finally:
            web.stdin.close()
            try:
                web.wait(timeout=5)
            except subprocess.TimeoutExpired:
                web.terminate()


def run(exe, work):
    # Pre-enrol a synthetic account before the host takes exclusive ownership.
    # No native "issue" call, Windows Downloads folder or installed identity.
    state = work / "state"
    journal = Journal(state)
    with journal.db:
        token = journal.issue("load-test", "read submit", 180)["access_token"]
    journal.db.close()
    port, identity = free_port(), uuid.uuid4().hex
    env = dict(os.environ, TLACHIHUANI_LOG_LEVEL="trace", TLACHIHUANI_USER_DIR=str(work / "user"))
    client = urllib.request.build_opener(urllib.request.ProxyHandler({}))

    def request(path, body=None):
        req = urllib.request.Request(
            f"http://127.0.0.1:{port}/api/v1/{path}",
            headers={"Authorization": "Bearer " + token, "Content-Type": "application/json",
                     "Idempotency-Key": uuid.uuid4().hex},
            data=json.dumps(body).encode() if body else None)
        with client.open(req, timeout=3) as response:
            return json.load(response)

    def native(op):
        result = subprocess.run(
            [exe, "--dev-control", identity, str(host.pid)], env=env,
            input=json.dumps({"op": op, "include_impact": True}) + "\n",
            text=True, capture_output=True, timeout=5, check=True)
        return json.loads(result.stdout)

    seed = lt.session({"listen_interfaces": "127.0.0.1:0", "enable_dht": False,
                       "enable_lsd": False, "enable_upnp": False, "enable_natpmp": False,
                       "upload_rate_limit": 24 * 1024 * 1024, "allow_multiple_connections_per_ip": True})
    seed_port = eventually(seed.listen_port)

    class Tracker(http.server.BaseHTTPRequestHandler):
        def do_GET(self):
            peer = socket.inet_aton("127.0.0.1") + struct.pack("!H", seed_port)
            data = lt.bencode({b"interval": 1, b"peers": peer})
            self.send_response(200)
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)

        def log_message(self, *args):
            pass

    source = work / "fixture.bin"
    with source.open("wb") as f:
        for _ in range(128):
            f.write(os.urandom(1024 * 1024))
    with source.open("rb") as f:
        expected = hashlib.file_digest(f, "sha256").hexdigest()
    with http.server.ThreadingHTTPServer(("127.0.0.1", 0), Tracker) as tracker:
        with source.open("rb") as f:
            pieces = b"".join(hashlib.sha1(piece).digest() for piece in iter(lambda: f.read(16384), b""))
        raw = bytes(lt.bencode({
            b"announce": f"http://127.0.0.1:{tracker.server_port}/announce".encode(),
            b"info": {b"name": source.name.encode(), b"length": source.stat().st_size,
                      b"piece length": 16384, b"pieces": pieces, b"private": 1},
        }))
        params = lt.add_torrent_params()
        params.ti = lt.torrent_info(raw)
        params.save_path = str(work)
        params.flags &= ~(lt.torrent_flags.paused | lt.torrent_flags.auto_managed)
        handle = seed.add_torrent(params)
        eventually(lambda: handle.status().is_seeding)
        threading.Thread(target=tracker.serve_forever, daemon=True).start()
        host = subprocess.Popen([exe, "--console", str(state), identity, str(port)], env=env)
        try:
            eventually(lambda: request("health")["engine"] == "ready")
            inspection = request("inspections", {"metainfo": base64.b64encode(raw).decode()})
            job = request("torrents", {"inspection_id": inspection["inspection_id"], "metadata_revision": 1,
                                       "selected_file_ids": [0], "destination_root_id": "downloads",
                                       "resume_on_boot": True})
            print("Private 128 MiB transfer admitted, statement tracing enabled", flush=True)
            deadline = time.monotonic() + 75
            samples, peak, active, restarted = [], 0, 0, False
            while time.monotonic() < deadline:
                start = time.monotonic()
                assert request("health")["engine"] == "ready"
                item, = request("torrents")["items"]
                assert item["job_id"] == job["job_id"] and item["phase"] != "failed"
                status = native("status")
                assert status["engine"] and status["web"] and status["impact"]["records"] == 1
                samples.append(time.monotonic() - start)
                peak = max(peak, item["download_rate_bps"])
                if item["completed_at"]:
                    break
                if item["verified_bytes"] and status["impact"]["active"]:
                    active += 1
                    if not restarted and item["verified_bytes"] >= 8 * 1024 * 1024:
                        before = time.monotonic()
                        assert not native("stop")["engine"]
                        print(f"Engine stopped mid-transfer in {time.monotonic() - before:.2f}s", flush=True)
                        assert native("start")["enabled"]
                        eventually(lambda: request("health")["engine"] == "ready")
                        restarted = True
                time.sleep(.15)
            else:
                raise AssertionError("Timed out waiting for verification")
            assert restarted and active >= 2 and max(samples) < 4
            manifest = request("torrents/" + job["job_id"] + "/manifest")
            assert manifest["verified"] and manifest["files"][0]["sha256"] == expected
            with (Path(manifest["service_output_root"]) / source.name).open("rb") as f:
                assert hashlib.file_digest(f, "sha256").hexdigest() == expected
            assert not native("stop")["engine"]
            size = sum(p.stat().st_size for p in (state / "logs").glob("torrent*.log"))
            assert 0 < size < 32 * 1024 * 1024, f"Unexpected engine trace size: {size}"
            print(f"PASS SHA-256, restart, {len(samples)} health/queue/XT rounds, {active} active, "
                  f"slowest {max(samples):.3f}s, peak {peak / 2**20:.1f} MiB/s, trace {size} bytes", flush=True)
        finally:
            if host.poll() is None:
                with contextlib.suppress(Exception):
                    native("stop")
                host.terminate()
            host.wait(timeout=10)
            tracker.shutdown()
            seed.remove_torrent(handle)


if __name__ == "__main__":
    scratch = ROOT / "artifacts/verification"
    scratch.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=scratch, prefix="jobs-load-") as folder:
        executable = Path(sys.argv[1]).resolve()
        queued_read(executable, Path(folder))
        run(executable, Path(folder))
