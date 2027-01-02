# The door for Tlachihuani-Controller

Tlamatini's agent **Tlachihuani-Controller** explains and controls Tlachihuani. It can send requests to `Tlachihuani.Control.exe --api`, called **the door** here. The 1.15.1 catalog lists 69 abilities. It marks 38 as `door: true` and 31 as `door: false` for handling through other paths. Check that flag before constructing a door request. The approved design is `docs/tlachihuani-controller-design.md` in the Tlamatini checkout.

The door came with 1.15.0. With 1.14.2 or earlier the agent uses its own guides, `Tlachihuani.Control.exe`, the services and the files that Tlachihuani writes, and says which requests need a newer Tlachihuani.

## One request, one answer

Send one UTF-8 JSON object of at most 65,536 bytes, followed by a newline or end of input. The door writes one JSON line and exits. Use `api` 1, an `args` object when arguments are needed, and a fresh `request_id` of 8 to 64 hexadecimal digits for each new operation. A receiver can return the stored answer for a repeated ID, even if the arguments have changed.

This example **changes a saved sign**. The sample reply assumes that HandGI is running, hand control is on and no enabled sequence reserves **Closed fist**. With the packaged library the fist is reserved. A saved change can return `state: locked` with a `next_step` explaining which sequence uses it. A paused controller can also return a `next_step`.

```json
{"api":1,"request_id":"0123456789abcdef","ability":"handgi.sign.set","args":{"sign":"Closed fist","action":"Page Down"},"origin":"chat","language":"en","check_only":false}
```

```json
{"api":1,"request_id":"0123456789abcdef","ok":true,"changed":true,"result":{"message":"Closed fist: Page Down (Av Pág) · on.","state":"on"},"tlachihuani":"1.15.1","catalog":"f601e36a"}
```

| Field | Meaning |
| --- | --- |
| `origin` | `chat`, `phone`, `flow` or `flow_pills`: where the person asked |
| `language` | `en` or `es`: the language of the guides and of the permission window |
| `check_only` | Asks the receiver to prepare the request without prompting or performing the action. `flows.run` can still open Flow Pills |
| `changed` | The handler reports a change. Query the state separately when you need confirmation |
| `catalog` | Fingerprint of the ability list. The agent reads the list again when it changes |

| Error | Exit code | Meaning |
| --- | --- | --- |
| `invalid_request` | 2 | The line cannot be read, or it is too large |
| `not_installed` | 3 | That part of Tlachihuani is not installed |
| `refused`, `denied`, `person_needed` | 4 | Not allowed, the person said no, or only the person can do it |
| `busy` | 5 | The receiver is busy, for example during editing, another approval or shutdown |
| `timeout` | 6 | It did not finish in time |
| `not_running`, `failed` | 8 | The program is closed, or it failed |

`describe` takes `args.part`. The default `about` returns the ability count and whether XT, HandGI and Flow Pills are running. `abilities` returns up to 40 entries per page. Start at `page` 0 and follow `next_page` while present. `lists` returns one object with the signs, actions and settings. It includes taught signs when a running HandGI supplies them.

## Who does the work

| Requests | Program | Code |
| --- | --- | --- |
| `describe`, `guide.read` | The door itself | [Door.cs](../src/Tlachihuani.Client/Door.cs) |
| `handgi.*` | HandGI | [HandGIAbilities.cs](../src/Tlachihuani.HandGI/HandGIAbilities.cs) |
| `flows.*` except `flows.close` and `flows.restart` | Flow Pills | [FlowPillsAbilities.cs](../src/Tlachihuani.Tray/FlowPillsAbilities.cs) |
| `xt.*`, `services.*`, `phone.*`, `flows.close`, `flows.restart` | XT | [TrayAbilities.cs](../src/Tlachihuani.Tray/TrayAbilities.cs) |

These routes cover implemented handlers. XT also handles `services.stop`, `services.restart`, `flows.close` and `flows.restart` internally even though those entries are marked `door: false`. `services.start` has no individual start handler in XT's door interface.

Each receiving program listens on a pipe of the signed-in user, named after its process record. The door checks that the process on the other side is that program. [AbilityDesk.cs](../src/Tlachihuani.Windows/AbilityDesk.cs) dispatches work to the window's thread. Asynchronous work can overlap, but only one permission question can be open at a time.

Read requests do not launch the receiving programs. `flows.run` can open Flow Pills even with `check_only`. Requests sent to the Flow Pills process itself otherwise need that process running. The door can launch XT for changes, except for `phone.*` and `check_only` requests. Direct `handgi.*` requests need a running HandGI. **`services.start_all` asks XT to start HandGI along with the other components and can turn on the camera.**

## Permission

| Letter | Meaning |
| --- | --- |
| R | Reads |
| C | Changes something that is easy to undo |
| A | Asks first. In the chat, Tlamatini asks while Ask Execs is on. For a flow, XT, HandGI or Flow Pills asks in its own window |
| X | Cannot be undone. Tlachihuani's own window always asks. It is refused from the phone |
| U | Only the person can do it. The door refuses and says where |

An ability with an unknown letter counts as **A**. These rules do not change:

- The door accepts no shell command or process number. Changes to either Flow Pills path override (`python` or `agents_root`) require confirmation in its window.
- Enter computer keys in XT. The phone connection list masks email addresses. Treat other output such as paths and flow logs as potentially private.
- The agent never gives itself access, and never cuts the phone connection it is being used from.
- Saving a gesture definition, importing, duplicating or adding a preset leaves the resulting gesture off. Renaming or adjusting timing can preserve its current state. Assigning a nonempty action to a static sign can enable that sign immediately.
- While a gesture, a sign or a connection is being edited in a window, changes are refused with `busy`.
- An unanswered permission question closes after about eight seconds without polling. Losing contact does not cancel work already underway.

## When Tlachihuani gets something new

[abilities.json](../src/Tlachihuani.Windows/abilities.json) is the master list of abilities, signs, actions, settings and limits. The guides are in [guides](../src/Tlachihuani.Client/guides), in English and Spanish, with at most 6 KB each. They keep the button names exactly as Tlachihuani shows them.

1. Add the sign, action, setting, request or page to the program.
2. Add it to `abilities.json` with its description, protection and example. Letters A and X also need the question in both languages.
3. Mention a new sign or page in a guide, in both languages.
4. Run the catalog check. It checks the ability metadata and handlers, selected native request mappings, HandGI's exported lists, guide sizes and mentions of signs, conditions and XT pages in both languages. Review the wording and examples separately.

```powershell
.\tests\Tlachihuani.Checks\bin\Debug\net10.0-windows\Tlachihuani.Checks.exe --controller-catalog .\src\Tlachihuani.HandGI\bin\Debug\net10.0-windows10.0.19041.0\Tlachihuani.HandGI.exe
```

The agent reads the installed list and guides. Refresh Tlamatini's fallback copy when you update the agent, and review any new agent-side operations separately.

## Checks

`Tlachihuani.Checks` renamed to `Tlachihuani.Control.exe` in a separate folder is the door of an invented later version. It has one more ability, `handgi.lamp.colour`, which proves that the agent finds and uses what it has never seen.

Use a separate `TLACHIHUANI_USER_DIR`, and name development builds with `TLACHIHUANI_CONTROL_EXE`, `TLACHIHUANI_HANDGI_EXE` and `TLACHIHUANI_TRAY_EXE`. Start HandGI with `--camera-off`.

**Treat every `services.*` request as a live service operation.** A separate user folder does not isolate the installed Windows services. Never send those requests in an automated check.

The dated results are in the [verification record](verification/2026-12-29-controller-door.md).
