# Several xaiht.org accounts at once · 28 December 2026

These checks cover the change released in [Tlachihuani 1.14.1](../releases/v1.14.1.md). They ran before the version number changed, in visible foreground windows with isolated data, and did not touch the installed XT or its saved key.

## What was wrong

A computer was connected with one Google account. When a phone was connected with a different account, the computer went offline. The XT log shows the first key saved and connected at 11:48 and the second key saved at 11:55, on the same PC. `xaiht-link.json` had room for one key, so the second replaced the first and XT stopped asking for the first account's messages. The website and Remote-Controller already kept the two people apart.

## What changed

| Source | Change |
|---|---|
| [XaihtLinks.cs](../../src/Tlachihuani.Tray/XaihtLinks.cs) | Saves up to eight keys and keeps one independent connection for each. A newer key replaces only the earlier key of the same website user. |
| [XaihtLink.cs](../../src/Tlachihuani.Tray/XaihtLink.cs) | Serves one key and reports whose it is. |
| [ServicesLink.cs](../../src/Tlachihuani.Tray/ServicesLink.cs) | Shows a card for each account with its own state, **Accounts…** and **Disconnect**. |

## Automatic checks

`Tlachihuani.Checks --xaiht-links-checks` passed 24 checks with a simulated website and the real key file. They cover the first request staying open while a second account connects, a newer key of the same person, a refused key, starting XT again, disconnecting one account, a damaged file, the limit of eight and the file format 1.14.0 reads. `--xaiht-access-checks` passed. `--tray-layout` passed at the desktop's scale and at 96 DPI.

The source stamped 1.14.1 then built without warnings. The full `Tlachihuani.Checks` suite passed all 29 groups, Remote-Controller passed 330 of 330 checks and the accounts window passed.

## Two people at the same time

[xaiht_two_accounts.py](../../tests/integration/xaiht_two_accounts.py) ran the real website pages and routes from a local copy, two headed Chrome windows and XT's real window. All checks passed:

- Alice connected on the computer, then Bob in a phone-sized browser with a different account.
- Both stayed online on their pages and in XT for 70 seconds. The website needs up to 65 to show a lost computer.
- Each sent a prompt and received only their own answer. Alice's still worked after Bob connected.
- A newer key of Bob replaced only his earlier one, on the PC and on the website.
- Disconnecting Bob left Alice connected and answering.

Two earlier runs stopped after the same 70 seconds. One found that the **Disconnect this account?** text did not fit, which was shortened. The other was a file collision in the test program.

## Limits

- Google sign-in, Remote-Controller and Tlamatini were simulated. Two real Google accounts, an installed XT and a physical phone still need a try.
