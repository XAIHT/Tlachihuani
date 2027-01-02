# xaiht.org link, remote prompts and Tlachihuani.log

Latest version: **[1.15.1](releases/v1.15.1.md)**. Requested by Angela López Mendoza
on 19 November 2026.

A signed-in user of **xaiht.org** opens **Tlamatini-RC**, selects her computer
and an explicitly approved Tlamatini account, then sends a prompt. XT relays
typed JSON commands to Remote-Controller, which dispatches them to that account's
existing local chat engine. Answers, execution approval requests and cancellation
travel back through the same outgoing HTTPS connection.

Diagnostic messages remain a separate, inert log-only feature. A diagnostic
message marked `type: "command"` is never treated as an executable prompt.
This source change requires an updated website, XT and Remote-Controller binary;
editing source alone does not upgrade already running installations.

**Exit Tray… → Hide XT and keep running** preserves this HTTPS relay and the local
launch broker, even with the icon hidden. Either XT shortcut restores it.
**End everything and exit** stops the relay, Remote-Controller and the other Tlachihuani
components; phone requests then cannot reach this computer until they are started again.

## Ask Execs: protected actions, not every tool

The source label is **Ask before protected actions**; the earlier deployed page
may still say **Ask before executing tools**. Both send the same boolean option.
With Multi-Turn enabled, Tlamatini applies its existing selective gate. Monitor
Netstat and direct Netstat do not require approval. Desktop/hardware and messaging
also retain their deliberate exceptions; do not promise a dialog for every action.

An actual installed English-account phone request using Executer displayed its
approval dialog. Angela stopped testing before a denial/no-execution or cancellation
result was established. The Netstat request carried Ask Execs true and registered
the broker; it was an exemption, not a dropped option. The corrected label passed
focused source checks and its cloud candidate built, but it was not deployed.
See [the evidence boundary](verification/2026-11-23-hosted-prompts.md).

XT does not log prompt/answer bodies; the website stores those bodies and local
Tlamatini retains its normal history/logs. HTTPS is not end-to-end/PQ encryption.

## How xaiht.org reaches the computer

The website link adds no inbound listener. XT uses outgoing HTTPS.

1. On startup or reconnection, XT sends `GET https://xaiht.org/api/rc/poll?wait=0`
   with its computer key to check the connection immediately.
2. While online, XT asks again with `wait=25`. The website can answer as soon
   as messages arrive or return an empty response after up to 25 seconds.
3. XT submits new diagnostic messages to its logger and sends the message IDs to
   `POST https://xaiht.org/api/rc/ack`. **Written to Tlachihuani.log** confirms
   XT's receipt. XT does not wait for a successful disk write before acknowledging.

For real prompts, XT advertises `X-Tlachihuani-Command-Protocol: 1` and the poll
response additionally contains `commands`. Older XT versions continue receiving
diagnostic messages only. Each command delivery has a nonce and a 60-second
lease. XT posts ordered snapshots to `/api/rc/result` while Remote-Controller
processes the prompt. The website follows those snapshots until completion.

The network must allow outgoing HTTPS to xaiht.org, including long polls,
authorization headers and POST requests. A proxy can interrupt these even when
ordinary browsing works. The link needs no separate tunnel or port forwarding.

**Online** on the page means XT is asking right now, or asked within the last 40
seconds. When XT exits, the computer loses its connection or Windows sleeps, the
page shows **Offline** within about 40 to 65 seconds. XT's first request after it
starts or reconnects answers at once, so XT and the page show Online together.

## Connect a computer

Signed-in people can choose **Guide me** on xaiht.org, or open
[xaiht.org/guide](https://xaiht.org/guide). It shows the steps below one picture at a time,
in English or Spanish, and moves on by itself when the computer connects. The administrator
still approves each Google account first.

1. Sign in at xaiht.org with the Google account approved by the website
   administrator. Approval is specific to that verified Google identity; knowing
   another person's email address does not grant access. Open **Tlamatini-RC**,
   type a name under **Add a computer** and choose
   **Create key**. The key starts with `xrc_` and is shown only once.
2. In XT choose **Show panel → Services… → xaiht.org → Connect…**. Leave the
   website as `https://xaiht.org`, paste the key and choose **Connect**.
3. The xaiht.org tab shows **Online** with the computer's name, and the page
   shows the computer online with its Windows name, XT version and address.

Each person creates their own computer entry and key while signed in to their
own Google account. Do not distribute Angela's key or reuse one person's key
on somebody else's machine. No shared account or shared computer list is needed.
The key is a saved computer credential, not a code requested again on every page
refresh. Google sign-in remains on the website; XT never asks for the Google password.

With the matching website update, **Accounts…** shows the connected Google email
and its immutable website user number. Check that identity before granting any
local account. Older website responses without profile fields still show the
immutable user number; email is a display aid and never replaces identity checks.

### Several people on one PC

Since 1.14.1, XT keeps up to eight xaiht.org accounts connected at the same time. Each
person creates a key while signed in to their own Google account, and the keys are added
one after another with **Connect…**. For example, a computer can use one account and a
phone another. Each card shows the connection state, **Accounts…** and **Disconnect**.
XT uses the email when available and can fall back to a name, website user number
or the last characters of the key.

Once XT identifies two keys for the same website and user, it keeps the newer
connection. Adding a key also drops permanently refused keys once local revocation
is complete. Keys awaiting website approval stay. If all eight slots are still
occupied, disconnect one before adding a different key. XT can read the single key
saved by an earlier version. Each connection has its own
permissions, prompts and answers. In 1.14.0 and earlier, XT remembered one key, so
connecting a second account disconnected the first.

**Disconnect** on an account's card stops asking for that account and deletes its saved
key. Use **Remove** on the page to make a key stop working at once, for example for a lost
computer. A new key needs a new **Connect…**.
Removing the website computer or disconnecting its transport does not undo work
already dispatched to Tlamatini. Use **Cancel** while still connected, or revoke
the local account grant in **Accounts…** to withdraw that grant's authority.

## Allow an account and send a real prompt

1. Start **Remote-Controller** in XT. Start the intended Tlamatini edition and
   sign in to the account you want to use, such as **angela**.
2. In Tlamatini open **Panels → Tlachihuani · Remote-Controller** and enable
   that account using its existing account-consent screen.
3. In **XT → Show panel → Services… → xaiht.org → Accounts…** (enabled once the
   tab shows **Online**), check that exact account and
   choose **Save account access**. English and Spanish accounts have separate
   immutable bindings, even when their display names match. XT checks existing
   approvals when the list opens. You must select new accounts yourself.
   Each connection can allow chat and monitoring for up to 16 accounts.
4. On the phone, refresh the account list, choose the computer and account, then
   send the prompt. The application must remain running and connected.
5. Review any execution request before choosing **Proceed** or **Deny**. A normal
   status update does not dismiss a still-pending request. **Cancel** requests
   cancellation through the existing Tlamatini adapter.

To revoke website access, uncheck the account in **Accounts…** and choose
**Save account access**. This cancels queued work and withdraws authority from
work already running. Disconnecting the website
link stops transport and forgets its key; reconnecting with a different key requires
fresh account approval. Remote launch, remote shutdown, audio and arbitrary shell
commands are not added to this website command interface.

The website administrator can withdraw a person's RC approval separately from
the local account owner. The updated website denies that person's computer poll,
command and result requests. Updated XT recognizes the website's structured
`rc_access_pending` and `rc_access_revoked` responses. For both it stops its
active relay watchers and clears cached account identity and full-answer snapshots.

- **Waiting for approval** (`rc_access_pending`) keeps the key and its local
  account grants. Once the administrator approves the Google account, the same
  key works again; nothing has to be replaced or re-approved in XT.
- **Revoked** (`rc_access_revoked`), and a removed key (**401**), make XT ask
  Remote-Controller to revoke the known connection's local grants. If
  Remote-Controller is stopped, XT shows **Access not accepted** with a request
  to start it, and does not poll xaiht.org again until that revocation succeeds.
  The retry lives in the running XT; after an XT restart the old key is still
  refused by the website, so its remaining local grants cannot be reached
  through xaiht.org. To remove them anyway, use **Disable remote access** on
  that account's Tlamatini **Panels → Tlachihuani · Remote-Controller** page.

The existing adapter authorization check then requests cancellation of running work;
this cannot undo actions that have already completed. After a known connection
is revoked, restore website approval, remove its old computer entry and create
a replacement key, then reconnect XT and explicitly check the local accounts
again before using it remotely. Restoring membership never revives an old
computer key.

A generic proxy/firewall **403** remains a network error and does not erase
local grants. The error body is bounded, and only the two defined JSON error
codes trigger account-policy rejection. The website administrator cannot grant
themselves access to a computer's local Tlamatini accounts through this UI.

## Old connections and accounts

Since 1.14.0, Remote-Controller cleans up permissions and accounts on this PC.

- **Save account access** revokes grants for earlier connections to the same
  website and user. Revoked permissions with unfinished work wait for cleanup.
- Once an hour, Remote-Controller removes eligible revoked permissions and checks
  accounts with no recorded use for at least seven days. It removes a disabled
  account, or an enabled one if another enabled account with the same name
  (ignoring case), edition and Windows user was seen within the last seven days.
  Accounts with unfinished work wait. The clock starts on first observation.
  Heartbeats update `state/last-open.json` at most once an hour per account.
- **Accounts…** lists ready accounts first. **Erase old accounts…** appears if
  at least one account is ready and another is offline without approval for
  this connection when the list loads. Unsaved check marks do not change that
  list. Review every name in the confirmation. Manual erasure skips the seven-day
  wait, but a heartbeat in the last 20 seconds blocks erasure of the selection.

Erasing an account removes its remote permissions across connections, prompts,
answers and schedules from Remote-Controller on this PC. This cannot be undone.
Tlamatini's own chats stay intact. To use the account again, enable it in Tlamatini.
The code is in [OldData.cs](../src/Tlachihuani.RC/OldData.cs).

xaiht.org does the same with computers. When a PC connects with a new key, the website
erases that user's earlier entry with the same Windows computer name, with its messages.
An entry that is connected at that moment stays. The guide lists other old computers and
erases them after one confirmation: revoked, never connected, or not seen for seven days.

## Reliable command and answer delivery

- The executable schema is `xaiht.tlamatini-rc.command/1`; it carries a request
  ID, computer identity, website user, expiry, operation, binding and payload.
  The website allows only typed account, status, conversation, permission,
  cancellation, history, operation lookup and full-response operations.
- The four `conversation.*` requests use a durable idempotency key derived from
  the approved connection and request ID. A retry can retrieve the existing
  operation while its receipt is retained and access remains authorized. A
  changed payload with the same ID is rejected. Expired requests cannot start
  new work. Account, status, operation and content lookups require unexpired requests.
- A local pipe interruption keeps the website delivery alive while XT queries
  the same operation again. A service restart can report `outcome_unknown`; it
  does not replay a prompt whose execution may already have begun.
- Native frames remain bounded at 64 KiB and use UTF-8 without expanding accented
  or non-Latin text into unnecessary escapes. Prompt text must fit both limits,
  16,000 UTF-16 code units and 24,000 bytes for its JSON-encoded UTF-8 string.
- Full answers use the existing account-bound response ticket. XT fetches only
  the registered loopback adapter endpoint, checks authorization again, and returns
  chunks of at most 24 KiB with byte offsets, total length and SHA-256. The client
  verifies the complete JSON, bounded to 8 MiB. For a larger answer XT reports
  `response_too_large`. Read it in Tlamatini on the computer. XT accepts no arbitrary
  URL. It keeps the first answer JSON in memory so regenerated signed file links
  cannot change the hash halfway through delivery. Each connection's cache
  allows four answers totaling up to 32 MiB, expires idle snapshots after two minutes (and
  all snapshots after thirty), and is cleared on disconnect. Every chunk still
  validates the actual signed ticket with Tlamatini and rechecks the native grant;
  missing snapshots require restarting from byte zero rather than mixing content.
- Per connection, XT allows up to eight active cancellation or approval deliveries,
  four account or status lookups and 32 other deliveries. Prompt traffic cannot
  consume the capacity reserved for controls or discovery.
  Cancelling a prompt that has not reached Tlamatini durably cancels its queue
  entry immediately, even if the application has since disconnected.
- A delivery nonce and increasing sequence prevent stale or reordered snapshots
  from replacing a newer answer. Prompt bodies, answers and native RC frame
  contents are excluded from the XT diagnostic log, including trace mode.

## Send a message

The form has the computer, **Deliver to** (Tlachihuani, Tlamatini or
Tlamatini-Spanish), **Type** (text, ping or command; a command is only logged),
**Level** (information, warning or error), an optional **Subject**, how long to
keep the message if the computer is offline (5 minutes to 1 week) and the
**message** itself (up to 4,000 characters). The page shows the JSON before SEND,
built by the same code as the real message:

```json
{
  "schema": "xaiht.tlamatini-rc.message/1",
  "id": 1,
  "sent_at": "2026-11-19T21:47:27.090Z",
  "expires_at": "2026-11-19T22:47:27.090Z",
  "from": { "site": "xaiht.org", "user_id": 1, "name": "Angela López Mendoza" },
  "computer": { "id": 1, "name": "Angela laptop" },
  "target": "tlachihuani",
  "type": "text",
  "level": "warning",
  "subject": "First message",
  "message": "Hola Tlachihuani"
}
```

**Recent messages** follows each one: **Waiting for the computer**, **Delivered,
being written to the log**, **Written to Tlachihuani.log at …** or **Expired
before the computer was online**. A message sent while the computer is offline
waits until XT connects again or the message expires. Without a receipt the site
can offer it again after 60 seconds. Each connection remembers the last 1,000
distinct IDs in memory. Older messages or messages redelivered after a restart
can be logged again.

## Tlachihuani.log and See log

XT normally writes UTF-8 to `%LOCALAPPDATA%\XAIHT\Tlachihuani\Tlachihuani.log`
for the signed-in Windows user. `TLACHIHUANI_USER_DIR` can change the folder.
A diagnostic entry includes local time, level, component, process and thread
numbers, and an optional block indented by four spaces. A short example follows.

```text
2026-11-19 15:47:27.099000 -06:00  INFO   xt  [1234:8]  [xaiht.org] Message #1 received from xaiht.org
    {
      "message": "Hola Tlachihuani"
    }
```

XT formats the payload for reading, including accents and emoji. Logging can
redact sensitive values, filter entries by level or drop them under heavy load.
XT also logs key changes and connection state changes, avoiding a line for
every retry of the same failure. Rotation uses a 256 MiB threshold and keeps
up to 40 numbered backups (`Tlachihuani.1.log`, `Tlachihuani.2.log`, and so on)
in addition to the current file.

**XT → Show panel → Services… → See log** opens the log in XT.
The updated viewer pauses when you
scroll or select text, offers **Older / Newer**, retained-file selection and
cancellable parallel search through all retained logs. **Search all log files**
is enabled by default and can be cleared for a single-file search. The view
returns to new entries only with **Follow live**.
It reads bounded pages rather than accumulating new text while you read slowly.
See [the browsing guide](log-viewer.md) and its source/installed verification
boundary before expecting these controls in an older installed binary.

## Security

- A key is 32 random bytes (`xrc_` + 43 characters). xaiht.org stores only its
  SHA-256 and the last four characters for display.
- XT keeps the keys in `xaiht-link.json` next to the log, each protected with Windows
  DPAPI for the current user, so another Windows account cannot read it.
- XT accepts only an `https://` website (plain `http://` only for this computer,
  for local tests). The key travels only in the `Authorization` header.
- Each xaiht.org user sees and sends only to the computers they added.
- XT treats a **401** poll response as a refused key. For **403**, it recognizes
  only the two account-policy errors above in an `application/json` body of up to
  4,096 bytes. Other **403** replies count as network errors.
- Website access additionally requires the local operator's approval for the
  exact origin, connection key fingerprint, computer ID, website user ID and
  immutable Tlamatini binding. Its dedicated grant cannot establish a local
  browser session or acquire launch, stop or administrative permissions.
- The hosted website is trusted with prompt and answer plaintext. This is
  ordinary authenticated HTTPS, **not end-to-end or post-quantum encryption**.
  The separately designed PQ transport is not claimed by this implementation.
- Redirects are disabled when XT sends its computer key or fetches local answer
  content. No port forwarding or external listener is added to the PC.

## Where the code lives

- **XT** (this repository): [TlachihuaniLog.cs](../src/Tlachihuani.Tray/TlachihuaniLog.cs),
  [LogViewerForm.cs](../src/Tlachihuani.Tray/LogViewerForm.cs),
  [XaihtLinks.cs](../src/Tlachihuani.Tray/XaihtLinks.cs) (the accounts and their saved
  keys), [XaihtLink.cs](../src/Tlachihuani.Tray/XaihtLink.cs) (one connection),
  [XaihtLinkAccess.cs](../src/Tlachihuani.Tray/XaihtLinkAccess.cs)
  (website access rejections), the xaiht.org tab in
  [ServicesLink.cs](../src/Tlachihuani.Tray/ServicesLink.cs) and the Connect
  dialog in [ServiceDialogs.cs](../src/Tlachihuani.Tray/ServiceDialogs.cs). The
  link starts with XT in [TrayContext.cs](../src/Tlachihuani.Tray/TrayContext.cs).
- **Typed command relay and local approval:**
  [XaihtCommands.cs](../src/Tlachihuani.Tray/XaihtCommands.cs),
  [XaihtAccountsForm.cs](../src/Tlachihuani.Tray/XaihtAccountsForm.cs),
  [XaihtNative.cs](../src/Tlachihuani.RC.Server/XaihtNative.cs),
  [XaihtAccess.cs](../src/Tlachihuani.RC/XaihtAccess.cs) and
  [OldData.cs](../src/Tlachihuani.RC/OldData.cs) (cleanup).
- **xaiht.org** (the XAIHT `web-app` repository): `api/rc/` (poll, receipt and
  command routes, keys, storage, access policy), `api/rc-router.ts` (the page's
  operations), `api/rc-command-router.ts` (typed commands),
  `api/rc-access-router.ts` (administrator approval), `contracts/rc.ts` and
  `contracts/rc-command.ts`, `src/pages/TlamatiniRC.tsx`,
  `src/components/RemoteChat.tsx`, `src/pages/Guide.tsx` and `src/lib/tutor.ts` (the
  step-by-step guide), and the `rc_computers`, `rc_messages`,
  `rc_commands`, `rc_access_members`, `rc_computer_access` and
  `rc_access_policy` tables in `db/schema.ts`. The website creates all six
  tables on first use, with the same columns `drizzle-kit push` would, so a
  deploy needs no manual database step.

## Troubleshooting

| XT shows | Meaning and what to do |
|---|---|
| Not connected | No key saved. Use **Connect…**. |
| Connecting… | XT is making its first request. |
| Offline · retrying | The poll failed. XT retries after 2 to 60 seconds. Check **See log** for a timeout, proxy error or unexpected website response. |
| Access not accepted · key | The computer was removed on xaiht.org or the key is wrong. Create a new key and connect again. |
| Access not accepted · waiting for approval | Sign in with the intended Google account and ask the website administrator to approve RC access. The key and local account approvals are kept and work again after approval. |
| Access not accepted · start Remote-Controller | The website revoked this connection and XT is waiting for Remote-Controller to revoke its local grants. Start Remote-Controller (**XT → Remote-Controller… → Start server**, or **Show panel → Services… → Runtime → Remote-Controller → Start**); XT then continues. |
| Access not accepted · revoked | Account access or this computer's authorization was revoked. After account approval is restored, replace the computer entry/key, reconnect XT and approve the intended local accounts again. |
| The saved xaiht.org keys could not be read | This Windows user cannot read the saved keys. Connect again. |

## Limits

- The [checks with several accounts](verification/2026-12-28-several-accounts.md) used a local
  copy of the website and a simulated Remote-Controller. Two real Google accounts and a
  physical phone still need a try with an installed XT.
- The [28 December checks](verification/2026-12-28-rc-old-data.md) used isolated data and a
  simulated computer. Those checks did not exercise cleanup in an installed 1.14.0.
- XT must be running in the user's Windows session. A sleeping or switched-off
  computer is offline; nothing here wakes it.
- Diagnostic messages are logged only. Real prompts use the separate approved
  command channel and require both Remote-Controller and Tlamatini to be running.
- The [19 November diagnostic checks](verification/2026-11-19-xaiht-link.md) used a local page and memory store. The [23 November record](verification/2026-11-23-hosted-prompts.md) covers isolated MySQL tests, the production website rollout and a physical phone sending a prompt to an installed English account. The phone showed the Executer approval. Real denial and cancellation remained unverified in that run.
