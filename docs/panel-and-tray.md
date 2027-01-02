# Tlachihuani panel and tray experience

In [Tlachihuani 1.15.1](releases/v1.15.1.md), open the Windows **XT** tray icon to start and stop services, open HandGI, or manage access. See [Tray](#tray) for the installed controls. Tlamatini also exposes **Panels → Tlachihuani · Remote-Controller**, **Torrenter Workspace** and **Torrenter Sources**. [Tlachihuani-Controller](controller-door.md) can also request changes through the installed programs. The proposed general-purpose browser lifecycle dialog has a [static concept](design/panel-concept.html) and a separate [integration design](tlamatini-integration.md).

## Hosted prompt integration · 23 November review

The website path now carries real prompts and answers to an explicitly approved
running Tlamatini account through XT's outgoing HTTPS connection and the local
Remote-Controller adapter. It does not open an inbound port or add website launch,
shutdown or phone-audio controls. Diagnostics remain inert and separate from typed
commands. Retries retain identity, receipts survive reload, and full answers use
validated account-bound chunks. Ask Execs follows the existing selective policy;
Netstat is exempt, whereas the tested Executer action displayed approval.

Physical-phone English prompt/answer, reload and approval display were observed.
Real denial/no-execution and cancellation were not completed before tests stopped.
The wording-only website candidate was built but not promoted. Read the
[current integration guide](xaiht-link.md) and [dated evidence](verification/2026-11-23-hosted-prompts.md) before making
installation or release-acceptance claims. This pass changes documentation only;
existing version identifiers and installed services remain unchanged.

## Proposed browser lifecycle panel

### Visual direction

Use Tlamatini's existing gray/slate surfaces, teal accent, Nunito typography, thin bright borders, 8 px card radius, and restrained shadows. Actual source tokens: surface `#4a4f5c`, header/footer `#444853`, accent `#55bbaa`, primary text `#f0f1f7`, body `#c1c5d0`. The implementation references `--tlm-dlg-*` rather than copying a second theme. Keep `dialog_theme.css` last.

Give the original XT icon a compact title position beside **Tlachihuani**, with a subtitle **Windows service · this Tlamatini host**. Use a status badge with icon/text, never color alone. Avoid a giant logo, decorative gauges, or invented workload graphs. Normal body text is roughly .88–.95 rem; title 1–1.1 rem.

Proposed desktop bounds: `min(80vw, 1120px)` wide by at most `74dvh` high; smaller windows use up to 94vw/63dvh with internal body scrolling and a reachable footer. This follows the recent Usage dialog's compact visual scale, not a new global rule for every dialog.

### Content structure

1. **Header:** XT icon, name, host scope, status badge, X.
2. **Overview:** service state, health/freshness, uptime, version. Show an em dash plus explanation where no observation exists. No invented zero values.
3. **Session strip:** tray status for this Windows session, distinguished from service status. A remote browser must not imply the tray belongs to its own computer.
4. **Activity:** bounded timestamped lifecycle events with plain language and expandable diagnostics. Monospace only for paths, IDs and error codes. No credentials or full environment dumps.
5. **Footer:** last observed timestamp, Refresh, Start, Stop; Restart as a secondary action; **Force kill…** separated as a danger action. A visible Close remains available during operations.

| Observed state | Controls and copy |
|---|---|
| Not installed | Refresh and installation guidance; no fake Start success or automatic installation |
| Stopped | Start enabled; Stop/Force kill disabled. Setup configures manual service startup. |
| Starting | Progress text and freshness; conflicting mutations disabled; Refresh/Close available |
| Running / healthy | Stop and Restart enabled; normal read-only monitoring |
| Running / health unavailable | State stays Running; show IPC error and last observation; do not guess a crash |
| Stop timed out | Explain timeout; Refresh, Retry Stop, Force kill… |
| Access denied | Explain required operator access; no elevated browser or hidden privilege retry |
| Connection lost | Explicit stale data; retry refresh; do not display old state as live |
| Incompatible protocol | Show detected versions and compatible-upgrade guidance; disable mutations |

### Interaction contract

Keep this Panels entry usable while chat is answering. Opening it starts a fresh status read; one poll is in flight at a time, coalesced by the server. Closing or hiding the document cancels UI fetches and stops its poll timer. It does not cancel an accepted service action. Reopening reconciles the last operation with SCM status.

Use the existing modal dismissal mechanism (`tlmDismiss` for a custom overlay). Escape, X and Close dismiss without executing anything. An outside click never dismisses. Trap keyboard focus; restore it to the opener when closing. Announce state changes through a polite live region, not every unchanged poll. Respect reduced motion, zoom and forced colors. Keep focus stable while data refreshes.

Stop uses a themed confirmation if an eventual workload reports active work. Force kill always has a themed confirmation: **Force stop Tlachihuani? Active work may be interrupted.** Cancel receives initial focus. A second host-side Windows elevation consent may be required; denying it is a clear canceled result. Browser-side confirmation does not replace host authorization.

## Tray

The native overview shows Tlachihuani's own version beside its title, **Service overview**, also while every service is stopped. Below it are the primary service's health, **Service version**, process ID and uptime, and Torrenter API availability. **Services…** opens three views. **Runtime** gives every service the same section: a light (filled while it runs, a ring when it is off, red when it needs attention), its name, one status line in plain words and its buttons, always in the same place. The sections are **Jobs host**; **Torrent engine** (its Start also starts the Jobs host); **REST workspace**; **Remote-Controller** (Start, Stop, and **Settings…** for the [Remote-Controller panel](remote-controller.md#start-and-stop)); **Flow Pills** (Open; Stop stops every flow the way Tlamatini's Stop does, then closes the [Flow Pills window](flow-pills.md)); and **HandGI** (Start, Stop, Pause or Turn on hand control) with its **Hand signs** line: **Signs…** opens the **Gestures** tab with **Statics** for sound and single shortcuts and **Dynamics** for gesture sequences and key holds. **Camera…** and **Try it…** open the other [HandGI settings](handgi.md) pages. **Access** opens the signed-in download workspace and holds automation credentials and erasure review. **xaiht.org** connects the computer to the Tlamatini-RC page on xaiht.org and shows a card with the state and last contact of [each connected account](xaiht-link.md#several-people-on-one-pc). **Connect…** adds an account without disconnecting the others, and **Disconnect** removes one. The **Accounts…** window of a card lists the ready account first and offers **Erase old accounts…** when closed, unchecked accounts remain; see the [xaiht.org link](xaiht-link.md#old-connections-and-accounts). The header's **See log** opens Tlachihuani.log inside XT. In Runtime, the REST workspace's **Open** always opens the Tlamatini login page first, even when the browser is already signed in, so the queue shown belongs only to the account that signs in there; Access's **Open downloads** keeps the current login. Every view uses Tlamatini's dialog colors, typography and footer actions, and a status line cut short shows its full text when pointed at. File lists wrap long paths and allow scrolling when the list exceeds its own pane. The [visible layout checks](../tests/desktop/README.md) cover the service windows and their secondary dialogs.

To check a hand sign, open **Runtime → HandGI → Try it…** with hand control paused. Hold either palm upright for **Open hand**, then tilt your fingers and check the label for that hand. Turn it over while tilted to check the back of the hand. For repeated switching, open **Signs… → Dynamics** and [assign Alt or Ctrl to one hand](handgi.md#cycle-through-applications-or-tabs). Release that hand before typing.

The tray displays the original [XT icon](../assets/branding/README.md) in color when the primary service is running and healthy, Jobs is running, the trusted Jobs host reports its worker and web server ready, the Torrenter REST health check succeeds on port 12064, and Remote-Controller is ready. The tooltip then reads **Services ready · RC available**. During startup, shutdown, partial availability or an outage it displays a grayscale version of the same icon. The tooltip describes the state in words. Check HandGI and Flow Pills separately in **Runtime**. Neither contributes to the [icon's readiness check](../src/Tlachihuani.Tray/ServiceReadiness.cs). Opening XT at sign-in only observes the services.

The menu begins with **Remote-Controller…**, which opens the Remote-Controller panel (`--remote-controller` opens it directly), followed by **Flow Pills…**, which opens the [Flow Pills window](flow-pills.md) in a process of its own (`--flow-pills [files]` opens it directly; a second launch hands its files to the open window).

**Start Services** attempts all five components: Tlachihuani, Jobs with Torrenter and its REST API, Remote-Controller, HandGI and Flow Pills. Independent branches start in parallel and failures are reported together after all attempts. After successful launch attempts, XT allows up to 40 additional seconds for the three Windows services to pass the readiness check. HandGI and Flow Pills have separate startup checks. A failure opens **Service action failed** with **Copy report**, and the latest report is saved as `%LOCALAPPDATA%\XAIHT\Tlachihuani\Last-service-error.txt`. Legacy inclusion flags do not skip components. Flow Pills opens without executing a flow. A fresh HandGI launch starts its camera using the saved camera and hand-control preferences. Both aggregate Start and Stop remain available when idle, including when only a user-session component needs attention.

**Stop Services** ends HandGI and Flow Pills immediately. Active agent flows own kill-on-close jobs. Prompt pills stop with the Flow Pills process. XT asks Remote-Controller, Jobs and the primary service to stop together. The usual grace period is three seconds. If Windows reports Jobs is stopping, XT allows up to nine more seconds for it to save progress before ending the verified process. Jobs' owned workers end with Jobs. If Windows restarts an ended service through recovery settings, XT watches for up to 75 seconds and stops the restart. An explicit Start cancels that guard. If Windows refuses termination rights, XT reports the component left running.

After the processes exit, XT allows up to ten seconds for Windows to confirm the services are stopped or absent. A single **Stopping…** observation no longer opens a failure dialog. If confirmation times out, the report includes the last known states of all three Windows services.

**Exit Tray…** opens a three-choice dialog, including when SCM services are stopped: XT itself keeps monitoring and remote-connection threads resident.

- **Hide XT and keep running:** hides the icon and overview, preserving services, flows, HandGI, website relay and launch broker. Either XT shortcut restores the existing icon.
- **End everything and exit:** cancels and joins an in-progress startup, ends all components and owned workers, closes the independent RC panel through its verified process record, waits for recovery guards and verifies shutdown before exiting XT. A failure keeps XT visible with its diagnostic report. Active work is interrupted; files and configuration are retained. Unrelated applications, including independently running Tlamatini, are not terminated.
- **Cancel:** makes no change.

**Show panel**, double-click and `--show` open the native overview for individual controls. A three-second poll observes changes made outside the menu; the **Services…** window refreshes every four seconds. Opening or restoring XT starts no services.

The six former menu entries are opt-in in [TrayMenu.cs](../src/Tlachihuani.Tray/TrayMenu.cs). Add the desired `Extra` flags to `Shown` and rebuild to restore them individually. The Tlamatini link reads the validated loopback URL only when selected; the state row displays an observation such as “Stopped”; the other four invoke the existing controller operations. See the adjacent code comments before changing or retiring a shortcut: its panel or CLI counterpart is independent. Aggregate shutdown uses verified process termination; no arbitrary PID or process-name kill command is exposed.

After logon, the companion shows whether the service is stopped or available; it does not implicitly start it. Re-register after Explorer restarts and maintain one icon per session. Windows controls whether that icon appears in the main notification row or its overflow; no silent pinning/settings changes.
