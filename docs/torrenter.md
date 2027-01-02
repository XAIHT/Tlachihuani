# Operating Torrenter

Latest version: **[1.15.0](releases/v1.15.0.md)**. See the
[dated recovery verification](verification/2026-11-10-torrenter-recovery.md) for
source results and installed-audit limits.

Torrenter downloads selected files in the independent Windows service `Tlachihuani.Jobs`. The XT tray, browser and original `Tlachihuani` service have separate lifetimes. Closing the workspace leaves transfers running and can leave the browser signed in. Windows owns the download host under `NT SERVICE\Tlachihuani.Jobs`.

## Open the workspace

1. To start Torrenter alone, right-click XT and choose **Show panel → Services… → Runtime → Torrent engine → Start**. This starts Jobs first if needed. **XT → Start Services** starts the full suite and can turn on HandGI's camera. XT shows its color icon after the primary service is healthy, the Torrenter API is ready and Remote-Controller is ready. **Show panel → Services…** shows Jobs, engine and web readiness, the number of active handles and the number of retained job records across all profiles when counts are available. Choose **XT → Stop Services** to stop the entire Tlachihuani stack and leave the gray tray icon running.
2. In XT choose **Show panel → Services… → Runtime → REST workspace → Open**, or **Panels → Torrenter Workspace** in Tlamatini. XT's **Open** shows a launcher page in your browser that finds the running Tlamatini edition(s); when both are running, choose one. It then opens that edition's login page, even if this browser is already signed in. Signing in there replaces the browser's Tlamatini session, so the queue shown belongs only to that account; another tab still showing the previous account reports the change instead of mixing queues. Reloading keeps that session. To use your current sign-in, choose **Services… → Access → Open downloads** instead. Tlamatini must be running. If no edition responds, the launcher asks you to open it first.
3. Choose **Add torrent**, upload a `.torrent` or enter a magnet, then **Inspect metadata**. Choose files, priorities, the service storage root (**Downloads** or **Archive**), **Resume on host startup** and seeding. With both a file and a magnet present, the file wins. The storage root controls the working copy. Find the [delivered copy](#windows-downloads-publication-1-november-2026) under **Verified output**. **Download selected files** creates the durable job.
4. Search and filter the queue, then choose **Columns & view** to customize its display (see below). Use the transfer’s **Verified output** tab to see its output directory and per-file SHA-256. **Stop** retains partial files until you choose **Start**. **Pause** pairs with **Resume**. **Cancel** ends an unfinished transfer. Both **Cancel** and **Remove record** keep the files. To download a cancelled torrent again, submit a new job.

When the engine starts, unfinished jobs previously running with **Resume on host startup** unchecked become paused. Choose **Resume** for these jobs. A job explicitly stopped stays stopped. **Recheck** clears completion and saved resume data, returns a non-cancelled job to running and can download missing pieces. To check files without changing a job, see the read-only verification procedure below.

### Erase files

1. Keep the job record until erasure finishes. Select exactly one job. If it is active, choose **Stop** and wait for the peer session and any pending delivery to finish.
2. Choose **Erase files…** and leave the workspace open. The preview lists existing working files for the current selection and delivered copies that Torrenter can prove it created. If it delivered to `content_generated`, the preview uses that folder even if Downloads is available again.
3. In **XT → Show panel → Services… → Access → File erasure → Review erasure**, check the job ID and each file’s full path and size in bytes. The [XT dialog](../src/Tlachihuani.Tray/ServiceDialogs.cs) shows working and delivered copies separately. Choose **Authorize erasure** only if you want to delete every listed copy.
4. Check the operation result in the workspace. The preview lasts 120 seconds. The browser tries to submit the request up to 55 times, waiting two seconds before each attempt. Once accepted, it polls the receipt up to 300 times at two-second intervals. If the outcome is still unknown, check the receipt before trying again.

Files that were already present, including identical files reused during delivery, stay in place unless the journal identifies them as copies Torrenter created. Older delivery records without that evidence are excluded. Review those files separately. If the serialized preview reaches 60,000 characters, the worker refuses the request instead of shortening the list.

On Windows, Torrenter locks each listed file and checks the entire list and the delivery destination before deleting the first file. If it detects a change since the preview, it refuses the request. If deletion stops partway through, some approved files may already be gone. After a failure, refresh the workspace and review a new preview before trying again.

### Sort and personalize the download table

- Click any of the twelve data headers to switch between ascending and descending order. **Select** is fixed and never sortable. Arrows show direction; **Shift-click** adds another sorting priority. **Reset sorting** restores Name ascending. Size, progress, rates, ETA, ratio, availability, queue position and dates sort by their actual values, not formatted strings; unknown values stay last. Seeds / peers compares seeds first, then peers.
- Search combines all entered words across names, status, categories, tags, tracker hosts, output paths and job IDs, ignoring case and accents. Combine it with status, category, tag, tracker, activity and inclusive progress-percentage filters. **Clear filters** restores the complete queue.
- **Columns & view** hides/shows columns, changes their order and minimum width, enables compact rows and adjusts the details pane. Select remains visible and at least one data column stays available. Views, sorting and page size are saved separately for each signed-in account in this browser. **Restore default view** resets display preferences; it does not change jobs.
- Choose 25, 50, 100, 250 or **All** rows. The workspace reads every API page before sorting and filtering. Older queues or test fixtures can exceed the first 250 entries even though current submissions stop at 100 retained records per account. A failed later page preserves the previous complete view and reports the connection error.
- The header checkbox selects only the current page. Selection persists across filtering, sorting and paging. The banner counts selected transfers outside the current page. Toolbar actions use checked jobs before the highlighted row and can affect eligible jobs on other pages. **Clear selection** clears all checks. Row clicks or Enter open details even when Name is hidden. **Preferences** continues to control account transfer defaults, independently of table display.

In XT's **Show panel → Services… → Runtime**, the **REST workspace** section's **Restart** restarts the HTTP process independently of active peers. **Torrent engine → Stop** stops the engine and web listener and persists across Jobs restarts. **Torrent engine → Restart** restarts both. See [TorrenterProvider](../src/Tlachihuani.Jobs/TorrenterProvider.cs). The **Jobs host** section's **Stop** stops the entire provider host. Use the Jobs host's **Start** and, if the engine was explicitly stopped, the Torrent engine's **Start** to bring it back; the engine's **Start** also starts the Jobs host. **XT → Start Services** also clears an explicit engine stop.

Open the [workspace](http://127.0.0.1:12064/) or [API discovery](http://127.0.0.1:12064/api/v1). The workspace address opens a launcher that finds the running Tlamatini and sends you to its workspace, through its sign-in page when needed. Tlamatini must be running, and you must use 127.0.0.1, not localhost. The launcher and API listen only on IPv4 loopback. [Edition discovery](../src/Tlachihuani.Jobs/WorkspaceControllers.cs) uses `django_port` when available, otherwise 8000 for Tlamatini and 8052 for Tlamatini-Spanish. Each edition must answer the session probe with HTTP 401 and `X-Torrenter-Controller: 1`. Torrent traffic uses a separate peer socket: the installed engine listens on all IPv4 interfaces at a dynamically assigned port and enables DHT, UPnP/NAT-PMP and incoming uTP. Private torrents disable DHT, local service discovery and peer exchange once their metadata is known. Development fixtures use loopback only. It refuses peers and trackers on private (LAN), loopback and link-local addresses and caps each account's uploads at 256 KiB/s.

## Windows installation

For a new graphical installation, follow the [installer and uninstaller guide](../packaging/setup/README.md). The wizard installs the primary service, Jobs and Remote-Controller. The following PowerShell instructions apply to script-managed deployments.

Use a verified visible foreground PowerShell console in the source checkout. Building needs the pinned .NET 10 SDK. `Build.ps1 -Mode Publish` produces self-contained win-x64 programs, so the target machine needs no separate .NET runtime.

```powershell
Set-Location -LiteralPath 'C:\Development\XAIHT\repo\Tlachihuani'
.\scripts\Build.ps1 -Mode Check
.\scripts\Build.ps1 -Mode Publish
```

For a first installation, run the following from an elevated foreground console. Use the Windows user who will operate XT. When replacing the installed tray, save your work, close Flow Pills and choose **Exit Tray… → End everything and exit**. Hiding XT keeps the installed process running and blocks `-UpdateTray`.

```powershell
.\packaging\windows\Install-Jobs.ps1 -OperatorAccount ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -UpdateTray
```

The script also adds two inbound Windows Firewall rules (group `Tlachihuani Jobs`, TCP and UDP, all profiles) for `Jobs\runtime\python.exe`; `Update-Jobs.ps1` re-applies them. The graphical installer adds no firewall rule.

For an existing Jobs installation, run `.\packaging\windows\Update-Jobs.ps1 -UpdateTray` after publishing. It stages and swaps the program directories, retains the previous generation, preserves the installation identity and journal, and checks the native host when restoring a running service. `Unregister-Jobs.ps1` removes the verified Jobs SCM registration and its two peer firewall rules, and keeps state, credentials and downloaded files.

Run the tray and these status checks as the delegated operator in an ordinary PowerShell window. The executable accepts one JSON request on standard input.

```powershell
$base = Join-Path $env:ProgramFiles 'XAIHT\Tlachihuani'
Start-Process -FilePath (Join-Path $base 'Tray\Tlachihuani.Tray.exe') -ArgumentList '--show'
Get-Service Tlachihuani,Tlachihuani.Jobs
'{"op":"catalog"}' | & (Join-Path $base 'Jobs\Tlachihuani.Jobs.exe') --control | ConvertFrom-Json
Invoke-RestMethod 'http://127.0.0.1:12064/api/v1/health'
```

To enable XT on future logins, run `.\packaging\windows\Set-TrayStartup.ps1` as the intended Windows user. The graphical installer registers the primary and Jobs services as Manual (Remote-Controller too), so startup requires a request such as **Start Services** or **Torrent engine → Start**. The developer scripts in `packaging/windows` set the primary and Jobs services to Automatic (Delayed Start) instead; `Install-Jobs.ps1` also starts Jobs at once and sets SCM restart on failure. Opening XT at sign-in never starts a service.

## REST contract for the browser and wrapped agent

Use the API prefix `/api/v1`. Ordinary workspace access uses the signed-in Tlamatini account, its session and CSRF protection; it asks for no pairing code. For automation, choose **XT → Show panel → Services… → Access → Issue API credential** (presets: read; read, submit and control; all five scopes) or enroll a trusted gateway through the native pipe. Scopes are `read`, `submit`, `control`, `remove` and `erase`. Send credentials as `Authorization: Bearer <token>`. Job IDs and receipts belong to the issuing account. Direct tokens expire after one hour and gateway-issued tokens after five minutes.

| Intent | Request | Result |
|---|---|---|
| Discover | GET `/`, `/health`, authenticated `/capabilities` | Protocol, engine readiness, scopes, approved roots and verbs |
| Inspect | POST `/inspections` with multipart field `file` (1 byte to 1 MiB) or JSON `{"magnet":"magnet:…"}`. GET `/inspections/{id}` | HTTP 201 admits the magnet even when all four metadata slots are busy. Poll the same inspection ID; submit files only after `phase: ready`. |
| Submit | POST `/torrents` with `inspection_id`, `metadata_revision`, `selected_file_ids`, optional `priorities` keyed by file ID, `destination_root_id`, and optional `resume_on_boot` and `seed_after_completion` booleans | HTTP 202 returns job ID, revision and durable operation ID. Admission returns 429 at 100 retained records for the account, including cancelled and completed jobs. A duplicate info hash returns 409 unless the previous entry was cancelled or removed |
| Observe | GET `/torrents?limit=100&cursor=0`, `/torrents/{id}`, `/operations/{id}` | Queue, desired and observed state, selected/verified bytes and saved outcome. List queries accept search, phase, desired, category, tag, tracker, sort and direction, and `limit` 1–250 (default 100). API search matches names only. API sorting accepts `name`, `phase`, `selected_bytes`, `verified_bytes`, `download_rate_bps`, `upload_rate_bps` or `queue_position`. Use `direction=desc` for descending order |
| Inspect a transfer | GET `/torrents/{id}/{files,trackers,peers,web-seeds,statistics,manifest}` | File selection, redacted source hosts, live peer information or verified publication |
| Activity | GET `/torrents/{id}/activity`, `/inspections/{id}/activity` | Full source magnet and current state. A job adds its files and publication; an active metadata lookup adds known and connected peers |
| Change state | POST `/torrents/{id}/actions` with `action` | `pause`, `resume`, `stop`, `start`, `cancel`, `recheck`, `reseed` or `move`. Move needs a different approved `destination_root_id` and a stopped job with no active handle. Recheck starts verification and can resume downloading |
| Bulk control | POST `/batch-operations` with `action` (`pause`, `resume`, `stop` or `start`) and 1–100 unique `jobs: [{job_id,revision}]` (scope `control`) | One receipt with per-job successes and errors |
| Edit | PATCH `/torrents/{id}` or `/files`, `/trackers`, `/web-seeds` beneath that job | Labels, queue position, rate limits and policy. Stop first to change selection/priorities or replace source URL lists. Saving a selection resets completion and resume data. Use Start to apply it |
| Remove | DELETE `/torrents/{id}` | Removes the record of a stopped, cancelled or completed job and keeps the bytes. An active job returns 409 |
| Erase | POST `/content-deletion-previews`, native approval within 2 minutes (the preview expires after 120 s), then POST `/content-deletions` | The preview needs `job_id` and no open handle or pending delivery. The commit needs `preview_id`. The worker rechecks the destination, full paths, sizes, modification times and file identities. On Windows it deletes through the same handles it used to verify the files. Poll the operation for the outcome |
| Labels and defaults | GET/POST/PATCH/DELETE `/categories`, `/tags`. GET/PATCH `/settings`. GET `/statistics` | Owned collections and validated account defaults. A label change never removes files |
| Events | GET `/events?after={cursor}`, optionally `Accept: text/event-stream` | JSON pages of up to 100 events, or SSE (`event: job`, `id: <cursor>`, `: heartbeat`). Events are kept for 7 days. On 410, fetch a fresh queue and use its event cursor |
| Sign out | DELETE `/sessions/current` | Revokes the presented token |

Use a unique `Idempotency-Key` for each job submission, edit, state change, batch, removal, label or settings mutation, and erasure commit. Inspection and deletion preview creation do not reuse receipts. [The journal](../workers/torrent/storage.py) accepts keys of 1–128 word characters, periods, colons or hyphens. Send `If-Match: "N"` for an individual job’s current revision, the deletion preview/commit, or a settings edit. For a retry, preserve the key, method, route, revision and body. A matching retry returns the original admission receipt. Successful submission records the job. Check its manifest separately for verified delivery. Poll its operation ID to distinguish acceptance, success, supersession and failure. A 412 requires a fresh read. A conflict on reuse of an idempotency key requires checking the original payload. Batch revisions travel with each item. Label requests use `name` and, when renaming, `new_name`. File selection accepts priorities 1–7 for selected indexes.

Trusted application enrollment uses native `{"op":"issue","gateway":true,"profile":"<application account>","scope":"read submit control"}`. Protect the returned signing key in the client’s credential store. Exchange an assertion at `POST /sessions/delegated` with `gateway_id`, `account`, `nonce`, `expires` (Unix seconds) and `signature`. Sign the UTF-8 bytes of Python-compatible compact JSON for `[gateway_id,account,"Tlachihuani.Torrenter",nonce,expires]` with HMAC-SHA256 using the UTF-8 signing key and lowercase hex output. The server checks the enrolled account, a single-use nonce of 20–128 characters and a maximum 90-second assertion window. The resulting token inherits the enrollment scopes. **Revoke access** in XT invalidates the operator’s sessions and enrollments. Tlamatini already ships the wrapper. Its Torrenter workspace proxy and wrapped Torrenter agent obtain a direct per-account credential with all five scopes through `Tlachihuani.Jobs.exe --control`. They do not use gateway enrollment.

## Ownership and recovery

### A busy engine

In [1.15.0](releases/v1.15.0.md), the engine listens for storage, error, status and
tracker notifications. It processes every disk-pause and checkpoint acknowledgement.
With tracing enabled, each batch logs up to four examples of each alert type per
account and counts the rest. A background writer formats the trace. When the queue
fills or a log is locked, the engine keeps serving requests and reports omitted
trace entries when logging resumes.

XT shows **Busy** when transfer counts are slow. The REST line shows whether the web
listener is running. **Open** is available while the listener is up. A queued read
can return HTTP 503 after one second. The pending command keeps its own reply.
Refresh the workspace after a busy response. If the outcome of a write is unclear,
use the original operation key and payload to retrieve its receipt.

The [load check](../tests/integration/jobs_under_load.py) runs the console host
against a private loopback seed with tracing on. It polls health, the download list
and XT's status request, stops and restarts the engine during a transfer, and checks
the resulting file against its SHA-256. See the [dated results](verification/2026-12-13-torrenter.md).

Since [1.0.1](releases/v1.0.1.md), an engine that is slow to answer is treated as busy,
not dead. [WorkerChannel](../src/Tlachihuani.Jobs/WorkerChannel.cs) gives ordinary requests a 15-second budget, including time in the queue. GET requests and status probes wait at most one second for the channel. A transfer-count probe gets one second for its reply after the request is written. When a fully written request times out, Jobs keeps the engine running and discards the late reply. An interrupted write can instead force recovery. Before enforcing the 3-minute hung threshold,
Jobs checks whether that reply has already arrived in its queue; a queued late reply
does not restart a healthy engine, even after a long idle interval. An overdue reply
that has not arrived still triggers recovery. The startup check allows 60 seconds. A web request
the engine does not answer gets **503** (*The Torrenter engine is busy or restarting.
Try again shortly.*) while the web facade stays up, and Jobs' status reports
`engine_busy`. The workspace refreshes the queue one request cycle at a time, normally every two seconds. The delay doubles after a failure up to 30 seconds. Hiding the page suspends automatic queue refreshes. Open magnet inspections and erasure requests have separate polling loops.

Before 1.0.1, the engine traced every step of every generator expression, so its
first answer after a start took about 18 seconds; Jobs ended the engine and its web
facade after 15 seconds and the restarts repeated until XT's 40-second readiness
check failed. The engine no longer traces generator expressions and storage checks
once per item: inspecting 1,000 files went from 415,143 to 84,041 trace entries.

### Stalled queues and verification (source correction, 10 November 2026)

The two-per-account/four-per-host limits are unchanged. After 180 seconds without
payload progress, an unfinished running transfer yields only when other eligible
queued work is blocked. It retains partial data and running intent, waits at least
60 seconds and retries behind waiting work. The snapshot reports `phase: queued`,
`queue_reason: stalled_retry` and `retry_in_seconds`; the journal records
`stalled_retry`. No timer changes user-paused or user-stopped jobs. No-progress
rotation excludes checking, verifying and completed/seeding transfers, and does not
disconnect a stalled transfer when the waiting job can already use a free slot.

Publication waits for [`torrent_paused_alert`](https://libtorrent.org/reference-Alerts.html#torrent_paused_alert)
before hashing: `pause()` itself is asynchronous. A missing disk acknowledgment becomes an explicit recoverable error
after 60 seconds. Recheck clears the failure and validates the retained pieces;
successful publication clears obsolete errors. Completed jobs retain their
completion even when the peer session's desired state is stopped. Actual errors
and delivery failures remain visible. Rapid Stop/Start finishes releasing the old
handle before reopening it rather than leaving a paused handle occupying a slot.
Label/revision edits during hashing retain the disk-pause acknowledgment.

The two Tlamatini clients normalize historical completed/stopped snapshots, label
obsolete errors as `previous_error`, expose recovery guidance and restrict workspace
actions to eligible selections. Scheduler and disk synchronization changes belong
to Jobs and require a separate service update. No build or installation was run for
this source correction; the live queue was inspected without changing its jobs.

Run `tests/integration/test_transfer_recovery.py` visibly for the real local-peer
starvation/restart regression, then the existing magnet and delivery suites.
`tests/desktop/torrenter_table.py` drives both editions' real source workspace and
authenticated Jobs API against isolated QA records, with headed Chrome. Its UI
records are not evidence of downloading; the peer suite supplies that evidence.
The 10 November run passed 64 automated checks and 48 headed-browser checks across
both editions. Four real local-peer payloads completed despite two silent swarms.
An independent read-only installed audit matched all 432 delivered files from 21
completed downloads. The [dated verification record](verification/2026-11-10-torrenter-recovery.md)
identifies the original evidence location; those results predate the checkout
relocation. The installed service and its three unfinished downloads were left unchanged.

### Windows Downloads publication (1 November 2026)

When issuing a credential, [JobsEndpoint](../src/Tlachihuani.Windows/JobsEndpoint.cs) asks [DownloadDelivery](../src/Tlachihuani.Windows/DownloadDelivery.cs) to prepare `Torrenter/<account folder>` under the operator's Windows Downloads known folder and grant the Jobs service Modify access there. It can also prepare a fallback under Tlamatini's `content_generated` folder.
The identification-only pipe is unchanged: the service validates the authenticated
caller's ownership and account folder name. The controller checks for reparse
points while preparing the folder. The service opens the account directory and
checks its final Windows path; it needs no permission to list the parent
`Downloads\Torrenter` or the rest of the user's Downloads. The worker checks the
destination again before copying. The private journal and service working
directories remain protected.

Jobs automatically copies each completed, hash-verified selection into that folder,
under its job ID, and publishes each file atomically. The service retains its
working copy; closing either Tlamatini or the browser does not interrupt delivery.
Previously completed jobs are backfilled after that account connects. Existing
files with different content are preserved and reported as a delivery failure.
Successful delivery is persisted across service restarts. A user-modified or
removed delivered file is reported, rather than silently recreated on every poll.

Status includes `delivery_state`, `saved_to` and `delivery_error`. A registered
account's manifest distinguishes `download_verified` from the delivered
`verified` result. Use `delivery_state: saved` and `verified: true` to confirm delivery. `output_root` can describe the intended location even while copying is pending or failed. `service_output_root` identifies the working copy after verification. Removing a record keeps
both copies. [Erase files…](#erase-files) requires approval in XT and uses the recorded delivery location. When there is no registered destination or preparation error, `service_store` means only the working copy was verified. In this case the manifest can return `verified: true` without a copy in Downloads.

In 1.15.0 a `tlm-` profile with a valid GUID uses that GUID without separators as its account folder. Other profiles use the lowercase SHA-256 of the Windows SID, a slash and the profile. The [delivery worker](../workers/torrent/delivery.py) can fall back to `content_generated\Torrenter\<account folder>\<job ID>` if a fallback is registered and Windows Downloads is unavailable or a copy raises an I/O error. Check `delivery_location` and `downloads_error`. A conflicting file with different content is preserved and reported. Failed copy attempts with a destination can retry after 60 seconds. A previously successful delivery whose files changed is reported for review.

The browser uses the full viewport, anchors its footer at the bottom and allocates
remaining space to the transfer list. The selected detail pane has a configurable
share; obsolete fixed grid heights are migrated while columns and sorting remain.

Repeat the filesystem checks with `python tests/integration/test_delivery.py` and
the real tracker/peer suite with `tests/integration/jobs_swarm.py` from a verified
visible foreground console. These tests include Windows Downloads delivery,
restart recovery, account isolation, record retention and reviewed file erasure.

For an existing **script-managed** installation, an administrator runs
`packaging\windows\Update-Jobs.ps1` from a visible foreground PowerShell console.
Success prints the registered program directory, an update ID and the SHA-256 of
the installed Downloads worker. An operator can run the same script with
`-VerifyOnly` to compare the installed host and worker files with the published
payload without stopping a service. This compares the files listed in `$required` in [Update-Jobs.ps1](../packaging/windows/Update-Jobs.ps1), including `wwwroot/index.html`. It does not compare the entire runtime or workspace asset tree. For wizard installations, follow the [installer upgrade instructions](../packaging/setup/README.md).

For an existing queue, run `tests/desktop/torrenter_workspace.py` from a visible
console with the installed Jobs executable, `--installed`, the edition's loopback
`--controller` URL, `--username` and `--verify-completed COUNT`. Headed Chrome
signs in, reads that account's manifests, and verifies the length and SHA-256 of
every file in those completed jobs against the operator's Windows Downloads folder. `COUNT` must match the total completed jobs in the account and be positive. This check requires the normal Downloads location, so a valid `content_generated` delivery will fail it. This mode does not add jobs, change preferences or remove files.

* `src/Tlachihuani.Jobs/` registers each approved provider adapter in the host. Torrenter supervises a private libtorrent worker and a Kestrel child serving the local launcher and API. The signed-in workspace uses the selected Tlamatini edition's own assets. Windows Job Objects bind the children to their owner. Web process exit leaves the engine running.
* `workers/torrent/` owns a single-writer SQLite WAL journal, inspections, durable receipts, per-owner engine sessions, checkpoints and verification. Moving files uses a journaled intent and a same-volume rename. Erasure replays only approved file identities. The host process and the web facade access the journal through the worker.
* The installation identity is in `%ProgramData%\XAIHT\Tlachihuani.Jobs\installation.json`. The protected `state` directory contains the journal and owned files. The native Windows operator has read access to their own output subtree. Agent profile outputs are isolated. The manifest exposes verified paths to the authorized profile.
* Both storage roots reside on the service volume. Admission caps each torrent at 50 GiB and 4,096 files, checks outstanding selected bytes against free space and requires more than 64 MiB of headroom at submission. This check does not preallocate space for the delivered copy. Up to two transfers per owner and four per host are active at once. Public and private torrents have different discovery policies. Seeding is opt-in, limited to 256 KiB/s of upload per account, and stops one hour after completion (or after **Reseed**) or once uploads equal the selected size.
* Metadata discovery has its own four slots. Additional magnets wait in a durable first-in, first-out queue. During `resolving_metadata`, `lookup_state` is either `queued` (no peer timer running) or `active` (up to 180 seconds to obtain metadata). The authenticated inspection activity shows known and connected peer counts while active. An expired lookup can be retried with a new inspection. After metadata arrives, the inspection stays valid for 15 minutes. Submit within that time or inspect again. The separate limit of 32 retained inspections per account still applies.
* The worker package carries hash-verified CPython 3.12.10 and libtorrent 2.1.1. The release uses the private runtime under `Jobs\runtime`. Building and testing it does not install Python packages into Tlamatini.

## Repeat the checks

Use `.\scripts\Test-Jobs.ps1` after publishing to check transfers from a private seed, magnet resolution and independent content verification. To exercise the installed service in headed Chrome, supply `-Installed -BrowserPython <path> -Username <test-account> -Controller http://127.0.0.1:8000`. The installed test signs in to Tlamatini, reloads its workspace, submits a unique fixture, stops it and removes its record. It does not demonstrate a completed download. The installed mode skips the isolated magnet and swarm suites. Keep the foreground development console open for inspection.

The 31 October installed checks covered virtual-account service startup, delegated SCM stop/start, persisted provider stop, native identity verification, XT code approval and the browser admission/stop/remove workflow. Isolated checks also covered file and magnet admission, real 524,288-byte peer transfers with independently matched SHA-256, record removal with the bytes retained, authenticated SSE, hash publication, abrupt host recovery, cross-owner isolation, assertion replay, source path rejection, root relocation and explicit file-erasure approval. Full power-cycle, sign-out, Explorer restart, multi-day transfers, release signing and production packaging remain separate acceptance work.
