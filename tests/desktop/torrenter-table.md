# Torrenter table regression checks

Referenced by **[1.0.0](../../docs/releases/v1.0.0.md)**; the latest version is
**[1.15.0](../../docs/releases/v1.15.0.md)**. The
[10 November record](../../docs/verification/2026-11-10-torrenter-recovery.md)
reports 48 passing headed checks, 24 per edition.

Run from a verified visible foreground development console. These checks do not
install, restart or modify Windows services. They do not touch either edition's
normal database, account settings or downloads.

```powershell
node --test tests/unit/workspace_table.test.cjs
python tests/desktop/torrenter_table.py --output C:\Development\XAIHT\repo\Tlachihuani\artifacts\verification\table-review --english C:\Development\XAIHT\Tlamatini --spanish C:\Development\XAIHT\Tlamatini-Spanish
```

Use a fresh output directory and checkouts with distinct folder names. The runner places a Chrome profile and each edition's database under that output directory. It copies Shoter from the English checkout. Reusing an output folder can retain fixture state.

Use the prepared Python 3.12 development environment with Django, Playwright,
psutil, pywin32 and Shoter's dependencies, a locally installed Chrome, and the
existing `artifacts/jobs-runtime` libtorrent package. No browser or dependency is
downloaded by this test. Keep output outside Windows user profiles.

`table_server.py` serves each checkout's actual workspace views and assets with
Django authentication, CSRF checks and persistent account profiles. Its transport
adapter delegates to the real Jobs API, engine snapshot code and SQLite journal
in process. It deliberately bypasses the installed Windows control pipe. The
isolated journal contains 263 historical QA records for one account and 12 for
another. [The fixture](table_server.py) inserts them directly into SQLite to exercise a second API page. The current submission endpoint refuses new jobs at 100 retained records per account. No torrent network
session is started. Ports 19431 and 19432 must be available.

Recovery checks send actual Start/Stop and Recheck requests through the source
workspace and API adapter, preserve completed/stopped file/source controls, and
verify that ineligible actions are disabled. For the first account in each edition, the runner returns one empty HTTP 200 session response to test the workspace's bounded read retry. Torrent mutations are never
intercepted for success or automatically replayed by that retry.

The headed browser checks all twelve data headers in both directions against an
independent Python ordering calculation, keyboard and secondary sorting, search
beyond the first API page, combined filters, invalid ranges, pagination, selection
across pages, view persistence, column hiding/reordering, compact rows, the last
visible-column guard, restored defaults, transfer details and account isolation.
Responsive checks target 1600 × 1000, 390 × 844 and 320 × 740 CSS pixels, including the footer and settings dialog. Windows display scaling is accounted
for by resizing the browser and asserting the resulting dimensions.

The runner writes `results.json`, `SUMMARY.html` and selected page screenshots to the output folder. Shoter also captures **all screens** at selected checkpoints. Close private windows before starting. Test servers and their dedicated browser
close afterward; the development console remains available for inspection.
This is source workspace integration coverage, not installed-service, release
installation or end-to-end download acceptance.

The [Node tests](../unit/workspace_table.test.cjs) import [table.js](../../src/Tlachihuani.Jobs/wwwroot/table.js) from this checkout. The [headed tests](torrenter_table.py) load each Tlamatini edition's workspace through Django. Neither check compares asset files byte for byte. Review `workspace.html`, `workspace.css`, `table.js`, `layout.js` and `workspace.js` together with each edition's `Tlamatini/agent/torrenter_workspace` copies, Django asset allowlist and `build_runtime_assets.py`.

The [local workspace script](../../src/Tlachihuani.Jobs/wwwroot/workspace.js) uses `crypto.randomUUID()` for operation keys. Preserve any edition-specific `operationKey()` fallback for plain HTTP on a LAN when synchronizing these files.
