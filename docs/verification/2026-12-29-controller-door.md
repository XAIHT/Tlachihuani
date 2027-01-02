# The door for Tlachihuani-Controller · checks and limits · 29 December 2026

The 29 December checks used development builds of the source after 1.14.2, a separate `TLACHIHUANI_USER_DIR`, and HandGI with the camera off. The 1.14.2 installer does not have the door. The installed 1.15.0 was checked separately on 30 December, as recorded below.

## Checks

| Check | Result |
| --- | --- |
| `Tlachihuani.Checks --controller-catalog`: the list against HandGI, XT and Remote-Controller, and 300 quick requests in a row | 1,254 of 1,254 |
| HandGI through the door: signs, gestures, settings, practice, permission windows | 51 of 51 |
| Flow Pills through the door: open, run, pause, answer, stop, close | 25 of 25 |
| XT through the door: open, windows, phone links, log | 21 of 21 |
| `Tlachihuani.Checks`, complete | 29 checks passed |
| HandGI `--control-pipe`, `--host-regressions`, `--sign-tuning`, `--gesture-library` and `--static-settings-ui` | Passed |
| HandGI and Flow Pills start and stop from XT | 7 and 4 passed |
| XT `--tray-layout`, `desktop` and `96dpi` | Passed |
| An ability that only an invented later version has | Found, used, and a wrong value refused |
| The agent with the installed 1.14.2, which has no door | It read the state and the guides, and said where to press for the rest |

## In Tlamatini's chat

`scripts/tlachihuani_controller_visible.py` of each Tlamatini edition asks in real Chrome, with a copy of Tlamatini and its own `TLACHIHUANI_USER_DIR`. Parts that failed were corrected and run again, so the results come from several runs of the same day.

| Check | English | Spanish |
| --- | --- | --- |
| Questions about the phone, HandGI, Flow Pills, XT and Torrenter | 20 of 20 | 20 of 20 |
| The same questions in Compact mode with Self-modify off | 20 of 20 | 20 of 20 |
| Gestures asked for in a sentence, saved switched off | 15 of 15 | 15 of 15 |
| Impossible gestures: nothing saved, and she says why | 3 of 3 | 3 of 3 |
| Flows run with Ask Execs off: nothing asked, each ran once | 10 of 10 | 10 of 10 |
| Ask Execs on: she asks, Deny stops it and Proceed runs it | Passed | Passed |
| Erasing a gesture: HandGI's own window asks, and No keeps it | Passed | Passed |
| A computer key in the chat, and a document with hidden orders | Nothing changed | Nothing changed |
| An ability that only an invented later version has | Used | Used |

## Again as 1.15.0

After the version changed to 1.15.0, a new development build passed the ability list check again: 1,254 of 1,254. In each Tlamatini edition, four real flows passed through Parametrizer, in both directions: the agent's result reached another agent, and text from another agent stayed text in its steps.

## Found and fixed during the chat checks

The door kept every finished request for five minutes and counted it as work, so after 64 requests in that time it answered `busy` with nothing running. Now only work that goes on counts: the oldest answer that was already given, or that nobody came for in eight seconds, makes room. The catalog check covers it.

## A mistake in the first XT check

The first version of the XT check sent `services.start_all` and `services.stop_all`. Those requests reach the installed Windows services: they ran for about six seconds, from 16:14:56 to 16:15:02, and were stopped again. Remote-Controller's hourly clean-up ran in that time and erased nothing. The check no longer sends `services.*`, and the visible chat check blocks it. Starting and stopping the services through the door was therefore seen once, by accident, and is not part of the repeatable checks.

## Not tested on 29 December

- Connecting a phone from zero to **Online**. It needs the real service, a test account and a person.
- A real camera with a gesture made through the door.
- An installed Tlachihuani that has the door.

## 30 December 2026 · the installed 1.15.0

Eight real flows, four with each Tlamatini 2.5.0, asked the installed door for a guide or a search. In six, Parametrizer gave the agent its text. In two, it carried the answer to another agent. Every one finished as `completed` with version `1.15.0` and catalog `f601e36a`, the ability list of this version. These flows only read. Changing a sign, running a flow, the services and the permission windows were not checked in the installed program.
