"""Exercise the production erase routes and journal on disposable Windows files only."""
import hashlib
import json
import os
from pathlib import Path
import sys
import tempfile
import threading
from types import SimpleNamespace
import unittest
from concurrent.futures import ThreadPoolExecutor, wait
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "workers" / "torrent"))
import libtorrent as lt
import api
import erasure
import worker
from delivery import Delivery, publish, retain_ownership
from storage import Journal, Problem, packed


@unittest.skipUnless(os.name == "nt", "Windows file sharing and disposition semantics")
class ErasureTests(unittest.TestCase):
    owner = "operator/profile"
    job = "test-job"
    book = "edition/notes.txt"
    other = "edition/extra.txt"
    data = b"test edition\n"

    def setUp(self):
        scratch = ROOT / "artifacts" / "verification"
        scratch.mkdir(parents=True, exist_ok=True)
        folder = tempfile.TemporaryDirectory(dir=scratch)
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.primary = self.root / "Downloads" / "profile" / self.job
        self.fallback = self.root / "content_generated" / "profile" / self.job
        # Parse real torrent metadata without a peer session or network access.
        meta = lt.bencode({b"info": {
            b"name": b"edition", b"piece length": 16384,
            b"pieces": hashlib.sha1(self.data * 2).digest(),
            b"files": [{b"path": [Path(path).name.encode()], b"length": len(self.data)}
                       for path in (self.book, self.other)]}})
        _, self.files = api.inspect(meta)
        self.connect()
        self.addCleanup(lambda: self.db.close())
        self.db.execute(
            "INSERT INTO jobs(id,owner,metainfo,selection,options,desired,created,completed) "
            "VALUES(?,?,?,'[0]','{}','stopped',1,2)", (self.job, self.owner, meta))
        for table, path in (("delivery_roots", self.primary), ("fallback_roots", self.fallback)):
            path.parent.mkdir(parents=True)
            self.db.execute("INSERT INTO " + table + " VALUES(?,?,NULL)", (self.owner, str(path.parent)))
        self.auth = "Bearer " + self.j.issue(self.owner, "erase", 600)["access_token"]
        self.service = self.j.files_root(self.j.job(self.owner, self.job))
        self.source = self.write(self.service / self.book, self.data)
        self.entries = [dict(self.files[0], sha256=hashlib.sha256(self.data).hexdigest())]
        self.db.execute("INSERT INTO published VALUES(?,?)", (self.job, packed(self.entries)))
        self.db.commit()

    def connect(self):
        self.j = Journal(self.root / "private")
        self.db = self.j.db
        pool = ThreadPoolExecutor(max_workers=1)
        self.addCleanup(pool.shutdown)
        self.engine = SimpleNamespace(handles={}, delivery=Delivery(self.j, pool, threading.Event()))
        self.api = api.Api(self.j, self.engine)

    @staticmethod
    def write(path, data=b"keep this file"):
        path.parent.mkdir(exist_ok=True, parents=True)
        path.write_bytes(data)
        return path

    def deliver(self, fallback=False):
        # Occupying the primary job directory with a file simulates an unavailable destination.
        if fallback:
            self.write(self.primary)
        dest, kind, error, files = publish(
            self.service, str(self.primary), str(self.fallback), None, None, self.entries, threading.Event())
        self.assertEqual(kind, "content_generated" if fallback else "downloads")
        if fallback:
            self.primary.unlink()
        self.db.execute("INSERT INTO deliveries VALUES(?,1,?,?,NULL)", (self.job, dest, packed(files)))
        self.db.execute("INSERT INTO delivery_locations VALUES(?,?,?)", (self.job, kind, error))
        self.db.commit()
        return Path(dest) / self.book

    def post(self, route, **body):
        with self.db:
            return self.api.dispatch(dict(method="POST", path=route, authorization=self.auth,
                                          revision='"1"', key="erase-1", body=body))[1]

    def preview(self):
        return self.post("content-deletion-previews", job_id=self.job)

    def approve(self, preview):
        with self.db:
            req = dict(admin=True, owner="operator", preview_id=preview["preview_id"])
            details = self.api.dispatch(dict(req, op="deletion-details"))[1]
            self.assertEqual(details["files"], preview["files"])
            self.api.dispatch(dict(req, op="approve-delete", manifest_digest=details["manifest_digest"]))

    def queue(self):
        preview = self.preview()
        self.approve(preview)
        return self.post("content-deletions", preview_id=preview["preview_id"])

    def reconcile(self, phase):
        with self.db:
            self.api.reconcile_deletions()
        if self.api.deletion_checks:
            self.assertFalse(wait(self.api.deletion_checks.values(), timeout=10).not_done)
            with self.db:
                self.api.reconcile_deletions()
        self.assertEqual(self.db.execute("SELECT count(*) FROM deletions").fetchone()[0], 0)
        result = json.loads(self.db.execute("SELECT outcome FROM operations").fetchone()[0])
        self.assertEqual(result["phase"], phase, result)

    def test_fallback_after_restart(self):
        delivered = self.deliver(fallback=True)
        decoy = self.write(self.primary / self.book)
        self.queue()
        self.db.close()
        self.connect()
        self.reconcile("succeeded")
        self.assertFalse(self.source.exists())
        self.assertFalse(delivered.exists())
        self.assertEqual(decoy.read_bytes(), b"keep this file")

    def test_real_worker_tick_handles_two_files_and_fallback(self):
        other_source = self.write(self.service / self.other, self.data)
        self.entries.append(dict(self.files[1], sha256=hashlib.sha256(self.data).hexdigest()))
        self.db.execute("UPDATE jobs SET selection='[0,1]'")
        self.db.execute("UPDATE published SET manifest=?", (packed(self.entries),))
        self.write(self.primary)
        engine = worker.Engine(self.j, development=True)
        self.addCleanup(engine.close)
        self.api = api.Api(self.j, engine)

        def tick():
            worker.tick(self.j, engine, self.api)

        tick()
        engine.delivery.pending[self.job][2].result(timeout=10)
        tick()
        self.primary.unlink()
        decoy = self.write(self.primary / self.book)
        self.assertEqual(len(self.preview()["files"]), 4)
        receipt = self.queue()
        tick()
        self.assertFalse(engine.delivery.pending)
        self.api.deletion_checks[receipt["operation_id"]].result(timeout=10)
        tick()
        self.assertFalse(engine.delivery.pending or engine.handles)
        result = json.loads(self.db.execute("SELECT outcome FROM operations").fetchone()[0])
        self.assertEqual(result["phase"], "succeeded", result)
        for path in (self.source, other_source, self.fallback / self.book, self.fallback / self.other):
            self.assertFalse(path.exists())
        self.assertEqual(decoy.read_bytes(), b"keep this file")

    def test_older_pending_receipt_without_bound_digest_is_refused(self):
        receipt = self.queue()
        del receipt["manifest_digest"]
        self.db.execute("UPDATE operations SET result=?", (packed(receipt),))
        self.reconcile("failed")
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_missing_or_invalid_receipt_does_not_erase(self):
        self.queue()
        self.db.execute("UPDATE operations SET result='null'")
        self.reconcile("failed")
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_job_owner_changed_since_approval(self):
        self.queue()
        self.db.execute("UPDATE jobs SET owner='someone-else'")
        self.reconcile("failed")
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_read_only_copy_preserves_both_files(self):
        delivered = self.deliver()
        self.queue()
        delivered.chmod(0o444)
        try:
            self.reconcile("failed")
            self.assertEqual(self.source.read_bytes(), self.data)
            self.assertEqual(delivered.read_bytes(), self.data)
        finally:
            delivered.chmod(0o666)

    def test_interrupted_hash_verification_retains_resume_data(self):
        delivered = self.deliver()
        self.db.execute("UPDATE jobs SET resume=X'0102'")
        self.queue()
        self.engine.delivery.closing.set()
        self.reconcile("failed")
        self.assertEqual(self.j.job(self.owner, self.job)["resume"], bytes([1, 2]))
        self.assertEqual(self.source.read_bytes(), self.data)
        self.assertEqual(delivered.read_bytes(), self.data)

    def test_changed_last_file_preserves_first(self):
        delivered = self.deliver()
        self.queue()
        self.write(delivered, b"mine")
        self.reconcile("failed")
        self.assertEqual(delivered.read_bytes(), b"mine")
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_no_delivery_does_not_authorize_candidate_folder(self):
        decoy = self.write(self.primary / self.book)
        self.queue()
        self.reconcile("succeeded")
        self.assertEqual(decoy.read_bytes(), b"keep this file")
        self.assertFalse(self.source.exists())



    def test_only_selected_copies_not_siblings_or_other_accounts(self):
        delivered = self.deliver()
        decoys = [self.write(root / self.other) for root in (self.service, self.primary)]
        decoys += [self.write(self.primary.parent / "other-job" / self.book),
                   self.write(self.primary.parent.parent / "other-profile" / self.job / self.book),
                   self.write(self.fallback / self.book), self.write(self.primary / "personal.txt")]
        preview = self.preview()
        self.assertEqual([file["absolute_path"] for file in preview["files"]],
                         [str(self.source), str(delivered)])
        self.approve(preview)
        receipt = self.post("content-deletions", preview_id=preview["preview_id"])
        self.reconcile("succeeded")
        self.assertFalse(self.source.exists() or delivered.exists())
        for decoy in decoys:
            self.assertEqual(decoy.read_bytes(), b"keep this file")
        self.assertIsNone(self.j.job(self.owner, self.job)["completed"])
        self.assertFalse(self.db.execute("SELECT 1 FROM deliveries").fetchone())
        # Idempotent retry must never erase a new file occupying the old path.
        self.write(delivered)
        self.assertEqual(self.post("content-deletions", preview_id=preview["preview_id"]), receipt)
        self.api.reconcile_deletions()
        self.assertEqual(delivered.read_bytes(), b"keep this file")

    def test_partial_working_file_only(self):
        self.db.execute("UPDATE jobs SET completed=NULL,desired='cancelled'")
        self.db.execute("DELETE FROM published")
        self.write(self.source, b"part")
        self.queue()
        self.reconcile("succeeded")
        self.assertFalse(self.source.exists())

    def test_preexisting_identical_copy_is_not_owned(self):
        decoy = self.write(self.primary / self.book, self.data)
        self.deliver()
        self.queue()
        self.reconcile("succeeded")
        self.assertEqual(decoy.read_bytes(), self.data)

    def test_retry_retains_ownership_only_for_unchanged_file(self):
        delivered = self.deliver()
        saved = self.db.execute("SELECT * FROM deliveries").fetchone()
        for replaced in (False, True):
            if replaced:
                delivered.rename(delivered.with_suffix(".bak"))
                self.write(delivered, self.data)
            dest, _, _, entries = publish(
                self.service, str(self.primary), None, None, None, self.entries, threading.Event())
            retain_ownership(saved, dest, entries)
            self.assertEqual(entries[0]["created_by_worker"], not replaced)
        self.db.execute("UPDATE deliveries SET files=?", (packed(entries),))
        self.queue()
        self.reconcile("succeeded")
        self.assertEqual(delivered.read_bytes(), self.data)

    def test_legacy_delivery_without_creation_evidence_is_preserved(self):
        delivered = self.deliver()
        entries = json.loads(self.db.execute("SELECT files FROM deliveries").fetchone()[0])
        del entries[0]["created_by_worker"]
        self.db.execute("UPDATE deliveries SET files=?", (packed(entries),))
        self.queue()
        self.reconcile("succeeded")
        self.assertEqual(delivered.read_bytes(), self.data)

    def test_failed_delivery_never_targets_primary(self):
        decoy = self.write(self.primary / self.book)
        self.db.execute("INSERT INTO deliveries VALUES(?,1,?,'[]','copy failed')", (self.job, str(self.primary)))
        self.queue()
        self.reconcile("succeeded")
        self.assertEqual(decoy.read_bytes(), b"keep this file")

    def test_unapproved_expired_wrong_owner_and_wrong_digest(self):
        preview = self.preview()
        ident = preview["preview_id"]
        with self.assertRaises(Problem):
            self.post("content-deletions", preview_id=ident)
        for owner, value in (("stranger", preview["manifest_digest"]), ("operator", "bad-digest")):
            with self.assertRaises(Problem):
                self.api.native(dict(owner=owner, op="approve-delete", preview_id=ident, manifest_digest=value))
        self.approve(preview)
        with self.db:
            self.db.execute("UPDATE previews SET expires=0")
        with self.assertRaises(Problem):
            self.post("content-deletions", preview_id=ident)
        self.assertFalse(self.db.execute("SELECT 1 FROM deletions").fetchone())
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_job_must_stay_idle_until_execution(self):
        preview = self.preview()
        self.approve(preview)
        for busy in (self.engine.handles, self.engine.delivery.pending):
            busy[self.job] = True
            with self.assertRaises(Problem):
                self.post("content-deletions", preview_id=preview["preview_id"])
            busy.clear()
        self.post("content-deletions", preview_id=preview["preview_id"])
        self.engine.delivery.pending[self.job] = True
        self.reconcile("failed")
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_changed_during_approval_no_journal(self):
        delivered = self.deliver()
        preview = self.preview()
        self.approve(preview)
        self.write(delivered)
        with self.assertRaises(Problem):
            self.post("content-deletions", preview_id=preview["preview_id"])
        self.assertEqual(self.source.read_bytes(), self.data)
        self.assertEqual(delivered.read_bytes(), b"keep this file")
        self.assertFalse(self.db.execute("SELECT 1 FROM deletions").fetchone())

    def test_changed_destination_after_approval(self):
        delivered = self.deliver(fallback=True)
        decoy = self.write(self.root / "replacement" / self.job / self.book, self.data)
        self.queue()
        self.db.execute("UPDATE fallback_roots SET path=?", (str(self.root / "replacement"),))
        self.reconcile("failed")
        for path in (self.source, delivered, decoy):
            self.assertEqual(path.read_bytes(), self.data)

    def test_revision_change_after_queue(self):
        self.queue()
        self.db.execute("UPDATE jobs SET revision=revision+1")
        self.reconcile("failed")
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_tampered_pending_path_is_never_executed(self):
        self.queue()
        decoy = self.write(self.root / "personal.txt")
        manifest = json.loads(self.db.execute("SELECT manifest FROM deletions").fetchone()[0])
        manifest[0].update(path="../personal.txt", absolute_path=str(decoy))
        self.db.execute("UPDATE deletions SET manifest=?", (packed(manifest),))
        self.reconcile("failed")
        self.assertEqual(decoy.read_bytes(), b"keep this file")
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_missing_last_file_preserves_first(self):
        delivered = self.deliver()
        self.queue()
        delivered.unlink()
        self.reconcile("failed")
        self.assertEqual(self.source.read_bytes(), self.data)
        self.assertTrue(self.j.job(self.owner, self.job)["completed"])

    def test_replaced_file_same_size_time_and_content(self):
        delivered = self.deliver()
        self.queue()
        stamp = delivered.stat().st_mtime_ns
        delivered.rename(delivered.with_suffix(".bak"))
        self.write(delivered, self.data)
        os.utime(delivered, ns=(stamp, stamp))
        self.reconcile("failed")
        self.assertEqual(delivered.read_bytes(), self.data)
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_in_place_edit_timestamp_restored_before_preview(self):
        delivered = self.deliver()
        stamp = delivered.stat().st_mtime_ns
        self.write(delivered, b"x" * len(self.data))
        os.utime(delivered, ns=(stamp, stamp))
        self.queue()
        self.reconcile("failed")
        self.assertEqual(delivered.read_bytes(), b"x" * len(self.data))
        self.assertEqual(self.source.read_bytes(), self.data)

    def test_edit_between_hash_check_and_final_lock(self):
        delivered = self.deliver()
        self.queue()
        self.api.reconcile_deletions()
        for check in self.api.deletion_checks.values():
            check.result(timeout=10)
        stamp = delivered.stat().st_mtime_ns
        self.write(delivered, b"y" * len(self.data))
        os.utime(delivered, ns=(stamp, stamp))
        self.reconcile("failed")
        self.assertEqual(self.source.read_bytes(), self.data)
        self.assertEqual(delivered.read_bytes(), b"y" * len(self.data))

    def test_shared_or_locked_final_copy(self):
        delivered = self.deliver()
        self.queue()
        with delivered.open("rb"):
            self.reconcile("failed")
        self.assertEqual(delivered.read_bytes(), self.data)
        self.assertEqual(self.source.read_bytes(), self.data)
        self.assertTrue(self.j.job(self.owner, self.job)["completed"])

    def test_hard_link_added_after_queue(self):
        delivered = self.deliver()
        self.queue()
        alias = self.root / "also-mine.txt"
        os.link(delivered, alias)
        self.reconcile("failed")
        for path in (self.source, delivered, alias):
            self.assertEqual(path.read_bytes(), self.data)

    def test_folder_swapped_for_junction_after_queue(self):
        from _winapi import CreateJunction
        delivered = self.deliver()
        self.queue()
        folder = delivered.parent
        moved = folder.with_name("original")
        folder.rename(moved)
        decoy = self.write(self.root / "personal" / delivered.name, self.data)
        CreateJunction(str(decoy.parent), str(folder))
        try:
            self.reconcile("failed")
            for path in (self.source, moved / delivered.name, decoy):
                self.assertEqual(path.read_bytes(), self.data)
        finally:
            os.rmdir(folder)

    def test_all_files_locked_before_first_mark(self):
        delivered = self.deliver()
        self.queue()
        original = erasure.disposition
        attempts = []

        def attempt_swap(stream, delete):
            if not attempts:
                with self.assertRaises(PermissionError):
                    delivered.rename(delivered.with_suffix(".moved"))
                with self.assertRaises(PermissionError):
                    delivered.open("wb").close()
                attempts.append(True)
            original(stream, delete)

        with patch.object(erasure, "disposition", attempt_swap):
            self.reconcile("succeeded")
        self.assertTrue(attempts)
        self.assertFalse(self.source.exists() or delivered.exists())

    def test_later_disposition_failure_withdraws_first_mark(self):
        delivered = self.deliver()
        self.queue()
        original = erasure.disposition
        calls = []

        def fail_second(stream, delete):
            calls.append(delete)
            if len(calls) == 2:
                raise PermissionError("simulated late failure")
            original(stream, delete)

        with patch.object(erasure, "disposition", fail_second):
            self.reconcile("failed")
        self.assertEqual(calls, [True, True, False])
        self.assertEqual(self.source.read_bytes(), self.data)
        self.assertEqual(delivered.read_bytes(), self.data)

    def test_failed_rollback_reports_partial_loss_and_preserves_unapproved_files(self):
        delivered = self.deliver()
        decoy = self.write(self.primary / self.other)
        self.queue()
        original = erasure.disposition
        calls = []

        def fail_after_first(stream, delete):
            calls.append(delete)
            if len(calls) > 1:
                raise PermissionError("simulated file system fault")
            original(stream, delete)

        with patch.object(erasure, "disposition", fail_after_first):
            self.reconcile("failed")
        outcome = json.loads(self.db.execute("SELECT outcome FROM operations").fetchone()[0])
        self.assertIn("may have been erased", outcome["error"])
        self.assertIsNone(self.j.job(self.owner, self.job)["completed"])
        self.assertFalse(self.source.exists())
        self.assertEqual(delivered.read_bytes(), self.data)
        self.assertEqual(decoy.read_bytes(), b"keep this file")
        remaining = self.api.manifest(self.j.job(self.owner, self.job))
        self.assertEqual([entry["absolute_path"] for entry in remaining], [str(delivered)])


if __name__ == "__main__":
    unittest.main(verbosity=2)
