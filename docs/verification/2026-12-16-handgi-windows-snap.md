# HandGI claw and Windows snapping · 16 December 2026

Ángela noticed that dragging a window with the mouse to the top of the screen shows Windows'
snap layouts and maximizes the window there, and that a corner snaps it into a quarter, while the
claw moved windows without any of this. She asked that the claw do what the mouse does. This work
comes after [Tlachihuani 1.7.1](../releases/v1.7.1.md) and is released in [Tlachihuani 1.8.0](../releases/v1.8.0.md).

## Why the claw did not snap

The claw moved the window itself, with `SetWindowPos`. Windows shows its snap layouts and
outlines, and snaps a window, only inside its own move loop: the loop that starts when the left
mouse button goes down on a title bar and the pointer moves. A window placed with `SetWindowPos`
never enters that loop, so Windows never offered to snap it.

## What changed

- **The claw drags the way the mouse does** (`WindowsDrag`). When the claw closes, HandGI looks near
  the top of the window for a point that Windows itself calls its title bar, puts the pointer there
  and presses the left mouse button (the right one when the buttons are swapped for the left hand).
  The hand then moves the pointer and Windows moves the window. `CameraReach` maps the camera's
  usable edges to the screen's full edges for the pointer, so the hand can bring it to the very top,
  corners and sides, where Windows snaps. Opening the claw releases the button where the hand last
  held the window; after Windows has finished, the pointer goes back where it was.
- **Only a title bar is ever pressed.** A point counts only if the window the press would reach
  answers `WM_NCHITTEST` with `HTCAPTION`: the window itself, or the drag bar an app lays over its own
  title bar (Windows Terminal does this). A child window that lets the press through
  (`HTTRANSPARENT`) passes the question to its parent only when no other child window lies under it.
  Another app's window over the point, a button, a tab or a link is never pressed.
- **HandGI moves the window itself, as before and without snapping,** when it finds no such point
  within 250 ms, when a mouse button is already held, when ClickLock or Snap windows is off in the
  Windows settings, for windows of HandGI's own thread (Windows' drag would stop that thread), and
  when Windows has not started its drag 1.5 s after the pointer moved. The log line of the grab
  ends with *Moved without Windows snapping:* and the reason.
- **The mouse always wins.** If the pointer is more than 3 pixels from where HandGI put it, the grab
  ends there: the window stays where the mouse leaves it and the pointer is not taken back. Windows
  ending its drag (Esc, or a click) also ends the grab. A button HandGI pressed is always released:
  when the grab ends, when the mouse takes over and when HandGI exits.

Two things learned on the way, both measured on this computer (one 2560 × 1600 screen at 150 %):

- Windows already translates the point of `WM_NCHITTEST` for an older program, one that Windows
  scales itself, when a per-monitor aware thread asks. Translating it a second time asked about the
  wrong place: the physical point answered `HTCAPTION` (2), the translated one `HTNOWHERE` (0). The
  first run of the new check failed exactly there; the point is now asked as it is.
- Windows Terminal's title bar is a child window of class `DRAG_BAR_WINDOW_CLASS` that answers
  `HTCAPTION` itself; its top-level window answers `HTCAPTION` too.

## Checks

`Tlachihuani.HandGI.Checks.exe --windows-snap-drag <output>`, which
[HandGIGestureSequences.ps1](../../tests/desktop/HandGIGestureSequences.ps1) also runs, uses an owned
window on its own thread and moves the real pointer and left button, only on that window and with
the camera off. With `TLACHIHUANI_CHECKS_PHOTOS`, `_PYTHON` and `_SHOTER` set, Tlamatini's Shoter
agent photographs the whole desktop while the window is held at each place and after it is let go.

Second run, 16 December 2026, 08:23–08:24, every check passed:

| Check | Result |
|---|---|
| Follow | The window moved exactly as the pointer (within 2 px), Windows' move loop was running, and the lock shape stayed on the window's corner |
| Top | The pointer reached the top of the screen; the photo shows Windows' snap layouts and the full-screen preview; on release the window was maximized |
| Corner | The pointer reached the top-left corner; the photo shows the quarter outline; the window ended in the top-left quarter of the working area (within 12 px) |
| Edge | The pointer reached the right edge; the photo shows the half outline; the window ended in the right half of the working area |
| Afterwards | Each time the pointer went back where it was and no mouse button was left down |
| Mouse takes over | Moving the pointer during a grab ended it (*Window placed — the mouse moved*), the window stayed, and the pointer stayed with the mouse |
| No title bar | A window without a title bar was moved by HandGI itself; the pointer never moved |
| HandGI's own thread | A window on HandGI's own thread was moved by HandGI itself; the pointer never moved |

In the same runs `--gesture-window-regressions` and `--claw-grab-regressions` passed: grabs of the
checks' own windows keep the earlier movement, which these checks cover. The first run, at 08:18,
stopped at its first grab with *the window has no free title bar that Windows lets HandGI press*:
the double translation above. During that first run every window on the desktop was minimized at
some point; nothing in these checks minimizes windows, and the second run did not do it.

The photos are kept locally in `artifacts\verification\windows-snap-20261216-082339\photos`.

## Not tried yet

- A real hand with the camera: the installed HandGI is still the earlier build.
- Two screens, swapped mouse buttons and ClickLock.
- Dragging real applications: Windows Terminal's title bar was probed, not dragged; Chrome,
  Explorer, Office and Store apps have not been tried.
