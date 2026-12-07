# HandGI stage locking and timing · 6 December 2026

Ángela requested confirmed stages that survive intermediate recognition noise,
shared-prefix gesture paths that narrow only after a valid next stage, lower
confidence settings, and independently configurable sign holds for each hand in
each stage. This work preserves the checkout's current 1.2.1 version.

## Windows timing research

Microsoft recommends QueryPerformanceCounter for monotonic elapsed-time
measurement; .NET's Stopwatch uses that clock on Windows. Its frequency is fixed
for the current boot and can be cached. Counter resolution, timestamp units,
measurement overhead and thread scheduling latency are different quantities.
No femtosecond or nanosecond execution guarantee follows from representing a
timestamp with many digits. Sources: [high-resolution timestamp guidance](https://learn.microsoft.com/en-us/windows/win32/sysinfo/acquiring-high-resolution-time-stamps)
and [QueryPerformanceFrequency](https://learn.microsoft.com/en-us/windows/win32/api/profileapi/nf-profileapi-queryperformancefrequency).

Windows threads can be preempted; Windows does not provide inherent hard real-time
execution. The WinForms timer's callback cadence is also approximate under load.
It must not be the unit by which sign dwell is accumulated. Sources:
[Windows scheduling](https://learn.microsoft.com/en-us/windows-hardware/drivers/kernel/always-preemptible-and-always-interruptible)
and [WinForms timer limitations](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/controls/limitations-of-the-timer-component-interval-property).

The SDK offers high-resolution waitable timers on Windows 10 1803 and later.
Their due time uses 100 ns units, but actual accuracy depends on the platform and
scheduled execution. They provide no camera evidence between frames. HandGI's
recognizer needs frame timestamps and deadline comparisons, so it does not create
a timer, callback, thread or busy loop for every sign or gesture. Sources:
[CreateWaitableTimerExW](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-createwaitabletimerexw)
and [SetWaitableTimerEx](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-setwaitabletimerex).

Calling timeBeginPeriod would not improve QPC accuracy and can increase scheduling
and power costs. No timer-resolution change or additional timing dependency is
needed for this implementation. Source: [timeBeginPeriod](https://learn.microsoft.com/en-us/windows/win32/api/timeapi/nf-timeapi-timebeginperiod).

HandGI already timestamps capture with its QPC-based `QpcClock`. The correction
preserves those 100 ns timestamp units into the matcher instead of discarding the
fractional millisecond before comparing durations. Settings remain understandable
milliseconds and tenths of seconds. Timestamp units do not certify camera accuracy:
30 fps gives approximately 33.3 ms between observations, and a stable hold can be
confirmed only when a new qualifying frame arrives. UI updates may arrive later;
they do not supply or extend elapsed time.

## Implemented behavior

- Each selected stage stores independent Left hold (ms) and Right hold (ms), with
  200 ms defaults and an editable range of 1–10,000 ms. An Indifferent lane has no
  requirement; Not present has a configurable absence hold.
- A brief candidate sign cannot confirm a stage or choose a gesture branch. Each
  lane needs its own uninterrupted qualifying interval, and both current hand
  conditions must qualify together when the stage is accepted.
- Noise resets unconfirmed lane holds, not earlier confirmed stages or the original
  gesture deadline. Fresh-frame loss/reacquisition can recover within that deadline.
  Stale frames, stopped capture, pause and editing still invalidate the attempt.
- Shared openings preserve possible continuations. Accepting an expected next stage
  discards incompatible paths for that attempt. A discarded Close path cannot fire
  later merely because the user makes a fist.
- Sign confidence is configurable from 25% to 99%, default 55%. The sequence frame
  report passes the classifier's valid unique winner and confidence to the matcher;
  the old upstream 55% cutoff no longer defeats a lower saved sequence threshold.
- Total gesture time advances in 0.1-second steps, including values below one second.
  Validation uses the shortest feasible path's individual hand holds.
- Practice shows the locked stage and remaining time, with neutral intermediate
  mismatches rather than suggesting that every transition pose is a failed gesture.

## Verification and delivery

The verified foreground-console batch `artifacts/handgi-stage-lock/verify.ps1`
passed on 6 December 2026, completing at 19:22 local time. It used isolated data
outside user profiles and kept the camera off throughout. Evidence is retained in
`artifacts/handgi-stage-lock/verification/`.

- Locked restore and Release build passed with zero warnings and zero errors.
- Optional-hand checks passed 24/24; library persistence passed 12/12; graph
  regressions passed 24/24; static decisions passed 31/31; runtime passed 27/27.
- Ten coordinator checks exercised the real frame-to-matcher seam, including
  shared-prefix noise and preservation of fractional milliseconds. Engine checks
  covered classifier scores through `HandFrame.Set` to the matcher at 25%, the
  unchanged 55% default/static gate, and invalid, tied and None scores.
- Native action checks passed using only owned test windows, including an active
  window change before completion and an actual normal Close. They did not inject
  the global Start key or close an external application.
- Practice/library UI checks passed 50 at 96 DPI and 50 at 144 DPI. Final editor
  logs contain 178 passing assertions at 96 DPI and 177 at 144 DPI (the screenshot
  receipts record 176 before the final modal-close assertions), covering per-hand
  holds, resizing, maximize/restore and fit, plus the graph regressions. Screenshots are retained in the
  `practice-*` and `editor-*` evidence folders.
- Eleven actual isolated preview-process lifecycle checks passed: visible main
  window, camera off, controls paused, correct 1.2.1 metadata, owned normal Close,
  service-record removal and successful process exit. Host and teaching lifecycle
  regressions also passed. `git diff --check` passed.

The observed performance-counter frequency was 10,000,000 ticks/second, a 100 ns
tick period. This is evidence of this machine's clock resolution, not a scheduling
latency or camera accuracy guarantee. The matcher now preserves the existing
clock's 100 ns timestamp units through comparisons.

The first verification attempt found a syntax error in a newly added test fixture's
collection initializer. It was corrected before the complete passing rerun; the
initial log is preserved as `build-syntax-error.log`.

## Standalone delivery

The isolated self-contained Windows x64 package passed its own verification on
6 December local time (7 December UTC). Its private .NET runtime, current 1.2.1
binary metadata, pinned model hashes and six disabled example exports were
verified. Twelve lifecycle assertions exercised the actual packaged executable,
including its versioned preview title, camera-off/paused status and owned normal
Close. All 313 ZIP entries were checked for exact size and SHA-256 equality.

Artifact root:
`artifacts/handgi-stage-lock/delivery/20261207-012446-2509b590/`

- ZIP: `Tlachihuani-1.2.1-HandGI-stage-lock-windows-x64.zip` (83,628,306 bytes).
- SHA-256: `BA15E1A5E1D1506CD52F2BED630D2DFF4F8E1CF35E064288E181503A048516DF`.
- Receipt: `verification.json`; transcript: `package.log`.
- Extract the entire ZIP and run `Start-HandGI-Preview.cmd`. The camera starts
  off, controls start paused, and persistent settings stay in that copy's `data`
  directory. Optional examples are imported off; nothing is enabled automatically.

Synthetic score/frame cases and camera-off process checks do not establish
recognition with Ángela's real hands. This delivery does not replace installed
Tlachihuani or promote an installer to `dist`. No version bump, commit, tag or
publication was performed.
