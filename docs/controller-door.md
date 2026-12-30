# The door for Tlachihuani-Controller

Tlamatini's agent **Tlachihuani-Controller** explains and controls Tlachihuani. It talks to one program, `Tlachihuani.Control.exe --api`, which this document calls **the door**. The approved design is `docs/tlachihuani-controller-design.md` in the Tlamatini checkout.

The door came with 1.15.0. With 1.14.2 or earlier the agent uses its own guides, `Tlachihuani.Control.exe`, the services and the files that Tlachihuani writes, and says which requests need a newer Tlachihuani.

## One request, one answer

The caller writes one JSON line of at most 64 KB and closes its end. The door writes one JSON line and ends.

```json
{"api":1,"request_id":"0123456789abcdef","ability":"handgi.sign.set","args":{"sign":"Closed fist","action":"Page Down"},"origin":"chat","language":"en","check_only":false}
```

```json
{"api":1,"request_id":"0123456789abcdef","ok":true,"changed":true,"result":{"message":"Closed fist: Page Down (Av Pág) · on.","state":"on"},"tlachihuani":"1.15.0","catalog":"f601e36a"}
```

| Field | Meaning |
| --- | --- |
| `origin` | `chat`, `phone`, `flow` or `flow_pills`: where the person asked |
| `language` | `en` or `es`: the language of the guides and of the permission window |
| `check_only` | Checks the request and changes nothing |
| `changed` | Something is different now. It is read back after the change |
| `catalog` | Fingerprint of the ability list. The agent reads the list again when it changes |

| Error | Exit code | Meaning |
| --- | --- | --- |
| `invalid_request` | 2 | The line cannot be read, or it is too large |
| `not_installed` | 3 | That part of Tlachihuani is not installed |
| `refused`, `denied`, `person_needed` | 4 | Not allowed, the person said no, or only the person can do it |
| `busy` | 5 | A window is waiting for the person. Nothing was changed |
| `timeout` | 6 | It did not finish in time |
| `not_running`, `failed` | 8 | The program is closed, or it failed |

`describe` returns what this version can do: `about`, `abilities` and `lists`, page by page.

## Who does the work

| Requests | Program | Code |
| --- | --- | --- |
| `describe`, `guide.read` | The door itself | [Door.cs](../src/Tlachihuani.Client/Door.cs) |
| `handgi.*` | HandGI | [HandGIAbilities.cs](../src/Tlachihuani.HandGI/HandGIAbilities.cs) |
| `flows.*` | Flow Pills | [FlowPillsAbilities.cs](../src/Tlachihuani.Tray/FlowPillsAbilities.cs) |
| `xt.*`, `services.*`, `phone.*`, `flows.close`, `flows.restart` | XT | [TrayAbilities.cs](../src/Tlachihuani.Tray/TrayAbilities.cs) |

Each program listens on a pipe of the signed-in user, named after its process record. The door checks that the process on the other side is that program. [AbilityDesk.cs](../src/Tlachihuani.Windows/AbilityDesk.cs) does one request at a time, on the window's thread, and shows the permission window.

Reading never starts anything. `flows.run` opens Flow Pills. `xt.open`, `services.*`, `flows.close` and `flows.restart` open XT without its panel. The door never starts HandGI, because that turns the camera on.

## Permission

| Letter | Meaning |
| --- | --- |
| R | Reads |
| C | Changes something that is easy to undo |
| A | Asks first. In the chat, Tlamatini asks while Ask Execs is on. For a flow, XT, HandGI or Flow Pills asks in its own window |
| X | Cannot be undone. Tlachihuani's own window always asks. It is refused from the phone |
| U | Only the person can do it. The door refuses and says where |

An ability with an unknown letter counts as **A**. These rules do not change:

- The door takes no command, program to run or process number. The one path to a program, Flow Pills' own `python` setting, is always asked in the window.
- A computer key never goes through the door. No answer contains a key or a complete email address.
- The agent never gives itself access, and never cuts the phone connection it is being used from.
- A new or changed gesture is saved switched off. The person practices it and then asks to switch it on.
- While a gesture, a sign or a connection is being edited in a window, changes are refused with `busy`.
- A permission question that the caller stops waiting for closes by itself, and nothing is done.

## When Tlachihuani gets something new

[abilities.json](../src/Tlachihuani.Windows/abilities.json) is the master list of abilities, signs, actions, settings and limits. The guides are in [guides](../src/Tlachihuani.Client/guides), in English and Spanish, with at most 6 KB each. They keep the button names exactly as Tlachihuani shows them.

1. Add the sign, action, setting, request or page to the program.
2. Add it to `abilities.json` with its description, protection and example. Letters A and X also need the question in both languages.
3. Mention a new sign or page in a guide, in both languages.
4. Run the catalog check. It compares the list with what HandGI, XT and Remote-Controller really have, and it fails while anything is missing.

```powershell
.\tests\Tlachihuani.Checks\bin\Debug\net10.0-windows\Tlachihuani.Checks.exe --controller-catalog .\src\Tlachihuani.HandGI\bin\Debug\net10.0-windows10.0.19041.0\Tlachihuani.HandGI.exe
```

Tlamatini needs no change: the agent reads the list and the guides from the installed Tlachihuani. Tlamatini carries a copy of both for older versions. Refresh that copy when you update the agent.

## Checks

`Tlachihuani.Checks` renamed to `Tlachihuani.Control.exe` in a separate folder is the door of an invented later version. It has one more ability, `handgi.lamp.colour`, which proves that the agent finds and uses what it has never seen.

Use a separate `TLACHIHUANI_USER_DIR`, and name development builds with `TLACHIHUANI_CONTROL_EXE`, `TLACHIHUANI_HANDGI_EXE` and `TLACHIHUANI_TRAY_EXE`. Start HandGI with `--camera-off`.

**`services.*` always reaches the installed Windows services.** They have no test copy, and a separate user folder does not isolate them. Never send those requests in an automated check.

The dated results are in the [verification record](verification/2026-12-29-controller-door.md).
