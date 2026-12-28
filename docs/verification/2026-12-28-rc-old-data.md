# Old connections and accounts · 28 December 2026

The checks for [Tlachihuani 1.14.0](../releases/v1.14.0.md) ran in visible foreground windows on isolated data. No check read or changed the accounts of an installed Remote-Controller.

## What was wrong

Remote-Controller kept every account and permission it had ever approved. Reinstalling Tlamatini creates a new account with the same name, so the lists filled with entries that could no longer answer. On the development PC it held 12 enabled accounts, nine of them named the same, with one in use. The website also kept the earlier entry of a PC that had connected again with a new key.

## What changed

| Source | Change |
|---|---|
| [OldData.cs](../../src/Tlachihuani.RC/OldData.cs) | Decides what is old, erases it with everything it owned and remembers the day each account was last open in `state/last-open.json`. `state.json` keeps its format. |
| [RcService.cs](../../src/Tlachihuani.RC.Server/RcService.cs) | Runs the cleanup when the service starts and once an hour. A failure is logged and waits for the next hour. |
| [RcRuntime.cs](../../src/Tlachihuani.RC.Server/RcRuntime.cs) | Records each heartbeat and adds the native operation `erase-accounts`, which refuses an account that is open. |
| [XaihtAccess.cs](../../src/Tlachihuani.RC/XaihtAccess.cs) | Saving accounts for a new computer key erases the permissions of the same PC's earlier connection. |
| [XaihtAccountsForm.cs](../../src/Tlachihuani.Tray/XaihtAccountsForm.cs) | Lists the ready account first and adds **Erase old accounts…** with a confirmation. |

## Remote-Controller

`Tlachihuani.RC.Checks` passed **330 of 330** cases on the Release build stamped 1.14.0. The dependency lock files were restored in locked mode first. A simulated clock covers the seven days. Cases 318 to 328 are new:

| Case | What it proves |
|---|---|
| 318 | A replaced account is erased with everything it owned. |
| 319 | Nothing is erased the first time it is seen. |
| 320 | An account with another name, edition or Windows user is kept. |
| 321 | Nothing is erased while no account is in use. |
| 322 | Short uses count and survive a restart. |
| 323 | An account with unfinished work waits. |
| 324 | A disabled account is erased after a week. |
| 325 | Revoked permissions are erased and stay refused. |
| 326 | An unreadable day file only starts the days again. |
| 327 | Only the owner erases an account by hand. |
| 328 | A new key erases this PC's earlier connection only. |

## Accounts window

`Tlachihuani.Checks --xaiht-accounts-dialog` opened the real window with fixture accounts on a visible desktop and passed all 15 checks. The ready account came first. The question showed the closed account first, without scrolling, and said that erasing cannot be undone. Nothing was erased before the answer, and then only the closed account was.

## Website guide

The matching website change is commit `9e194ca` of the XAIHT `web-app` repository, published on 28 December 2026. A headed Chrome walked the whole guide against a local copy of the website with a simulated PC and passed all 70 checks, at computer and phone sizes and in English and Spanish. It covers the erased earlier connection and the confirmation for other old computers. The website's own suite passed 436 tests and skipped 13. After publication, the public pages answered with the new version, and a visitor who is not signed in was sent to the sign-in page.

## Limits

- The cleanup has not run in an installed 1.14.0 or on real accumulated data.
- The website recognizes a PC by its Windows computer name. Two PCs with the same name under one Google account count as the same PC, unless the earlier one is connected at that moment.
- The guide has not been tried with a real Google sign-in, the installed XT or a physical phone.
- The full desktop suite of `Tlachihuani.Checks` and an installation were not part of these checks.
