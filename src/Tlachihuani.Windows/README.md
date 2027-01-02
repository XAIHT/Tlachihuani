# Windows integration

Fixed-name own-process SCM adapter, protected installation-manifest discovery, named-pipe creation with explicit DACL/remote denial, held process-image identity and cross-process lifecycle mutex. The [October foundation checks](../../docs/verification/2026-10-11-foundation.md) cover the console host. Later [installed lifecycle evidence](../../docs/verification/2026-12-05-startup-trace-error.md) and [isolated maintenance checks](../../docs/verification/2026-12-06-installer-folder-release.md) cover specific operations on Windows. Cross-account ACL coverage requires its own test.

## Stopping and per-user processes · since 1.1.0 (commit 41b045a)

- `ForcedStop` handles XT's **Stop Services**. It allows three seconds for a service to
  exit. Jobs in `stop_pending` gets up to nine extra seconds to checkpoint when XT has termination rights. XT escalates
  only through the verified process handle. See the [shutdown deadlines](../../docs/lifecycle.md#deadlines-and-recovery).
  Without a process handle or termination rights, XT waits up to 20 additional seconds
  for the service to stop and reports the result. After a forced service exit, XT watches for a recovery restart for
  75 seconds and can request another ordinary stop. HandGI and Flow Pills are ended immediately through their verified records.
- `OperatorProcessAccess.AllowOperatorStop` grants the operator limited query, termination and synchronization rights
  on each installed service process at startup. It grants no access to read or write process memory.
- `ProcessIdentity` (in `LocalPipe.cs`) can be opened to end that exact process: the handle
  belongs to it, so a reused PID cannot be hit.
- `UserProcessRecord` (`UserProcess.cs`) is a per-user process's PID, creation time and
  executable. The process writes a complete sibling file before replacing the record. For an access, sharing or lock conflict it retries the replacement after 10, 20, 40, 80 and 160 ms. XT checks the record before using it.
- `HandGIEndpoint` exposes HandGI’s record and page commands. [UserPipe](UserPipe.cs) verifies the
  session program and pipe server. [ControlPipe](ControlPipe.cs) listens for XT, Flow Pills and HandGI in their respective processes. The local server account, SYSTEM and Administrators have access.
- `LogPaths.UserFolder` is the per-user folder. `TLACHIHUANI_USER_DIR` moves it for tests and
  gives that folder its own window, event and pipe names (`LogPaths.UserScope`).

## Controller requests in 1.15.1

[Abilities](Abilities.cs) reads and validates typed requests against [abilities.json](abilities.json). [AbilityDesk](AbilityDesk.cs) handles `do` and `result` on the application side. Pending requests can span multiple exchanges, and results are kept in process memory. See the [controller guide](../../docs/controller-door.md) and [wire protocol](../../docs/control-protocol.md#scm-and-pipe-roles).

[Original HandGI verification from 27 November](../../docs/verification/2026-11-27-handgi.md) · [Controller checks from 29 December](../../docs/verification/2026-12-29-controller-door.md)
