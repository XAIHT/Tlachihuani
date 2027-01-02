# XT tray companion

Right-click XT and choose **Start Services** to attempt **all five components**: the primary service, Jobs with Torrenter and its REST API, Remote-Controller, HandGI and Flow Pills. Branches run independently; a missing component or failure is reported after every branch has been attempted. Legacy inclusion settings no longer skip RC or HandGI. Flow Pills opens without executing a flow. A fresh HandGI launch (with `--service`, which opens no window; HandGI is a per-user process, not a Windows service) starts the saved camera (or available fallback) and applies the saved hand-control setting. Starting XT at sign-in shows only its icon; its Start menu or Desktop shortcut also opens the overview. Neither starts a service.

**Stop Services** ends all five components through SCM and verified process identities. **Exit Tray…** offers **Hide XT and keep running**, **End everything and exit**, or **Cancel**. Hiding retains XT's website relay, launch broker and monitoring threads, as well as all independent services; opening either XT shortcut restores the same icon. Ending cancels an in-progress startup, stops every component and its owned workers, closes the separate RC panel, waits for recovery guards and verifies shutdown before exiting XT. Any failure leaves XT visible with the full error report. Downloads, settings and unrelated applications are retained.

The tray icon is in color when the primary service is running and healthy, the Jobs API and Remote-Controller are ready, and XT is idle. A gray icon can indicate partial availability. Check HandGI and Flow Pills separately in **Runtime**. [TrayAbilities.cs](TrayAbilities.cs) handles XT requests from [Tlachihuani-Controller](../../docs/controller-door.md).

[StatusForm.cs](StatusForm.cs) is the overview. The tag beside its title is XT's own version (`StudioBadge` in [StudioForm.cs](StudioForm.cs)); the **Service version** card is what the running primary service reports, so it is empty while that service is stopped.

[TrayMenu.cs](TrayMenu.cs) owns the menu and the opt-in switches for the six former rows. See [the tray contract](../../docs/panel-and-tray.md#tray) for reactivation and [packaging](../../packaging/windows/README.md) for the optional loopback link format. The proposed host-consent IPC for the browser lifecycle panel is separate from Remote-Controller account approvals. [ServicesLayout.cs](ServicesLayout.cs) and [ServiceRows.cs](ServiceRows.cs) draw the Services window's sections; [HandGIControl.cs](HandGIControl.cs) starts, shows and stops HandGI. In **Runtime → HandGI**, XT’s **Signs…** button opens **Gestures**. Window actions are configured under **Dynamics**. [HandGI](../../docs/handgi.md)

[JobsPanelState.cs](JobsPanelState.cs) requests transfer counts separately from the decision to open the workspace. A delayed inventory can show **Busy** while the REST listener stays available. If the provider cannot be reached, XT marks its status unavailable and retries. [Shutdown deadlines](../../docs/lifecycle.md#deadlines-and-recovery) describe how XT waits for Jobs to save progress and checks the final Windows service states.

**Services → See log** shows Tlachihuani.log ([TlachihuaniLog.cs](TlachihuaniLog.cs), [LogViewerForm.cs](LogViewerForm.cs)). The **xaiht.org** tab connects XT to the Tlamatini-RC page on xaiht.org ([XaihtLink.cs](XaihtLink.cs)); see [the xaiht.org link](../../docs/xaiht-link.md).

For installer maintenance, XT releases the original working directory and receives Restart Manager shutdown requests through a top-level window, even before the overview opens. Ordinary overview Close hides it. A confirmed maintenance shutdown exits the process. [Folder-release verification](../../docs/verification/2026-12-06-installer-folder-release.md)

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
[current integration guide](../../docs/xaiht-link.md) and [dated evidence](../../docs/verification/2026-11-23-hosted-prompts.md) before making
installation or release-acceptance claims. This pass changes documentation only;
existing version identifiers and installed services remain unchanged.
