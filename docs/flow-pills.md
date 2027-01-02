# Flow Pills

Flow Pills opens the flows Tlamatini makes, draws them as Tlamatini drew them, and runs
each one on its own, for as long as it runs:

- **Agentic flows (`.flw`)** from Tlamatini's Agentic Control Panel run with Tlamatini's
  own agents, exactly as its **Start** button runs them. A flow that never ends keeps
  running.
- **Flow pills (`.fpmt`)** from Tlamatini's Prompt Flow Panel run with the models
  Tlamatini is configured with, by the rules of its own runner.

Flow Pills was introduced in [Tlachihuani 1.0.0](releases/v1.0.0.md), the first official release.
The default limit is **256 simultaneous runs** in one window. Each run has a thread and separate logs. Agent flows start their own processes. Prompt pills use Ollama. Flow Pills replaces the unfinished
Tlamatini-FlowPills application, which could open `.flw` files but never ran them and
never opened `.fpmt` files.

## Open it

- **XT tray → Flow Pills…**, or **Show panel → Services… → Runtime → Flow Pills → Open**.
- From a command line: `Tlachihuani.Tray.exe --flow-pills [file.flw] [file.fpmt] …`
- Drop `.flw` or `.fpmt` files onto the window.

Flow Pills runs in your Windows session, not as a Session 0 service: Tlamatini's agents
need your desktop, your profile and your models. There is one window per signed-in user session. A
second launch hands its files to the open window and brings it forward. **Opening a file
never runs it.**

It is a process of its own: **Exit Tray… → Hide XT and keep running** preserves your flows.
**End everything and exit** ends Flow Pills and its owned runs. **Start Services** opens
Flow Pills when it is not running; opening it does not execute any flow.

While the window is open it records its process and how many flows run or wait in it, so
XT's **Services… → Runtime → Flow Pills** section can show it. That section's **Stop** asks
Flow Pills to stop every flow the way Tlamatini's **Stop** does, then close; if flows run
or wait, XT asks you first. The window closes once they have ended and written their
records, or after 30 seconds, and XT ends it if it is still open 10 seconds later.
**Stop Services** ends Flow Pills immediately without another prompt. Active agent jobs end with their processes, and prompt pills stop with the window.

## The window

| Area | What it shows |
| :--- | :--- |
| Header | **Open…**, **Run**, **Pause** / **Resume**, **Stop** (**Stop now** while stopping), **Fit** |
| FLOWS | Every open flow, its nodes and each node's settings. Right-click a flow to run, reload, show it in its folder or close it. Right-click a setting value to copy it. |
| INSPECTOR | The selected flow or node: file, kind, nodes, wires, runs, and a node's state in the run you follow. It refreshes while flows run. |
| Drawing | One tab per flow. Agents keep the Agentic Control Panel's colors, connectors and wires; pills keep the Prompt Flow Panel's shapes, Yes/No outputs and comment bubbles. The followed run colors it live. **Ctrl+wheel** zooms, dragging or the wheel pans, a double-click fits, a click selects a node. |
| RUNS | Every run: number, flow, state, status, elapsed time, busy agents, peak memory and kind. Right-click to pause, resume, stop, open its folders or remove it from the list. |
| LOGS | The selected run's **Run events**, a pill's **Transcript**, and every agent's log, each followed on its own. **Follow the end** keeps the newest line visible; **Open file** shows the log file in File Explorer, selected. |
| Reply bar | Appears when a pill asks something: type an answer and press **Enter**, or choose **Yes** / **No** for a decision. |
| Footer | Flows running and waiting, the limit, free memory, what stays free for Windows, and the Tlamatini agents in use. **Runs folder** opens the records. |

Keyboard: **Ctrl+O** opens files, **F5** runs the selected flow, **Shift+F5** stops the
followed run, **Ctrl+Tab** and **Ctrl+Shift+Tab** move between flows. On the drawing,
**+**/**−** zoom, **0** fits, the arrow keys pan and **Shift+wheel** pans sideways.

## Agentic flows

**Run** compiles the flow with Tlamatini's wiring rules into a folder of its own,
launches its Starters (and FlowHypervisor when the flow has one), and from then on the
agents start one another exactly as they do under Tlamatini.

- **Pause** is Tlamatini's own pause: the running agents are recorded and ended;
  **Resume** starts them again, and they keep their logs and state.
- **Stop** runs the flow's **Ender**, as Tlamatini's Stop button does, and after at most
  20 seconds ends whatever is left. **Stop now** ends everything at once.
- Flow Pills uses the first of these that holds Tlamatini's agents: `agents_root` in
  settings.json, the `TLAMATINI_AGENTS_DIR` variable, the `AgentsRoot`, `SourceAgentsRoot`
  or `InstallLocation\agents` values in `HKCU\Software\XAIHT\Tlamatini`, then
  `<system drive>\Tlamatini\agents`. The agents use `config.json` in the folder above the agents folder. Drives are never scanned.
- [Python discovery](../src/Tlachihuani.FlowPills/TlamatiniInstall.cs) tries the `python` setting, then the installation's `python`, `venv` and `.venv` interpreters. Fallbacks are the user's `PYTHON_HOME`, the process's `PYTHON_HOME` and then `PATH`, skipping `WindowsApps` entries.

The compiler and each agent start inside the agent flow's own Windows job, so
whatever it starts stays there too. Stopping a run ends exactly that run's processes.
Stopping during compilation ends the compiler and its children and records the run
as **Stopped**. Compiler input/output stays in pipes; its temporary-directory environment
uses Tlamatini's own `Temp` folder.
After a run completes, anything the flow started on purpose (an application, a server)
keeps running, as it would under Tlamatini.

## Flow pills

A pill is checked with the same limits and the same refusal sentences as Tlamatini's
Prompt Flow Panel, then played with its rules: the step limit, pause between
operations, delays that count only active time, absolute scheduled times,
`{{last_output}}`, Yes/No decisions, user input, the last 16 history messages, **Feed** and
**Flush embeddings** and **Clean History**. Comments are never run.

- Prompts use Tlamatini's Ollama server, token and models from its `config.json`. The
  token goes only to that server.
- **Terminater** steps type into Tlamatini's visible terminals. They need Tlamatini
  running; without it, the step says so.
- A step with **Multi-Turn** or **ACPX** needs Tlamatini's own tool loop. Such a pill is
  refused before its first operation, naming the step.

## Asking Tlamatini to run a flow

[Tlachihuani-Controller](controller-door.md) can request a run by the name of an open flow or the full local path of a `.flw` or `.fpmt` file. If the path is already open, Flow Pills uses the loaded copy. The returned run number identifies the submission, which may still be waiting in the queue. Ask for that run by number to check its state, read its log or answer a question.

## How many run at once

- By default at most **256** flows run at once (`max_runs`, 1–4096, see below); more wait
  in line, and each waiting run says why.
- Runs start in queue order. A waiting agent flow can hold up a later pill. The first run and prompt pills skip the memory check when they reach the front.
- For another agent flow, when Windows reports memory, Flow Pills checks for **192 MiB** free above the reserve. This estimate controls admission. Actual usage varies. The automatic reserve is 5% of physical memory, limited to 512 MiB–2 GiB. See [FlowCapacity](../src/Tlachihuani.FlowPills/FlowCapacity.cs) and [FlowRegistry](../src/Tlachihuani.FlowPills/FlowRegistry.cs).

`%LOCALAPPDATA%\XAIHT\Tlachihuani\FlowPills\settings.json` can set these. Every value is
optional. A whole number inside its range is obeyed exactly, even one that is bad for the
machine. A value out of range or not a whole number is ignored, and a file over 64 KB or
not valid JSON is ignored entirely.

```json
{
  "max_runs": 64,
  "reserve_mb": 1024,
  "python": "",
  "agents_root": ""
}
```

`max_runs` accepts 1–4096 and `reserve_mb` 0–1,048,576. `python` and `agents_root`
override interpreter and agent discovery. Changes apply the next time Flow Pills starts. If you use [Tlachihuani-Controller](controller-door.md) to change either path, confirm the request in Flow Pills.

## Closing the window

While flows run or wait, closing the window asks:

- **Keep running**: the window hides and the flows go on. **XT → Flow Pills…** brings it
  back. When the last flow ends, the hidden window closes itself.
- **Stop and close**: every flow is stopped the way Tlamatini's Stop does. The window
  closes once they have ended and written their records, or after 30 seconds.
- **Cancel**: nothing changes.

If the process is terminated, prompt pills stop with it and the active agent jobs close, ending their workers. A forced exit can interrupt the last writes to the run records.

## Where things are kept

Under `%LOCALAPPDATA%\XAIHT\Tlachihuani\FlowPills\`:

| Folder | Contents |
| :--- | :--- |
| `runs\{run}\` | The flow exactly as it ran, `events.log`, a pill's `transcript.log`, and `run.json` (how it ended) |
| `pools\{run}\` | The compiled agents, in Tlamatini's own pool layout |
| `inbox\` | Files a second launch asked the open window to load |

While the window is open, `process.json` there names its process and how many flows run
or wait in it, for XT. The window removes it on normal exit. After forced termination a record can remain. XT checks process identity before trusting it.

Flow Pills writes to `Tlachihuani.log` as `xt-flow-pills`.

## For maintainers

- The engine is `src/Tlachihuani.FlowPills`; the window is XT's flow-pills mode in
  `src/Tlachihuani.Tray` (`FlowPillsHost`, `FlowPillsForm`, `FlowCanvas`). The compiler
  `workers/flowpills/flowpills_compile.py` is a standalone port of Tlamatini's Flow
  Compiler; `PromptFlowValidator` mirrors `validate_flow`; `acp-palette.json` holds the
  Agentic Control Panel's colors. Keep them in step with Tlamatini.
- Opening, reloading and drawing never run anything. Runs use only agent templates of the
  Tlamatini installation found as described above.
- End processes only through the run's job, by membership at that moment; never by image
  name or a stale PID.
- The open window publishes `process.json` (a `UserProcessRecord`) and answers two named
  events from `FlowPillsSignals`: **Show** brings it forward, **Stop** stops every flow and
  closes it. XT's Runtime **Stop** sets that event, waits up to 40 seconds and then ends the
  process; **Stop Services** ends it at once through `ForcedStop.UserProcessAsync`, which
  first checks that the record still names that same process. A test folder
  (`TLACHIHUANI_USER_DIR`) gets its own record and event names.
- A run can be **Stopped** a moment before it has written `run.json`. Wait for
  `FlowRegistry.Idle` (every run finished and settled) before closing or exiting.
- Code polled several times a second is `trace-off`, and the window keeps its footer, log
  and inspector out of UI tracing, so following runs does not flood `Tlachihuani.log`.

## Verification · 27 November 2026

Source checks of the work after 1.0.1, since committed in `41b045a`. In a test folder of its
own, the real window published its process with no flows; the Runtime **Stop** closed it and
removed its record; **Stop Services** ended it in under 3 seconds, without asking; and
`Tlachihuani.log` recorded both. These are the 4 Flow Pills checks of visible run
`services-handgi-2026-11-27-h`; see the [27 November verification](verification/2026-11-27-handgi.md).
The installed 1.0.1 package has not been checked for this.

## Verification · 25 November 2026

Source checks only; no installed build was tested.

- `scripts\Build.ps1 -Mode Check`: 13 checks passed, including *Flow Pills: Tlamatini's
  flow rules, independent log tails, owned agent processes and machine limits* (validator,
  decisions, documents, log tails, job ownership, admission, and a pill against a stand-in
  Ollama server). Remote-Controller checks: 318/318.
- The real window, in visible runs with the agents of `C:\Tlamatini`: an agentic flow
  completed; an endless flow ran until stopped; flows ran concurrently; a pill asked for
  input and took the Yes branch of a decision; a pill whose Ollama was not running failed
  with that reason; **Keep running**, reopening and **Stop and close** behaved as
  described, with the run ended before the window closed, no agent process left behind
  and `run.json` reading `Stopped`.
- A publish with the release settings contains `Tlachihuani.FlowPills.dll` and
  `flowpills\flowpills_compile.py`.

Not yet verified: a pill answered by a real model, Terminater steps, 256 real flows at
once (the limit and admission rules were checked, not that load), and an installed MSI.
