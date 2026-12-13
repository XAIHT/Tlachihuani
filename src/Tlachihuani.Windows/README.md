# Windows integration

Fixed-name own-process SCM adapter, protected installation-manifest discovery, named-pipe creation with explicit DACL/remote denial, held process-image identity and cross-process lifecycle mutex. The [October foundation checks](../../docs/verification/2026-10-11-foundation.md) cover the console host. Later [installed lifecycle evidence](../../docs/verification/2026-12-05-startup-trace-error.md) and [isolated maintenance checks](../../docs/verification/2026-12-06-installer-folder-release.md) cover specific operations on Windows. Cross-account ACL coverage requires its own test.

## Stopping and per-user processes · since 1.1.0 (commit 41b045a)

- `ForcedStop` handles XT's **Stop Services**. It allows three seconds for a service to
  exit. Jobs in `stop_pending` gets up to nine extra seconds to checkpoint. XT escalates
  only through the verified process handle. See the [shutdown deadlines](../../docs/lifecycle.md#deadlines-and-recovery).
  When the installed service does not grant termination rights, XT waits for the
  service to stop and reports the result. If Windows restarts an ended service by itself, XT stops it again for up to
  75 seconds. A per-user process (HandGI, Flow Pills) is ended at once through its record.
- `OperatorProcessAccess.AllowOperatorStop` lets the operator end a service's process; each
  service grants it when it starts. It adds no right to read or change the process.
- `ProcessIdentity` (in `LocalPipe.cs`) can be opened to end that exact process: the handle
  belongs to it, so a reused PID cannot be hit.
- `UserProcessRecord` (`UserProcess.cs`) is a per-user process's PID, creation time and
  executable. The process publishes it; XT checks it before talking to the process or ending it.
- `HandGIEndpoint` is HandGI's folder (`service.json`, `settings.json`, `profiles`), its pipe,
  which only the signed-in user can open, and the calls XT makes through it.
- `LogPaths.UserFolder` is the per-user folder. `TLACHIHUANI_USER_DIR` moves it for tests and
  gives that folder its own window and event names (`LogPaths.UserScope`).

Results: [27 November verification](../../docs/verification/2026-11-27-handgi.md).
