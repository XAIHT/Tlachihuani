"""Exercise the real Torrenter trace queue and writer with isolated log files."""
from pathlib import Path
import queue
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "workers/torrent"))
import tracing  # noqa: E402


class TorrentTracingTests(unittest.TestCase):
    def setUp(self):
        scratch = ROOT / "artifacts" / "verification"
        scratch.mkdir(parents=True, exist_ok=True)
        folder = tempfile.TemporaryDirectory(dir=scratch)
        self.addCleanup(folder.cleanup)
        self.target = Path(folder.name) / "torrent.log"
        self.pending = tracing._TraceQueue(maxsize=2)
        self.enterContext(patch.object(tracing, "_queue", self.pending))
        self.enterContext(patch.object(tracing, "level", tracing.TRACE))
        self.enterContext(patch.object(tracing, "_history", {}))
        # An unexpected wait must fail the check instead of hanging the test runner.
        get = self.pending.get
        self.enterContext(patch.object(self.pending, "get", lambda block=True: get(block, 0.1 if block else None)))

    def test_full_queue_never_waits_even_at_shutdown(self):
        put = self.pending.put

        def check_put(entry, block=True, timeout=None):
            self.assertFalse(block, "a full log queue would stall Jobs")
            put(entry, block, timeout)

        with patch.object(self.pending, "put", check_put):
            tracing.info("first")
            tracing.info("second")
            for _ in range(5):
                tracing.info("excess")
            self.pending.stop()
        tracing._write_loop(self.target, self.pending)
        result = self.target.read_text(encoding="utf-8")
        self.assertIn("Trace omitted 5 entries", result)
        self.assertLess(result.index("first"), result.index("second"))
        self.assertNotIn("excess", result)

    def test_failed_rotation_recovers_with_a_fresh_handle(self):
        original = b"prior log"
        self.target.write_bytes(original)
        tracing.info("first batch")
        rotate = tracing._rotate

        def busy_then_available(path):
            if mock_rotate.call_count == 1:
                tracing.info("second batch")
                self.pending.stop()
                raise PermissionError("a reader has the log open")
            rotate(path)

        with patch.object(tracing, "ROTATE_BYTES", len(original)), \
                patch.object(tracing, "_rotate", side_effect=busy_then_available) as mock_rotate:
            tracing._write_loop(self.target, self.pending)
        self.assertEqual(mock_rotate.call_count, 2)
        self.assertEqual(self.target.with_name("torrent.1.log").read_bytes(), original)
        result = self.target.read_text(encoding="utf-8")
        self.assertIn("Trace omitted 1 entry", result)
        self.assertIn("second batch", result)

    def test_disk_error_backs_off_and_resumes_during_operation(self):
        append = tracing._append
        tracing.info("no space")
        def on_append(path, data):
            if mock_append.call_count == 1:
                tracing.info("during backoff")
                tracing.info("healthy")
                raise OSError("disk full")
            append(path, data)
            self.pending.stop()

        # One batch per entry. The first attempt fails, one arrival falls within
        # the retry interval, then the disk is available at the next attempt.
        with patch.object(tracing.time, "monotonic", side_effect=[20, 20, 20.5, 22]), \
                patch.object(tracing, "_append", side_effect=on_append) as mock_append, \
                patch.object(self.pending, "get_nowait", side_effect=queue.Empty):
            tracing._write_loop(self.target, self.pending)
        self.assertEqual(mock_append.call_count, 2)
        result = self.target.read_text(encoding="utf-8")
        self.assertIn("Trace omitted 2 entries", result)
        self.assertIn("healthy", result)

    def test_rendering_runs_after_the_pass_and_preserves_redaction(self):
        with patch.object(tracing, "_render", side_effect=AssertionError("rendered on producer")):
            for _ in range(2):
                with tracing.pass_scope("test"):
                    tracing.info('transfer {"password":"example-sensitive"}')
        self.pending.stop()
        tracing._write_loop(self.target, self.pending)
        result = self.target.read_text(encoding="utf-8")
        self.assertEqual(result.count("transfer"), 1)
        self.assertIn('"password":"***"', result)
        self.assertNotIn("example-sensitive", result)

    def test_shape_matches_whole_tokens_with_numbers(self):
        word = "a" * 65536
        self.assertEqual(tracing._SHAPE.sub("#", word + " item-7.1, text 32 / file4.txt"), word + " #, text # / #")


if __name__ == "__main__":
    unittest.main(verbosity=2)
