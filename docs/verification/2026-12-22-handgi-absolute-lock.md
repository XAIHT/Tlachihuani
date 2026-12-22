# HandGI · Window placement and resize verification · 22 December 2026

These checks exercised the working tree on Windows with the camera off. They used isolated settings, temporary test windows and the seven gesture definitions in `config/HandGI.ReleaseSettings.json`. They did not exercise an installed service or change a running user's profile.

## Video through the recognizer and a real window

The visible replay decoded a 1,920 × 1,080 recording into 1,110 BGRA frames and scheduled them against their original presentation timestamps. The RTX 4070 Laptop GPU ran the hand tracker on the actual pixels. The test started with a maximized window, held both corners in one lock and measured the visible window bounds. Only the test window could receive a resize. A focus change aborts the check.

The lock began at 0.30 s (frame 9) and ended at 35.09 s (frame 1054). The times below use the recording clock, with frame numbering starting at zero.

| Cycle | 10 × 10 px | 1,920 × 1,080 px |
| --- | --- | --- |
| 1 | 1.41 s (frame 42) | 6.83 s (frame 205) |
| 2 | 10.26 s (frame 308) | 12.38 s (frame 372) |
| 3 | 19.38 s (frame 582) | 22.45 s (frame 674) |
| 4 | 28.67 s (frame 861) | 31.02 s (frame 932) |

The size check uses the measured rectangle, including the effect of the application's own timing. The target rectangle alone cannot pass. Windows restores a maximized window asynchronously. The first placement uses the contacts saved at lock, even when newer frames arrive during restore. Full screen means a rectangle covering the monitor, so the same hold can shrink it again. Applications can enforce a larger minimum or prohibit resizing.

## Additional checks

| Test | Input and result |
| --- | --- |
| Display and cadence | 12 of 12 landmark replays reached both limits four times in one lock. Simulated laptop, negative-origin secondary, portrait and 4K monitors at 144, 96, 120 and 192 DPI respectively. Original, half and uneven cadence. |
| Image noise | 13 of 13 pixel replays passed on the GPU at 1,280 × 720. One baseline and twelve variants combined 70–92.5% brightness, grain and patches with three sample schedules. Each had one lock, four cycles, a release and zero unexpected actions. These runs used simulated screen geometry. |
| Tracking | The earlier noisy sweep failed six of thirteen runs. When the index remained extended and the thumb became uncertain, the lock could release early. Ambiguous evidence now freezes an existing hold within that sign's tracking gap. It cannot initiate a grab or move a window. A clear release uses the shorter release threshold. |
| Move | 144 synthetic first-frame placements covered the available lock signs and legal pairs. The window tests exercised the four screen corners, maximized restore, a fixed dialog, focus changes and recovery after a lost hand. Legacy Windows scaling can round a position by a pixel or restrict placement across mixed-DPI monitor boundaries. |
| Sequence defaults | All seven definitions enabled together passed synthetic recognition checks at 15, 24, 30 and 60 Hz. These checks verify the matcher separately from the camera. |
| Sign settings | 56 Resize controls at both 96 and 144 DPI. Checked ranges, keyboard focus, scrolling, resets, persistence, separate hands and stages, undo, redo and cancel. Static and taught sign editors also passed the 144 DPI checks. |
| Physical units | Checked speed and acceleration limits, diagonal motion, stride, gravity, varying sample times and display calibration. Metric settings describe travel on the physical display. A camera alone does not establish hand speed in millimetres per second. |

## Reproduce the visible test

Use the original four-cycle clip and a visible PowerShell console in the repository. The checks project must have been restored. The test uses Python with PyAV and NumPy. The recording stays local. Allow about 9.2 GB for decoded frames plus free space for the build.

```powershell
.\tests\desktop\HandGIResizeVideo.ps1 -Video 'D:\recordings\four-cycles.mp4'
```

Keep the disposable test window active. Its monitor shows each recorded frame alongside the measured dimensions. Check `replay.log` and `resize-window.csv` in the output directory printed by the script. Compare `visible_width` and `visible_height` with the screen dimensions, and use `elapsed_100ns` for the recording time. The wall-clock columns report scheduling delay separately. The script removes the decoded pixels after the check.

These results apply to the recording and test conditions described here. Live camera delivery, other lighting, people and application-specific window rules still require separate checks.
