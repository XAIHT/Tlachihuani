# Torrenter responsiveness and service shutdown · 13 December 2026

## Evidence from 1.5.0

During an active download, the Jobs host was running and a local health request timed out. The Jobs log recorded missed replies. The engine wrote about 256 MiB of trace output every 67–73 seconds. A 4 MiB sample contained over 26,000 trace lines, most from the per-alert loop. That loop shares the thread that reads Jobs requests.

XT requested shutdown at 04:38:51 local time. After three seconds XT ended the Jobs process while it was still shutting down. Windows recorded event 7034. The next XT observation still showed `stop_pending` and triggered the failure report. XT recorded all services stopped by 04:38:57.

## Source verification for 1.5.1

The Windows build used the locked dependency files and finished with zero warnings and zero errors. These checks used isolated data and the private CPython 3.12.10 and libtorrent 2.1.1 runtime.

| Check | Result |
|---|---|
| [Jobs load test](../../tests/integration/jobs_under_load.py), first run | 128 MiB, 18.9 MiB/s peak, 11 polling rounds, slowest 0.328 s, engine stop 1.61 s |
| Same test, second run | 128 MiB, 18.4 MiB/s peak, 12 polling rounds, slowest 0.360 s, engine stop 1.97 s |
| [Recovery](../../tests/integration/test_transfer_recovery.py), [delivery](../../tests/integration/test_delivery.py), [magnets](../../tests/integration/test_magnet_queue.py), [trace writer](../../tests/integration/test_torrent_tracing.py) | 14 + 10 + 4 + 5 passed |
| [Service and XT checks](../../tests/Tlachihuani.Checks/Program.cs) | 28 passed, including delayed shutdown, genuine timeouts, late replies and console-host IPC |
| Remote-Controller, workspace table and version checks | 319 + 30 + 4 passed |
| HandGI default settings | Four gestures loaded in an isolated profile with the camera off. Minimize Window is the first action. |

Each polling round read REST health, the authenticated download list and the native status used by XT. Both transfers resumed after a mid-transfer engine stop and restart. The manifest and an independent SHA-256 of the output matched the original bytes. The tests also held one real HTTP exchange open. A second read received a retryable 503 and the first retained its response.

An isolated timing comparison with 16,000 synthetic alerts and statement tracing enabled took 6.367 seconds in the original worker and 0.009 seconds in the updated worker. This measures alert processing only. The regression test places a disk-pause acknowledgement after that burst and checks it was processed.

## Scope

The transfer tests used a real console host, loopback tracker and private seed. The Windows service timing cases used simulated SCM observations. The installed services, personal queue and installer were left unchanged. An installed-service test under public swarm conditions remains separate.
