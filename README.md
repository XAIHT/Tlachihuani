<!-- Tlachihuani — Created for Angela López Mendoza · XAIHT · @angelahack1 -->

<p align="center">
  <img src="assets/branding/readme-hero.svg" alt="Tlachihuani connects the XT tray, Windows services, Flow Pills, HandGI, Remote-Controller, Torrenter and the local REST API." width="1280" />
</p>

<h1 align="center">Tlachihuani</h1>

<p align="center">
  <b>The Windows companion platform for Tlamatini.</b><br />
  Manage independent Windows services from the <b>XT</b> tray, run up to 256 concurrent <b>Flow Pills</b> by default,<br />
  send prompts from your phone through <b>xaiht.org</b>, run resilient <b>Torrenter</b> queues,<br />
  and use <b>HandGI</b> to adjust volume, switch applications and tabs, or control the active window with one or both hands.
</p>

<p align="center">
  <a href="docs/releases/v1.15.1.md"><img src="assets/branding/badge-version.svg" alt="Tlachihuani v1.15.1, latest release — release notes" /></a>
  <a href="#installation"><img src="assets/branding/badge-windows.svg" alt="Windows 11 x64 installation" /></a>
  <a href="packaging/setup/README.md"><img src="assets/branding/badge-package.svg" alt="Offline ZIP installation package" /></a>
  <a href="#build-from-source"><img src="assets/branding/badge-dotnet.svg" alt="Build with .NET 10" /></a>
  <a href="docs/torrenter.md"><img src="assets/branding/badge-rest.svg" alt="REST API v1 guide" /></a>
</p>

<p align="center">
  <b>Latest release: <a href="docs/releases/v1.15.1.md">v1.15.1</a></b> · first official release <a href="docs/releases/v1.0.0.md">v1.0.0</a> (after pre-releases 0.1.0–0.40.1) ·
  <a href="LICENSE"><b>MIT License</b></a><br />
  Offline Windows installer &amp; uninstaller · Self-contained .NET 10 + CPython/libtorrent · Optional XT at sign-in · Control Panel removal
</p>

<p align="center">
  <a href="#at-a-glance">At a glance</a> ·
  <a href="#architecture">Architecture</a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="#tray-controls">Tray controls</a> ·
  <a href="#security-and-current-boundaries">Security</a> ·
  <a href="#installation">Install &amp; uninstall</a> ·
  <a href="#build-from-source">Build</a> ·
  <a href="#documentation">Documentation</a>
</p>

---

## At a glance

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>Flow Pills</h3>
      <p>Open, draw and run Tlamatini's <code>.flw</code> agentic flows and <code>.fpmt</code> prompt flow pills in a dedicated desktop window—without modifying or running them on open.</p>
      <ul>
        <li>Up to <b>256 concurrent flows</b> by default (configurable <code>1–4096</code>) with RAM-aware admission that protects Windows free memory.</li>
        <li>Live-colored graph canvas matching Tlamatini's palettes and shapes, interactive <b>Reply bar</b> (<code>Send</code> / <code>Yes</code> / <code>No</code>), and independent live log tails.</li>
        <li>Kill-on-close <b>Windows Job Objects</b> per run, drag-and-drop loading, and <b>Keep running</b> background mode.</li>
      </ul>
      <p><a href="docs/flow-pills.md">Read the Flow Pills guide →</a></p>
    </td>
    <td width="50%" valign="top">
      <h3>Remote-Controller &amp; Phone Prompts</h3>
      <p>Host <b>Tlamatini-RC</b> locally as an independent service and connect your computer to <b>xaiht.org</b> with zero open ports or firewall rules.</p>
      <ul>
        <li>XT connects to xaiht.org over <b>outgoing HTTPS</b>. The first poll requests an immediate reply. While online, each poll can wait up to 25 seconds. Your network must allow this connection.</li>
        <li>Send real prompts to an explicitly approved English or Spanish Tlamatini account from a phone, with synchronized <b>Ask Execs</b> approvals, cancellation and reload-safe receipts.</li>
        <li>The separate <a href="docs/remote-controller.md">local browser client</a> supports English and Spanish, P-256 enrollment, rich replies, file downloads and schedules.</li>
      </ul>
      <p><a href="docs/xaiht-link.md">xaiht.org link →</a> · <a href="docs/remote-controller.md">Remote-Controller →</a></p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>Torrenter Jobs &amp; REST API v1</h3>
      <p>Background torrent downloads owned by the independent <code>Tlachihuani.Jobs</code> service—keep downloading even after you close the browser or Tlamatini.</p>
      <ul>
        <li>Private, hash-pinned <b>CPython 3.12.10 + libtorrent 2.1.1</b> engine with a single-writer SQLite WAL journal and local loopback REST + SSE API (<code>127.0.0.1:12064</code>).</li>
        <li>4-slot FIFO magnet metadata queue, 180-second stalled-slot rotation, and disk-complete <b>SHA-256 verified delivery</b> to <b>Downloads → Torrenter</b>.</li>
        <li>12-column sortable, filterable, per-account workspace with full paths in XT before erasure and a receipt showing the outcome.</li>
      </ul>
      <p><a href="docs/torrenter.md">Read the Torrenter &amp; REST API guide →</a></p>
    </td>
    <td width="50%" valign="top">
      <h3>XT Tray &amp; Unified Diagnostics</h3>
      <p>Operate three least-privilege virtual-account Windows services from a single unelevated system tray companion.</p>
      <ul>
        <li>The graphical installer leaves the three Windows services <b>Manual / Stopped</b>. Start them together in XT or choose an individual service in <b>Runtime</b>.</li>
        <li>Roslyn <b>TraceWeaver</b> adds diagnostics to eligible C# code. The logger masks recognized secrets and summarizes repeated polling activity.</li>
        <li>Rotation-safe <b>See log</b> viewer (256 KiB paging, 4-worker parallel search across the current log and up to 40 retained files) plus copyable <code>Last-service-error.txt</code> failure reports.</li>
      </ul>
      <p><a href="docs/log-viewer.md">Log viewer →</a> · <a href="docs/panel-and-tray.md">Panel &amp; tray →</a></p>
    </td>
  </tr>
  <tr>
    <td colspan="2" valign="top">
      <h3>HandGI gestures</h3>
      <p>Control sound, turn pages, switch applications or move through tabs with hand signs. Build a sequence to move, resize, close, minimize, maximize or restore the active window, or open Start. Camera images are processed on your PC.</p>
      <ul>
        <li>HandGI offers 22 built-in signs in <b>Statics</b> and 15 named choices per hand in <b>Dynamics</b>. With the packaged defaults, <b>Right-Palm-Up Hand</b> raises the volume, <b>Right-Palm-Down Hand</b> lowers it and <b>Peace and love</b> toggles mute.</li>
        <li>For <b>Open hand</b>, face your palm toward the camera and point your fingers straight up. With your fingers tilted, show either the palm or the back of your hand. For <a href="docs/handgi.md#side-hands">Left-side Hand or Right-side Hand</a>, keep the fingers upright and together with the little-finger edge toward the camera.</li>
        <li>For the four <a href="docs/handgi.md#palm-up-and-palm-down">palm up and palm down signs</a>, hold either hand flat at any height in view. Face your palm toward the ceiling or floor. Check both directions in <b>Try it → Last signs</b> before assigning an action. An adaptive filter reduces isolated bright and dark specks when they appear across the picture. <a href="docs/verification/2026-12-27-handgi-palm-retraining.md">Recognition checks and limits</a></li>
        <li>For <a href="docs/handgi.md#cycle-through-applications-or-tabs">Alt+Tab or Ctrl+Tab</a>, hold Alt or Ctrl with one hand and repeat a sign with the other. Teach your own sign by showing it three times. Use <b>Settings…</b> on a static sign to tune its response. A lock marks signs reserved by enabled sequences.</li>
        <li><b>Dynamics</b> includes eight saved sequences. Seven start enabled. <b>Move Window 2</b> starts off. You can practice a disabled gesture on a sample window before enabling it. Hand control starts paused in the packaged profile.</li>
        <li><b>Move window</b> places the window’s upper-left corner at your hand on the first lock. <b>Resize window</b> maps opposite hands to opposite corners. Bring them close to shrink the window or spread them to fill the screen in one hold. The mouse stays free.</li>
        <li>Choose a stage, then <b>Left settings…</b> or <b>Right settings…</b> to tune recognition and movement for that sign. <b>Try it</b> shows what each hand is doing.</li>
        <li>A per-user process in the signed-in session (never Session 0); <code>Ctrl+Alt+H</code> pauses or resumes hand control from any program.</li>
        <li>HandGI can run on the CPU. Automatic selection considers compatible graphics adapters and can use the CPU when GPU inference is unavailable.</li>
      </ul>
      <p><a href="docs/handgi.md">Read the HandGI guide →</a></p>
    </td>
  </tr>
</table>

---

## Architecture

Tlachihuani separates the user session (XT, Flow Pills and HandGI) from Session 0 background services. Each Windows service runs as its own virtual account (`NT SERVICE\*`), and remote phone prompts travel exclusively over XT's outgoing HTTPS connection.

<p align="center">
  <img src="assets/branding/readme-architecture.svg" alt="Tlachihuani 1.15.1 architecture diagram: outgoing HTTPS link to xaiht.org without opening an inbound internet port, unelevated Windows User Session (XT System Tray, HandGI camera and DirectML hand models for sound, Tab shortcuts and active-window gestures, Local Browser and Tlamatini Panels, Flow Pills Window), three Session 0 virtual-account Windows services (Tlachihuani, Tlachihuani.Jobs on 127.0.0.1:12064, Tlachihuani.RemoteController on 127.0.0.1:12481), Installed Tlamatini (English and Spanish), plus unified trace logging, native Control CLI and Tlachihuani-Controller API, and isolated ProgramData state." width="1280" />
</p>

<details>
<summary><b>Plain-text architecture schematic (for terminals &amp; raw Markdown viewers)</b></summary>

```text
  ╭──────────────────────────╮                      ┌──────────────────────────────────────────────────────────────────────────────┐
  │ ANY NETWORK · INTERNET   │                      │ WINDOWS USER SESSION · UNELEVATED                                            │
  │                          │                      │                                                                              │
  │  xaiht.org · TlamatiniRC │◄── HTTPS polling  ───┤  XT System Tray & Control CLI         Local Browser & Tlamatini Panels       │
  │  Phone & browser prompts │    (outgoing only ·  │  Tlachihuani.Tray.exe · Control --api Panels → Torrenter · Tlamatini-RC PWA  │
  │  HTTPS relay · not E2EE  │     no open port)    │  Services · RC · See log · DPAPI      12-col workspace · P-256 browser keys  │
  ╰──────────────────────────╯                      │     │                                                                        │
                                                    │     ├── per-user pipe ──►  HandGI · Tlachihuani.HandGI.exe                   │
                                                    │     │                      Static signs, key holds and window locks          │
                                                    │     │                      Camera → hand models → volume or window action    │
                                                    └─────┬───────────────────────────────────┬───────────────┬────────────────────┘
                                                          │ ACL Named Pipes (local DACL)      │ :12064        │ :12481
                    ┌─────────────────────────────────────┼───────────────────────────────┐   │ HTTP/SSE      │ HTTP/WS
                    │                                     │               ┌───────────────┼───┘               │
                    ▼                                     ▼               ▼               ▼                   ▼
  ╔════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════════╗
  ║ SESSION 0 · THREE INDEPENDENT WINDOWS SERVICES  (Own-process · NT SERVICE\* · Manual / Stopped on install & reboot)            ║
  ║                                                                                                                                ║
  ║  ┌──────────────────────────────┐     ┌─────────────────────────────────────┐     ┌─────────────────────────────────────────┐  ║
  ║  │ Tlachihuani        [PRIMARY] │     │ Tlachihuani.Jobs           [:12064] │     │ Tlachihuani.RemoteController   [:12481] │  ║
  ║  │ Service\Tlachihuani.Service  │     │ Jobs\Tlachihuani.Jobs · 127.0.0.1   │     │ RCServer\Tlachihuani.RC.Server          │  ║
  ║  │ Core lifecycle & 2s pulse    │     │ Provider registry & Kestrel API/SSE │     │ P-256 grants, receipts & schedules      │  ║
  ║  └──────────────┬───────────────┘     └──────────────────┬──────────────────┘     └────────────────────┬────────────────────┘  ║
  ╚═════════════════╪════════════════════════════════════════╪═════════════════════════════════════════════╪═══════════════════════╝
                    ┆ Service trace logs                     │ Owned Windows Job Object                    │ Approved account adapter
                    ┆ (copied into Tlachihuani.log by XT)    ▼                                             ▼
  ┌─────────────────┴───────────────┐     ┌─────────────────────────────────────┐     ┌─────────────────────────────────────────┐
  │ Unified Diagnostics & Logs      │     │ Private Torrenter Worker  [SHA-256] │     │ Installed Tlamatini           [EN & ES] │
  │ Tlachihuani.log (256 MiB × 41)  │     │ CPython 3.12.10 · libtorrent 2.1.1  │     │ HKCU\Software\XAIHT\Tlamatini           │
  │ Roslyn TraceWeaver · masked     │     │ SQLite WAL · 4-slot FIFO magnets    │     │  • Chat engine, Ask Execs & cancel      │
  │ Quiet idle · 4-worker See log   │     │ 180s stall rotation → Downloads\... │     │  • Panels: Torrenter & Remote-Control   │
  └─────────────────────────────────┘     └─────────────────────────────────────┘     │  • Agent templates & Python (.flw)      │
                                                                                      │  • Configured Ollama models (.fpmt)     │
  ╭───────────────────────────────────────────────────────────────────────╮           │                                         │
  │ Flow Pills Window (--flow-pills)      [USER SESSION · NOT SESSION 0]  │  Per-run  │                                         │
  │ .flw agentic flows & .fpmt prompt pills · 256 runs at once by default ├───Jobs───►│  (Independent lifetime · never owned    │
  │ RAM-aware admission · Kill-on-close Job Objects · Live log tails      │  & Ollama │   by Windows SCM services)              │
  ╰───────────────────────────────────────────────────────────────────────╯           └─────────────────────────────────────────┘
```

</details>

| Plane | Binary / Service | Identity & Startup | Endpoint / Responsibility | Reference |
| :--- | :--- | :--- | :--- | :--- |
| **Primary service** | `Tlachihuani` (`Service/Tlachihuani.Service.exe`) | `NT SERVICE\Tlachihuani` · Manual | Core lifecycle, heartbeat and ACL named pipe (v1) | [Lifecycle](docs/lifecycle.md) |
| **Jobs host** | `Tlachihuani.Jobs` (`Jobs/Tlachihuani.Jobs.exe`) | `NT SERVICE\Tlachihuani.Jobs` · Manual | Provider registry, private Torrenter worker and REST/SSE facade on `127.0.0.1:12064` | [Torrenter](docs/torrenter.md) |
| **Remote-Controller** | `Tlachihuani.RemoteController` (`RCServer/Tlachihuani.RC.Server.exe`) | `NT SERVICE\Tlachihuani.RemoteController` · Manual | Live EN/ES RC web client, device grants, sessions, durable receipts and schedules on `127.0.0.1:12481` | [Remote-Controller](docs/remote-controller.md) |
| **XT companion** | `Tray/Tlachihuani.Tray.exe` | Signed-in Windows user · Unelevated | System tray, Services & RC panels, unified `Tlachihuani.log`, launch broker and outgoing `xaiht.org` link | [Panel & tray](docs/panel-and-tray.md) |
| **Flow Pills** | `Tray/Tlachihuani.Tray.exe --flow-pills` | Signed-in Windows user · Separate process | Visual `.flw` / `.fpmt` runner (256 concurrent runs by default, configurable 1–4096), isolated Windows jobs and live log tails | [Flow Pills](docs/flow-pills.md) |
| **HandGI** | `HandGI/Tlachihuani.HandGI.exe --service` | Signed-in Windows user · Separate process | Static signs for sound, page keys and Tab shortcuts, plus one- or two-hand sequences for Windows actions. Includes practice and on-screen feedback | [HandGI](docs/handgi.md) |
| **Native CLI** | `Control/Tlachihuani.Control.exe` | Caller session · Transient | Primary-service lifecycle and events, or one JSON request from Tlachihuani-Controller through `--api` | [Control protocol](docs/control-protocol.md) · [Controller](docs/controller-door.md) |

---

## Quick start

> [!TIP]
> **Already installed?** Right-click **XT** beside the clock. **Start Services** also starts HandGI and can turn on the camera. To start only Jobs for downloads, use **Show panel → Services… → Runtime → Torrent engine → Start**. The [Jobs health endpoint](http://127.0.0.1:12064/api/v1/health) reports engine readiness. XT turns color when the primary service, Jobs API and Remote-Controller are ready. Check HandGI and Flow Pills separately.

### Run Flow Pills

1. **Open the window.** Right-click **XT → Flow Pills…**, open **Show panel → Services… → Runtime → Flow Pills → Open**, or launch `Tlachihuani.Tray.exe --flow-pills [file.flw] [file.fpmt]`. You can also drag and drop `.flw` or `.fpmt` files onto the window. **Opening a file never runs it.**
2. **Inspect and run.** Review nodes, wires and settings on the live canvas (**Ctrl+wheel** zooms, drag or wheel pans, double-click fits). Press **F5** (or **Run**) to start; press **Shift+F5** (or **Stop**) to stop cleanly.
3. **Follow live & reply.** Watch **Run events**, a pill's **Transcript**, and every agent's own log tail in real time. When a flow pill asks a question, answer in the **Reply bar** (**Enter**, or **Yes / No** for a decision).
4. **Keep running in the background.** Closing the window while flows run lets you choose **Keep running** (reopen anytime from **XT → Flow Pills…**) or **Stop and close**. Configure `max_runs` (`1–4096`) and `reserve_mb` in `%LOCALAPPDATA%\XAIHT\Tlachihuani\FlowPills\settings.json`.

See [Flow Pills](docs/flow-pills.md) for limits, admission rules and agent discovery.

### Send a real prompt from your phone

> **Prefer pictures?** Sign in at [xaiht.org](https://xaiht.org/guide) and choose **Guide me**. It shows these steps one at a time, in English or Spanish.

1. **Start Tlamatini and Remote-Controller on the PC.** Sign in to your English or Spanish Tlamatini account and enable it in **Panels → Tlachihuani · Remote-Controller**. Start **Remote-Controller** from XT.
2. **Connect this PC once.** Sign in at **xaiht.org → Tlamatini-RC**, add your computer to generate an `xrc_` key (shown only once; XT keeps it as this computer's saved credential), then paste it in **XT → Show panel → Services… → xaiht.org → Connect…**.
3. **Approve the exact account.** On the **xaiht.org** tab, choose **Accounts…** for the connection marked **Online**. Check the English or Spanish Tlamatini account you intend to share and press **Save account access**. **Erase old accounts…** is a separate, irreversible operation. Review [which connections and data it affects](docs/xaiht-link.md#old-connections-and-accounts) first.
4. **Chat from your phone.** Open **xaiht.org → Tlamatini-RC**, choose your computer and approved account, and send a prompt. Refresh keeps the existing conversation; full answers larger than 8 MiB are refused with a named reason (`response_too_large`).

**Ask Execs** requests approval for selected protected actions (such as Executer), not every tool; Monitor Netstat is a read-only exemption. See [setup and privacy](docs/xaiht-link.md) and the [actual phone acceptance record](docs/verification/2026-11-23-hosted-prompts.md).

### First download

1. **Open your workspace.** Choose **Panels → Torrenter Workspace** in Tlamatini, or **XT → Show panel → Services… → Runtime → REST workspace → Open**. XT opens a launcher page that finds the running Tlamatini, then its login page, so the queue shown belongs strictly to the account that signs in—even if the browser was signed in elsewhere. When both editions are running, choose one, then sign in. Tlamatini must be running.
2. **Inspect metadata.** Select **Add torrent**, paste a magnet URI or choose a `.torrent` file, then select **Inspect metadata**. Jobs resolves up to four magnets at once; additional magnets queue in FIFO order and start their 180-second peer timeout only when a slot opens.
3. **Start the transfer.** Pick the files you want and choose **Download selected files**. You can close the browser or Tlamatini while `Tlachihuani.Jobs` continues downloading.
4. **Verify your files.** Open the completed transfer’s **Verified output** tab for the actual output folder and per-file SHA-256 checksums. The normal destination is **Downloads → Torrenter**. A registered, usable Tlamatini `content_generated` folder can serve as a fallback.

> [!NOTE]
> **Remove record** keeps downloaded files. [**Erase files…**](docs/torrenter.md#erase-files) lists the selected working files and copies Torrenter can prove it created in the recorded delivery folder. In **XT → Show panel → Services… → Access → File erasure → Review erasure**, check each full path and size in bytes. Approve only if you want to delete every listed copy. The preview expires after two minutes.

---

## Tray controls

**Remote-Controller** (`Tlachihuani.RemoteController`) is managed independently as its own service plane. It is **Manual / Stopped** on installation and is always attempted by the user's explicit **Start Services**, together with the primary service, Jobs/Torrenter, HandGI and Flow Pills. One startup failure does not prevent the other attempts; the final report names every failed component. Torrenter stays isolated in its own Jobs plane.

| What you want to do | Where to go | What happens |
| :--- | :--- | :--- |
| Start all components | **XT → Start Services** | Attempts the primary service, Jobs/Torrenter, Remote-Controller, HandGI and Flow Pills. Opening Flow Pills runs no flow. The icon turns color when the Windows services and API are ready. |
| See the installed version | **XT → Show panel** | The version is beside the title **Service overview**, also while the services are stopped. |
| Check a slow download | **XT → Show panel → Services…** | Inspect Jobs, engine and web readiness, or open the workspace for progress, trackers and peers. |
| Run `.flw` flows & `.fpmt` pills | **XT → Flow Pills…** | Opens the Flow Pills window in its own process; runs up to 256 flows concurrently by default, with live logs. |
| Configure sound, shortcut and window gestures | **XT → Show panel → Services… → Runtime → HandGI** | Start, Stop, Pause or Turn on hand control (or press `Ctrl+Alt+H`); **Signs…** opens HandGI’s **Gestures** tab. Use **Statics** for single signs or **Dynamics** to create, practice and enable a gesture with a key or window lock. **Camera…** and **Try it…** open the corresponding pages. See [HandGI](docs/handgi.md). |
| Manage Tlamatini-RC locally | **XT → Remote-Controller…** | Start/stop/restart RC, invite & approve browsers by fingerprint, edit permissions and open the local RC client. |
| Connect to xaiht.org | **XT → Show panel → Services… → xaiht.org → Connect…** | Saves your `xrc_` key (DPAPI-protected) and opens the outgoing HTTPS link. Since 1.14.1, [several people](docs/xaiht-link.md#several-people-on-one-pc) can connect their own accounts, all at the same time. See [xaiht.org guide](docs/xaiht-link.md). |
| Allow phone prompts | **XT → Show panel → Services… → xaiht.org → Accounts…** on the selected online connection | Grant access to a specific English or Spanish Tlamatini account. See [account setup](docs/xaiht-link.md#allow-an-account-and-send-a-real-prompt). |
| Inspect unified logs | **XT → Show panel → Services… → See log** | Opens `Tlachihuani.log` inside XT, pauses on scroll/select, and searches across all retained log files in parallel. See [log viewer guide](docs/log-viewer.md). |
| Stop background work | **XT → Stop Services** | Ends HandGI and Flow Pills at once and asks the three Windows services to stop together. Jobs gets extra time to save progress while stopping. XT verifies shutdown and stays available. |
| Hide only the icon | **XT → Exit Tray… → Hide XT and keep running** | Keeps services, flows and XT's remote connections running. Open either shortcut to restore the same icon. |
| End all resident activity | **XT → Exit Tray… → End everything and exit** | Cancels pending startup, stops all Tlachihuani components and ends owned workers, waits for recovery checks, then exits. Any failure keeps XT visible with its report. Cancel leaves everything as it is. |

<details>
<summary><b>CLI switches and keyboard shortcuts</b></summary>

#### Command-line entry points

| Command | Behavior |
| :--- | :--- |
| `Tlachihuani.Tray.exe` | Starts the XT tray companion (icon only) in the current user session. If XT is already running there, it shows that XT's overview instead. |
| `Tlachihuani.Tray.exe --show` | Starts XT (or brings the running instance forward) and opens the service overview. |
| `Tlachihuani.Tray.exe --remote-controller` | Opens the Remote-Controller panel directly. |
| `Tlachihuani.Tray.exe --flow-pills [files…]` | Opens the Flow Pills window and loads any supplied `.flw` / `.fpmt` files without executing them. |
| `Tlachihuani.HandGI.exe [--service] [--camera-off] [--show PAGE]` | Starts HandGI for the signed-in user, or hands over to the one already running. `--service` opens no window; `--show` opens `signs`, `camera`, `try` or `expert`; no arguments opens the Gestures tab. `--camera-off` starts without the camera. |
| `Tlachihuani.Control.exe [status \| events [--cursor N] \| start \| stop \| restart]` | Runs a single synchronous JSON/SCM control command against the primary service. |
| `Tlachihuani.Control.exe --api` | Reads one JSON request on standard input and writes one JSON reply. See the [controller guide](docs/controller-door.md) for supported operations, permission prompts and limits. |

#### Keyboard shortcuts

* **Flow Pills window:** `Ctrl+O` open files · `F5` run selected flow · `Shift+F5` stop followed run · `Ctrl+Tab` / `Ctrl+Shift+Tab` switch flows · `Ctrl+wheel` or `+` / `-` zoom canvas · `0` or double-click an empty spot fit canvas · arrow keys or `Shift+wheel` pan canvas.
* **HandGI:** `Ctrl+Alt+H` pauses or turns on hand control from any program.
* **See log viewer:** `Ctrl+F` focus search · `F3` / `Shift+F3` find newer/older across retained logs (`Enter` in the search box finds older) · `Ctrl+Home` beginning · `Ctrl+PageUp` / `Ctrl+PageDown` page through file · `Ctrl+End` resume live follow · `Esc` cancel search or close.

</details>

---

## Security and current boundaries

| Area | Implemented guarantee | Current 1.15.1 boundary |
| :--- | :--- | :--- |
| **Service privilege & startup** | Three separate own-process virtual accounts (`NT SERVICE\*`), Manual/stopped on install and reboot with the graphical installer; the developer scripts in `packaging/windows` register the primary and Jobs services as Automatic (Delayed Start). Optional login shortcut starts XT only—never services or downloads. | Clean-Windows installation and reboot acceptance of the 1.15.1 package remain open gates ([1.15.1 notes](docs/releases/v1.15.1.md)). |
| **Closed operation surface** | ACL-protected local named pipes and loopback-only HTTP (`Host`, `Origin`, `Sec-Fetch-Site`, CSP, `no-store`, rate limiting). Never executes arbitrary commands, executable paths, or browser-supplied PIDs. XT's **Stop Services** ends a service only through the process Windows names for it, after checking its executable against the installation. | `Tlachihuani.Elevated` force-stop helper and the separate **Panels → Tlachihuani** lifecycle modal remain planned design targets. |
| **xaiht.org phone prompts** | XT uses outgoing HTTPS polling without opening an inbound port for the website link, DPAPI-protected computer keys, explicit per-account immutable bindings, durable idempotency and secret-masked logs (prompt/answer bodies excluded from XT logs). Since 1.2.0 a key waiting for website approval keeps its local grants, and a revoked or removed key withdraws them ([xaiht.org link](docs/xaiht-link.md)). Remote-Controller periodically removes revoked grants and eligible inactive accounts. Since 1.14.1 up to eight website accounts stay connected at the same time, each with its own key and permissions. | Uses ordinary authenticated HTTPS where **xaiht.org is trusted with plaintext**—not end-to-end or post-quantum encrypted. Real-phone denial/no-execution and cancellation were not completed before tests stopped; the wording-only website candidate was built but not promoted ([23 Nov evidence](docs/verification/2026-11-23-hosted-prompts.md)). |
| **Local Remote-Controller** | Loopback-only (`127.0.0.1:12481`), P-256 non-exportable browser signing keys, 5-minute single-use invitations with full fingerprint comparison, DOMPurify HTML sanitization, `outcome_unknown` on disconnect instead of replay. | Direct LAN/VPN/Internet transport, ML-KEM-1024 / ML-DSA-87 post-quantum profile (`post-quantum-required` fails closed) and phone audio capture remain disabled ([Remote-Controller](docs/remote-controller.md)). |
| **Flow Pills & Torrenter** | Flow Pills normally discovers agents, Python and models through the installed Tlamatini. Explicit agent or interpreter overrides require review. Runs own their processes through Windows Job Objects. Torrenter rejects (HTTP 422) torrents with symlinks, non-UTF-8 names or unsafe paths, verifies SHA-256 after the disk-complete pause, and requires native XT approval to erase files. | Flow Pills passed visible source runs with installed Tlamatini agents; a real Ollama-answered pill and Terminater steps are not yet verified ([Flow Pills](docs/flow-pills.md#verification--25-november-2026)). In public mode Torrenter listens on an ephemeral port on all IPv4 interfaces (DHT, UPnP/NAT-PMP) and refuses LAN/private addresses; the developer install scripts add inbound firewall rules, the graphical installer adds none. |
| **HandGI** | Runs only in the signed-in user's session. XT reaches it through a pipe only that user can open, whose server must be the process `service.json` names, and ends it only after checking that record's PID, start time and executable. Camera pictures are never saved or sent, and the camera map draws only shapes from the hand's joints, never the camera's picture. | [Tilt and shortcut tests](docs/verification/2026-12-22-handgi-tilt-tab.md) covered CPU and GPU photo replay and simulated key delivery. [Recorded tests in 1.9.0](docs/verification/2026-12-22-handgi-absolute-lock.md) measured four full-screen resize cycles under one lock. The 1.5.0 claw grab and **Try it** list passed camera-off checks on 11–12 December ([evidence](docs/verification/2026-12-11-handgi-claw-grab.md)); the [25-video comparison](docs/verification/2026-12-29-handgi-palm-continuity.md) still found missed frames and repeated activations. Live camera checks for these changes and clean-Windows installation and reboot acceptance remain open. The 6–7 December record still covers the Close sequence: 500 optical replays of five recorded right-hand Close gestures, 735 timing variations and five resident runs that closed a disposable File Explorer window ([evidence and scope](docs/verification/2026-12-06-handgi-recorded-close.md)). |
| **Packaging & verification** | Self-contained offline ZIP with `manifest.json`, `SHA256SUMS.txt` and `.zip.sha256`; MSI cabinet payloads are verified byte-for-byte against published files. | Current builds are **unsigned**; Authenticode signing requires a publisher certificate. |

---

## Installation

Requires **Windows 11 x64**. The offline package bundles private **.NET 10** and hash-pinned **CPython 3.12.10 + libtorrent 2.1.1** runtimes—no separate SDK or runtime installation is needed. Setup registers three independent services (`Tlachihuani`, `Tlachihuani.Jobs`, `Tlachihuani.RemoteController`), installs HandGI with its models, and runs **XT** in the signed-in Windows session.

### Install with the Windows wizard

1. **Extract the release archive.** Download `Tlachihuani_Release_v1.15.1_Win11x64.zip` from [GitHub](https://github.com/XAIHT/Tlachihuani/releases/tag/v1.15.1), compare its SHA-256 with the [checksum file](docs/releases/v1.15.1.md#download-checksum), right-click → **Extract All**, and open **START-HERE.html** for the offline illustrated guide. If Tlachihuani is already installed, even an earlier 1.x release, [uninstall it](#uninstall-and-keep-your-downloads) first: the installer does not install over an existing installation. Your downloads and job journal remain on disk.
2. **Run Installer.exe as your normal Windows operator.** Choose whether **XT should appear at Windows sign-in** (applies to all users on the PC). Select **Review**, verify version **1.15.1**, operator, destination and startup choice, then choose **Install** and approve the Windows administrator prompt.
3. **Locate XT.** After **Installation complete**, XT opens gray in your normal session (check the hidden-icons arrow beside the clock). **Start menu** and **Desktop** shortcuts always reopen it. If the wizard itself was launched elevated, launch XT from either shortcut in your normal desktop session.
4. **Start services on demand.** All three services remain **Stopped / Manual** after installation and reboot. Signing in opens XT only if you opted in. Choose **XT → Start Services** when you want the components online. This also launches HandGI, which opens the selected or available camera on a fresh installed start. **HandGI → Camera → Turn the camera off** stops capture.

### Uninstall and keep your downloads

1. In XT, choose **Exit Tray… → End everything and exit**, then wait for shutdown to complete (and close XT in any other signed-in session). Hiding the icon alone does not stop resident activity.
2. Remove Tlachihuani via **Control Panel → Programs → Programs and Features → Tlachihuani → Uninstall**, **Settings → Apps → Installed apps**, **Uninstall Tlachihuani** in Start, or the version-matched **Uninstaller.exe → Review → Uninstall**, then approve UAC.
3. Your delivered files, protected installation identities and Jobs journal remain on disk. Reinstall as the same Windows operator to reuse them. If Windows requests a restart, restart before reinstalling.

> [!IMPORTANT]
> **Legacy PowerShell installation?** The MSI wizard refuses to overwrite script-managed deployments. Follow the [Windows packaging guide](packaging/windows/README.md) and [Jobs operating guide](docs/torrenter.md#windows-installation) first. See the [Windows setup guide](packaging/setup/README.md) for prerequisites, recovery, MSI logging and visible acceptance harnesses.

<details>
<summary><b>Troubleshooting first launch &amp; failed service actions</b></summary>

* **XT icon missing after setup:** Open **Tlachihuani XT** from Start or Desktop, or press **Win+R** and run:
  ```bat
  "C:\Program Files\XAIHT\Tlachihuani\Tray\Tlachihuani.Tray.exe" --show
  ```
* **Overview shows Stopped on first launch:** That is expected—services install Manual/stopped. Right-click the gray XT icon (check the hidden-icons overflow beside the clock) and choose **Start Services**. Confirm [http://127.0.0.1:12064/api/v1/health](http://127.0.0.1:12064/api/v1/health) returns `{"api_version":1,"engine":"ready"}`.
* **Service action failed:** The diagnostic dialog lets you inspect and **Copy report**. The latest redacted report is also saved beside `Tlachihuani.log` as `Last-service-error.txt` in `%LOCALAPPDATA%\XAIHT\Tlachihuani\`.

</details>

---

## Build from source

Create the complete, verified offline distributable from a visible Command Prompt at the repository root:

```bat
Build-Release.cmd
```

Or run `.\Build-Release.cmd` in a visible foreground PowerShell console (see [visible development execution](docs/development-execution.md)). Each run selects the highest numeric local `vX.Y.Z` or `X.Y.Z` tag (for 1.15.1, `v1.15.1`; suffixed tags like `v1.15.1-rc.1` are ignored; the tag must be an ancestor of the current checkout, and uncommitted changes are built and recorded in `source.json`), stamps product metadata and numeric internal project dependency ranges, runs checks, publishes the **six** self-contained x64 components (`Service`, `Control`, `Tray`, `Jobs`, `RCServer`, `HandGI`) into fresh staging, builds and verifies the WiX MSI and ZIP allowlist, and writes:

* `dist\Tlachihuani_Release_v<version>_Win11x64.zip`
* `dist\Tlachihuani_Release_v<version>_Win11x64.zip.sha256`

The ordinary build packages the versioned HandGI settings. To capture your Windows account’s saved HandGI settings and build with them, use `Build-Release-With-Installed-HandGI.cmd`. This also works after uninstalling Tlachihuani. The launcher uses the new build’s HandGI reader if the installed copy is gone. It replaces `config/HandGI.ReleaseSettings.json` in this checkout with the captured settings, so later ordinary builds package them too. Logs and source provenance stay under `artifacts/release-builds/`. See the [release command guide](docs/release-building.md) for prerequisites and version selection. The first build that includes HandGI downloads its graphics-card packages into the builder's own package folder. If that restore stalls, see [when restore stalls](docs/release-building.md#when-restore-stalls).

<details>
<summary><b>PowerShell component commands, tracing knobs &amp; solution layout</b></summary>

Use the .NET SDK pinned in [global.json](global.json) inside a visible foreground PowerShell console at the repository root:

```powershell
.\scripts\Build.ps1 -Mode Check
.\scripts\Build.ps1 -Mode Publish
.\scripts\Build-Setup.ps1
.\artifacts\publish\Control\Tlachihuani.Control.exe status
.\artifacts\publish\Tray\Tlachihuani.Tray.exe --show
```

* **Build modes:** `Check` restores locked dependencies, builds Release and runs the native + RC test suites; `Publish` outputs the six self-contained win-x64 components (`Service`, `Control`, `Tray`, `Jobs`, `RCServer`, `HandGI`) plus the pinned Python/libtorrent runtime under `artifacts/publish/`; `Build-Setup.ps1` builds the MSI, Installer.exe and Uninstaller.exe from published outputs and writes the offline bundle and ZIP under `artifacts/setup/<version>/`, without the package checks that `Build-Release.cmd` runs.
* **Compile-time tracing (`tools/Tlachihuani.TraceWeaver`):** Wired in via `Directory.Build.targets` without altering source files (`#line` preserved). Override with `-p:TlachihuaniTrace=methods` or `-p:TlachihuaniTrace=off`, and adjust runtime verbosity with `TLACHIHUANI_LOG_LEVEL` (`trace`, `debug`, `info`, `warn`, `error`, `off`).
* **Solution layout (`Tlachihuani.slnx`):**
  * `src/Tlachihuani.{Contracts,Core,Windows,Client}` — shared protocol, lifecycle, SCM/ACL and pipe libraries
  * `src/Tlachihuani.{Service,Control,Jobs,RC,RC.Server,Tray,FlowPills,HandGI,HandGI.Core}` — the three services, CLI, tray companion, Flow Pills engine and HandGI
  * `src/Tlachihuani.RC.Cloud` — cross-platform development lab host (not part of the Windows MSI)
  * `workers/torrent` & `workers/flowpills` — private Python libtorrent worker and standalone `.flw` compiler
  * `tools/Tlachihuani.TraceWeaver` — Roslyn statement/method trace weaver
  * `packaging/setup` & `packaging/windows` — WiX 4 MSI wizards and PowerShell deployment scripts
  * `tests/Tlachihuani.{Checks,RC.Checks,HandGI.Checks}` — lifecycle, Remote-Controller and HandGI check executables

</details>

<details>
<summary><b>Hosted Tlamatini-RC development lab (isolated HTTPS loopback)</b></summary>

Separate from the live outgoing HTTPS `xaiht.org` prompt channel, `Tlachihuani.RC.Cloud` provides an isolated HTTPS loopback lab for the hosted English/Spanish client, real OIDC sign-in, bounded WebSocket relay, and Linux container checks:

* [English validation guide](docs/hosted-development.md)
* [Guía de validación en español](docs/hosted-development.es.md)

This development profile does not enable Internet access, modify installed applications, or deploy to `xaiht.org`. Production end-to-end/post-quantum encryption and trusted-client gates stay closed; Torrenter remains independent.

</details>

---

## What's new in 1.15.1

Released on 1 January 2027, [**1.15.1**](docs/releases/v1.15.1.md) fixes [Torrenter file erasure](docs/torrenter.md#erase-files). XT shows the full path and size of each copy. Torrenter checks the entire list before deleting any files, including when delivery used `content_generated`. The workspace now reports the outcome after you approve the request.

Files already in place and older copies without a record proving Torrenter created them stay on disk. Check the list in XT before you approve. [See what the tests covered](docs/verification/2027-01-01-documentation-audit.md#torrenter-erasure-follow-up).

### 1.15.0 · Tlachihuani-Controller

Released 29 December 2026, [**1.15.0**](docs/releases/v1.15.0.md) adds support for **Tlachihuani-Controller** in [Tlamatini 2.5.0](https://github.com/XAIHT/Tlamatini/blob/main/docs/changes/2026-12-29-v2.5.0.md). Ask for help in English or Spanish with a phone connection, hand sign or Flow Pill. A new gesture created through the controller starts disabled. Deleting one requires confirmation on the PC. On 30 December the installed 1.15.0 passed eight read-only guide and search flows across both editions. Installed changes and approvals still need separate checks. [How it works](docs/controller-door.md) · [Checks and limits](docs/verification/2026-12-29-controller-door.md)

### 1.14.2 · Steadier palm gestures

Released 29 December 2026, [**1.14.2**](docs/releases/v1.14.2.md) helps HandGI distinguish **Left-Palm-Down Hand** from **Claw open** and avoid repeating a shortcut while you hold the same pose. To trigger the shortcut again, relax your hand clearly for at least 250 ms. Try it in [Practice](docs/handgi.md#palm-up-and-palm-down) before assigning an action.

In the [final comparison](docs/verification/2026-12-29-handgi-palm-continuity.md), extra actions fell from 25 to 17 across six sampling schedules on three left-hand sweeps with all four palm directions enabled. All 263 missing left-hand frames remained. This comparison measures the final adjustment on one person's recordings.

### 1.14.1 · Several xaiht.org accounts at once

Released 28 December 2026, [**1.14.1**](docs/releases/v1.14.1.md) keeps several xaiht.org accounts connected at the same time. Before, connecting your phone with a second account disconnected the computer that used the first one. Now each account has its own card in **XT → Show panel → Services… → xaiht.org**, with its state, **Accounts…** and **Disconnect**. Up to eight can stay online together. If an account was disconnected this way, connect it once more with a new key. [Several people on one PC](docs/xaiht-link.md#several-people-on-one-pc) · [Checks and limits](docs/verification/2026-12-28-several-accounts.md)

### 1.14.0 · Old accounts and connections

Released 28 December 2026, [**1.14.0**](docs/releases/v1.14.0.md) adds hourly checks for revoked permissions and eligible inactive accounts while Remote-Controller is running. Replaced accounts must match the name, edition and Windows user and have been unused for seven days. Unfinished work can delay cleanup. **Accounts… → Erase old accounts…** asks for confirmation. Removing an account affects its remote data across connections and leaves Tlamatini’s own chats intact. [What is erased and when](docs/xaiht-link.md#old-connections-and-accounts) · [Checks and limits](docs/verification/2026-12-28-rc-old-data.md)

### 1.13.0 · Palm up and palm down

Released 27 December 2026, [**1.13.0**](docs/releases/v1.13.0.md) adds four signs for a flat hand. Hold your left hand palm up, then turn it palm down without changing its height. In **Try it → Last signs**, look for **Left-Palm-Up Hand** followed by **Left-Palm-Down Hand**. Repeat with your right hand. All four signs start off in Statics. [Use a wrist turn to change pages](docs/handgi.md#palm-up-and-palm-down) or hold a window while you move it.

HandGI filters scattered specks and grain on a copy of the picture, leaving the preview unchanged. In two recorded palm sequences, retraining increased correct readings from 799 to 850 of 1,188 labeled frames. The left palm facing down accounted for 28 of the 51 additional correct readings. Both hands kept the same labels across all 4,057 frames in six older recordings. [See the noise checks, missed signs and limits](docs/verification/2026-12-27-handgi-palm-retraining.md).

### 1.12.0 · Side hands and picture noise

Released 27 December 2026, [**1.12.0**](docs/releases/v1.12.0.md) adds **Left-side Hand** and **Right-side Hand**. Hold your fingers straight up and together, then turn the edge along your little finger toward the camera. Both signs are optional. Try them in **Try it → Last signs** before assigning a window lock or holding Alt or Ctrl while your other hand advances the selection.

HandGI filters bright and dark specks and can examine a different crop when a hand is hard to see. The CPU and GPU each recognized all 17 original calibration photos on four consecutive readings. Heavy noise still caused missed signs. [Set up the new signs](docs/handgi.md#side-hands) · [See the replay results](docs/verification/2026-12-27-handgi-side-hands.md)

### 1.11.1 · Changing the camera

Released 24 December 2026, [**1.11.1**](docs/releases/v1.11.1.md) keeps HandGI running when you change the camera. Choosing another camera in **Camera** settings, or turning the camera off from a HandGI window, could end HandGI while it closed the camera in use. HandGI now opens and closes the camera on background threads. Gestures and settings are unchanged. [Camera and teaching reliability](docs/handgi.md#camera-and-teaching-reliability) · [Camera-off verification](docs/verification/2026-12-24-handgi-camera-change.md)

### 1.11.0 · Holds through unclear pictures

Released 23 December 2026, [**1.11.0**](docs/releases/v1.11.0.md) keeps a held window locked when the camera picture of your hand turns unclear for a moment, for example while the hand crosses your face. The window waits where it is and follows your hand again as soon as the sign is clear. A clear hand that stopped making the sign still releases it.

A hand that the tracker loses briefly continues the same **Move window** or **Resize window** hold when it returns near the place where it was lost, even under a new tracking identity. The tracker also looks again at the last position of a missed hand for up to six pictures. [When the picture turns unclear](docs/handgi.md#grab-a-window-with-the-claw) · [Camera-off verification](docs/verification/2026-12-23-handgi-hold-noise.md)

### 1.10.0 · Tilted signs and keyboard holds

Released 22 December 2026, [**1.10.0**](docs/releases/v1.10.0.md) adds **Left tilted palm**, **Right tilted palm**, **Left tilted back of hand** and **Right tilted back of hand**. Show an upright palm for **Open hand**. Use **Try it → Last signs** to see the difference before enabling a shortcut.

Choose **Alt+Tab** for applications or **Ctrl+Tab** for tabs. For a single step, leave the key locks clear. To go further, keep one hand in its assigned sign and release and repeat the other sign. For example, hold Alt with your left palm upright and tilt your right palm once per application. Relax the left hand to select. [Set up key holds](docs/handgi.md#cycle-through-applications-or-tabs) · [Camera-off verification](docs/verification/2026-12-22-handgi-tilt-tab.md)

### 1.9.0 · Absolute window placement and per-sign controls

Released 22 December 2026, [**1.9.0**](docs/releases/v1.9.0.md) places the active window at your grip as soon as a gesture locks, even if Windows must restore it first. Direct placement replaces the earlier mouse drag and Windows Snap behavior. Two hands can take a window from its allowed minimum to the full monitor and back in one hold. The default minimum is 10 × 10 pixels when the application permits it.

Tune a static sign or a single hand in a gesture stage. The editor includes a response plot, independent tracking and noise settings, and optional metric controls calibrated to the physical display. [HandGI guide](docs/handgi.md) · [Recorded measurements](docs/verification/2026-12-22-handgi-absolute-lock.md) · [Spanish technical manual](output/pdf/HandGITlachihuaniTechnicalDesign_Spanish.pdf)

### 1.8.0 · Hand frames and two-hand resize

Released 16 December 2026, [**1.8.0**](docs/releases/v1.8.0.md) lets HandGI hold a window with both hands. Four new signs, two for each hand, frame a corner of a window: **Front Left Hand Frame**, **Back Left Hand Frame**, **Front Right Hand Frame** and **Back Right Hand Frame**. Lock two opposite corners and the new action **Resize window** carries the window when both hands move together and resizes it when they move apart or closer; open a hand to let it go. New users get the gesture **Resize Window** switched on. The claw now holds a window through Windows' own drag, so Windows snaps it at the top, the corners and the sides of the screen, as it does for the mouse.

### 1.7.1 · Version in the main window

Released 15 December 2026, [**1.7.1**](docs/releases/v1.7.1.md) shows Tlachihuani's version in XT's main window, beside the title **Service overview** (**XT → Show panel**). It stays there while every service is stopped. The box with the primary service's own version is now called **Service version**.

### 1.7.0 · HandGI on any computer and steadier recognition

Released 15 December 2026, [**1.7.0**](docs/releases/v1.7.0.md) runs HandGI on computers without an NVIDIA card: it uses another graphics chip or the processor by itself. It judges every camera picture, so a finished gesture is no longer lost, and averages the picture first to remove noise: in recordings with noise and poor light it recognized 41 of 42 actions instead of 21. The claw now keeps the windows of older programs where your hand holds them between two screens with different scales. [Release notes](docs/releases/v1.7.0.md) · [Using HandGI](docs/handgi.md)

### 1.6.0 · Ready-made signs, lock and page keys

Released 15 December 2026, [**1.6.0**](docs/releases/v1.6.0.md) gives HandGI's **Statics** eight ready-made signs. The V sign (**Peace and love**) mutes or unmutes; **Open hand**, **Back of the hand**, **Closed fist**, **Claw open** and **Claw closed** start switched off for you to assign. Two new actions, **Page Up (Re Pág)** and **Page Down (Av Pág)**, can be given to any sign in Statics and to any gesture in Dynamics; none is assigned to begin with. A sign that an enabled gesture in **Dynamics** uses is locked (🔒) in Statics, so it never also changes the sound or presses a key. **Back of the hand** is also a sign choice for gestures, and Statics and Dynamics now share the Gestures page evenly. [Release notes](docs/releases/v1.6.0.md)

### 1.5.2 · Saved HandGI settings after uninstall

Released 13 December 2026, [**1.5.2**](docs/releases/v1.5.2.md) lets you build with your saved HandGI configuration even after uninstalling Tlachihuani. The capture command uses the freshly built reader when the installed copy is gone. Keep the saved settings and gesture library or legacy diagram. The ordinary builder still uses the versioned master. [Choose a build method](docs/release-building.md#handgi-release-settings)

### 1.5.1 · Torrenter, shutdown and first-use gestures

For new profiles, **Minimize Window** replaced **Close** for the right-hand Open hand → Closed fist sequence. Existing libraries keep their actions.

Released 13 December 2026, [**1.5.1**](docs/releases/v1.5.1.md) keeps Torrenter responsive during fast downloads by limiting repeated alert messages and writing the trace in the background. If transfer counts take longer to arrive, **XT → Show panel → Services… → Runtime** shows **Busy**. You can still open the workspace while its listener is running. Counts return when the engine answers.

**Stop Services** gives Jobs extra time to save download progress. XT waits for Windows to confirm shutdown. [Torrenter guide](docs/torrenter.md) · [Tray controls](docs/panel-and-tray.md)

### 1.5.0 · HandGI claw grab and Try it list

Released 12 December 2026, **1.5.0** lets HandGI grab the active window with a claw. Close your claw, thumb tip on the index fingertip, and the window follows your hand; open it to let go. The camera's edges reach the screen's edges, the window glides when your hand reaches an edge, and a small camera map shows where your hand is without ever showing the camera's picture. New users get four enabled gestures: **Close**, **Maximize-Window**, **Open Start** and **Move Window**. **Try it** now lists every sign each hand makes, and when a hand comes into view or leaves. Requested by Angela López Mendoza and implemented by Claude (Opus 5.5). [Release notes](docs/releases/v1.5.0.md) · [Claw guide](docs/handgi.md#grab-a-window-with-the-claw).

### 1.4.0 · HandGI first-use configuration

Tlachihuani **1.4.0**, released 10 December 2026, gives new HandGI users three enabled gestures. Close the active window with a right open hand followed by a fist. Reverse the signs to maximize it. Make the fist-to-open sequence with your left hand to open Start. Hand control starts paused. Existing gesture libraries and profiles keep their settings. [Release notes](docs/releases/v1.4.0.md) · [First-use guide](docs/handgi.md#gestures-on-first-use).

### 1.3.0 · HandGI gesture denoise

Tlachihuani **1.3.0**, released 8 December 2026, makes HandGI's gestures hold steady under camera noise. A stage locks only when two camera readings in a row agree, a held sign continues on weaker evidence (a Schmitt-trigger hold), the finger joints can overrule a wrong sign, each hand keeps its identity, and an attempt ends when a needed hand leaves the camera. In **Practice**, the sample window comes back as soon as you start your next attempt. Ideas applied by Claude (Opus 5.5). [Release notes](docs/releases/v1.3.0.md) · [HandGI guide](docs/handgi.md).

### 1.2.1 · HandGI window gestures and Windows setup

Tlachihuani **1.2.1**, released 6 December 2026, includes configurable one- and two-hand window gestures. To try Close, open **HandGI → Gestures → Dynamics → ⋯ → Add preset · Close with right hand**. Practice the right-hand open palm followed by a fist, then enable the gesture and hand control for live use. [HandGI guide](docs/handgi.md).

Setup shows Windows Installer progress and offers **Abort** during installation or removal. It reports the resulting installation state. Resident programs that exited before a removal stay stopped if the transaction rolls back. [Release notes](docs/releases/v1.2.1.md) · [Setup guide](packaging/setup/README.md).

### 1.2.0 · XT follows the website's access decision

Tlachihuani **1.2.0** follows the website's access decision. When xaiht.org answers that a Google account is **waiting for approval**, XT keeps the computer key and its local account grants, so the same key works again once the administrator approves it. When access is **revoked** or the key is removed, XT asks Remote-Controller to withdraw that connection's local grants, and says so when Remote-Controller must be started first. **Accounts…** shows the connected Google email beside the immutable website user number. It is the companion release of Tlamatini v1.99.0. See the [1.2.0 release notes](docs/releases/v1.2.0.md) and [xaiht.org link](docs/xaiht-link.md).

### 1.1.1 · HandGI checked and audit repairs

A source audit of HandGI's Gesture Control corrected gesture decisions, capture, camera start and stop, training and teaching; the repaired Core passed all 27 regression cases. **Exit tray** offers ending all Tlachihuani activity or hiding XT while its background work continues, and Torrenter's hung check, HandGI's command cancellation and the Flow Pills compiler's process ownership were repaired. See the [29 November audit](docs/verification/2026-11-29-gesture-control-audit.md) and the [27 November repairs](docs/verification/2026-11-27-audit-repairs.md).

### 1.1.0 · HandGI and Stop Services

[HandGI](docs/handgi.md) hand signs, a **Stop Services** that ends every service at once, and **Services… → Runtime** sections that give every service the same light, status line and buttons (commit `41b045a`). See the [27 November verification](docs/verification/2026-11-27-handgi.md).

### 1.0.1 · fix release

Tlachihuani **1.0.1** fixes **Start Services** when the Torrenter engine is slow to answer after a start. A slow answer now means busy, not dead: Jobs keeps the engine and the web workspace running instead of restarting them until XT's readiness check gave up, and the engine traces far less. See the [1.0.1 release notes](docs/releases/v1.0.1.md).

### 1.0.0 · first official release

Tlachihuani **1.0.0** is the first official release after pre-releases `0.1.0` through `0.40.1`. See the [1.0.0 release notes](docs/releases/v1.0.0.md).

* **Flow Pills:** **XT → Flow Pills…** opens, draws and executes Tlamatini `.flw` agentic flows and `.fpmt` prompt flow pills—up to 256 at once—with owned Windows jobs, live log tails and an interactive Reply bar ([Flow Pills](docs/flow-pills.md)).
* **Prompts from your phone:** Send typed prompts through **xaiht.org → Tlamatini-RC** to an approved local Tlamatini account with real answers, selective **Ask Execs** approvals and cancellation (`0.40.0`). Answers over 8 MB fail cleanly with `response_too_large` (`0.40.1`).
* **Accurate startup & diagnostics:** **Start Services** confirms readiness without false timeouts, and failed service actions provide a resizable, copyable diagnostic report saved to `Last-service-error.txt` (`0.40.0`).
* **Stable, multi-file log browsing:** **See log** pauses on scroll or selection, reads bounded 256 KiB pages through log rotation, and searches all retained log files in parallel (`0.39.0`; [log viewer guide](docs/log-viewer.md)).

<details>
<summary><b>Pre-release milestones carried forward (0.3.3 – 0.38.0)</b></summary>

#### 0.38.0 · Unified trace logging & quiet idle loops
* XT combines the user's log with available service, worker and script records. The logger masks recognized secret fields and patterns. Keep logs private.
* `TraceLog.Pass` and `tracing.pass_scope` can suppress repeated passes. The .NET logger reports a summary after ten minutes of continued repetition. See [0.38.0 notes](docs/releases/v0.38.0.md).

#### 0.37.0 · xaiht.org link & `Tlachihuani.log`
* Connect this PC to **xaiht.org → Tlamatini-RC** from **Services → xaiht.org** over outgoing HTTPS with no open ports; diagnostic messages arrive as JSON in `Tlachihuani.log`. See [0.37.0 notes](docs/releases/v0.37.0.md) and [xaiht.org link guide](docs/xaiht-link.md).

#### 0.36.0 · Remote-Controller & account-scoped workspace sign-in
* Added the third Windows service, `Tlachihuani.RemoteController`, with per-account XT permissions and synchronized approvals across English, Spanish and RC clients.
* XT's **Open workspace** opens the Tlamatini login page first so the displayed queue always matches the account that just signed in. See [0.36.0 notes](docs/releases/v0.36.0.md).

#### 0.3.3 · Resilient Torrenter queues, recovery & 12-column workspace
* Unfinished transfers stalled for 180 s yield their slot when eligible queued work is blocked (retaining partial files; minimum 60 s retry wait; respecting user Paused/Stopped intent).
* Clear **Start / Resume / Recheck** recovery, completed state preserved when peer sessions stop, and historical errors separated from active or delivery failures.
* Sort all twelve data columns (Shift-click multi-sort), combine search and filters, customize columns/density per account, and verify SHA-256 hashes after libtorrent's disk-complete pause alert.
* See [0.3.3 notes](docs/releases/v0.3.3.md) (64 automated checks, 48 visible browser checks and four real local-peer transfers in source verification).

</details>

---

## Documentation

| For operators & users | For developers & verification |
| :--- | :--- |
| [1.15.1 release notes](docs/releases/v1.15.1.md) · [1.15.0](docs/releases/v1.15.0.md) · [1.14.2](docs/releases/v1.14.2.md) · [1.14.1](docs/releases/v1.14.1.md) · [1.14.0](docs/releases/v1.14.0.md) · [1.13.0](docs/releases/v1.13.0.md) · [1.12.0](docs/releases/v1.12.0.md) · [1.11.1](docs/releases/v1.11.1.md) · [1.11.0](docs/releases/v1.11.0.md) · [1.10.0](docs/releases/v1.10.0.md) · [1.9.0](docs/releases/v1.9.0.md) · [1.8.0](docs/releases/v1.8.0.md) · [1.7.1](docs/releases/v1.7.1.md) · [1.7.0](docs/releases/v1.7.0.md) · [1.6.0](docs/releases/v1.6.0.md) · [1.5.2](docs/releases/v1.5.2.md) · [1.5.1](docs/releases/v1.5.1.md) · [1.5.0](docs/releases/v1.5.0.md) · [1.4.0](docs/releases/v1.4.0.md) · [1.3.0](docs/releases/v1.3.0.md) · [1.2.1](docs/releases/v1.2.1.md) · [1.2.0](docs/releases/v1.2.0.md) · [1.0.1](docs/releases/v1.0.1.md) · [1.0.0](docs/releases/v1.0.0.md) · [0.38.0](docs/releases/v0.38.0.md) · [0.37.0](docs/releases/v0.37.0.md) · [0.36.0](docs/releases/v0.36.0.md) · [0.3.3](docs/releases/v0.3.3.md) | [Architecture & process planes](docs/architecture.md) |
| [Flow Pills guide](docs/flow-pills.md) · [HandGI gesture guide](docs/handgi.md) | [Controller commands & JSON protocol](docs/control-protocol.md) · [The door for Tlachihuani-Controller](docs/controller-door.md) |
| [xaiht.org link, phone prompts & Tlachihuani.log](docs/xaiht-link.md) | [Release building guide](docs/release-building.md) · [Visible execution policy](docs/development-execution.md) |
| [Exploring Tlachihuani.log (log viewer)](docs/log-viewer.md) | [Tlamatini integration design](docs/tlamatini-integration.md) |
| [Remote-Controller (Tlamatini-RC)](docs/remote-controller.md) · [Mobile workspace parity](docs/remote-mobile-parity.md) | [Implementation status & verification evidence](docs/implementation-status.md) |
| [Torrenter workspace & REST API v1](docs/torrenter.md) | [Hosted RC lab (English)](docs/hosted-development.md) · [Guía en español](docs/hosted-development.es.md) |
| [Panel and tray](docs/panel-and-tray.md) · [Service lifecycle](docs/lifecycle.md) | [Several accounts (28 Dec)](docs/verification/2026-12-28-several-accounts.md) · [Old accounts (28 Dec)](docs/verification/2026-12-28-rc-old-data.md) · [HandGI claw grab (11 Dec)](docs/verification/2026-12-11-handgi-claw-grab.md) · [Installer folder release (6 Dec)](docs/verification/2026-12-06-installer-folder-release.md) · [HandGI recorded Close (6 Dec)](docs/verification/2026-12-06-handgi-recorded-close.md) · [HandGI and the 1.0.1 package (27 Nov)](docs/verification/2026-11-27-handgi.md) · [Real prompts (23 Nov)](docs/verification/2026-11-23-hosted-prompts.md) · [Log viewer (22 Nov)](docs/verification/2026-11-22-log-viewer.md) · [xaiht.org link (19 Nov)](docs/verification/2026-11-19-xaiht-link.md) |
| [Windows setup & offline ZIP](packaging/setup/README.md) · [Privileges & local IPC](docs/security-and-installation.md) · [Predeployment checklist](docs/remote-control-predeployment-checklist.md) | [Workspace sign-in (17 Nov)](docs/verification/2026-11-17-workspace-signin.md) · [Remote-Controller (13 Nov)](docs/verification/2026-11-13-remote-controller.md) · [Torrenter recovery (10 Nov)](docs/verification/2026-11-10-torrenter-recovery.md) |

<details>
<summary><b>Under the hood · Local API discovery, repositories &amp; contributor references</b></summary>

The browser workspace and Tlamatini's wrapped Torrenter agent share the same account-scoped Jobs API. With `Tlachihuani.Jobs` running, [open local API discovery](http://127.0.0.1:12064/api/v1). Both Tlamatini editions currently implement **Panels → Torrenter Workspace**, **Panels → Torrenter Sources**, and **Panels → Tlachihuani · Remote-Controller**; the separate **Panels → Tlachihuani** lifecycle modal remains a design target.

| Reference | Location |
| :--- | :--- |
| Authoritative checkout | `C:\Development\XAIHT\repo\Tlachihuani` |
| Tlachihuani on GitHub | [github.com/XAIHT/Tlachihuani](https://github.com/XAIHT/Tlachihuani) |
| Tlachihuani Git origin | `https://github.com/XAIHT/Tlachihuani.git` |
| Tlamatini source checkout | `C:\Development\XAIHT\Tlamatini` |
| Tlamatini Django application | `C:\Development\XAIHT\Tlamatini\Tlamatini` |
| Tlamatini on GitHub | [github.com/XAIHT/Tlamatini](https://github.com/XAIHT/Tlamatini) |
| Verified upstream origin | `https://github.com/XAIHT/Tlamatini.git` |
| Design reference revision | `c18d50815cfe8b1681f805fd4e76c66fbaeabaf6` (`v1.78.0-4-gc18d5081`) |

For the next development session, read [AGENTS.md](AGENTS.md), [CLAUDE.md](CLAUDE.md), and the [session handoff](NEXT_SESSION.md). The [roadmap](docs/implementation-plan.md), [verification plan](docs/verification-plan.md), [project tree](docs/project-tree.md), [source review](docs/source-review.md), and [skill inventory](docs/skill-inventory.md) cover the rest of the checkout. Changes to either repository and publication require their own authorization.

</details>

---

## License

Released under the [MIT License](LICENSE) (Copyright © 2026 XAIHT). See [assets/branding/README.md](assets/branding/README.md) for provenance and usage notes regarding the original XAIHT **XT** emblem.

<p align="center">
  <a href="assets/branding/README.md"><img src="assets/branding/xt-preview.png" alt="Original XAIHT XT emblem" width="64" height="64" /></a><br />
  <b>Created by Angela López Mendoza · XAIHT</b><br />
  <a href="https://github.com/XAIHT/Tlachihuani">Tlachihuani</a> · <a href="https://github.com/XAIHT/Tlamatini">Tlamatini</a> · <a href="LICENSE">MIT License</a>
</p>
