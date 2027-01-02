# Windows service host

[Program.cs](Program.cs) runs the primary Windows service. Setup registers it for manual startup alongside Jobs and Remote-Controller. XT’s **Start Services** starts it explicitly. Installed mode accepts no argument overrides, verifies its executable against the installation manifest and runs noninteractively in Session 0.

[ServiceWorker](ServiceWorker.cs) opens 16 local pipe listeners and updates health every two seconds. It answers `hello`, `status` and `events`. SCM handles lifecycle changes. The service checks the client acknowledgement and allows three seconds per connected exchange. See the [local protocol](../../docs/control-protocol.md).

For a visible development host, pass `--console --development-id <guid>` with a nonempty GUID. Optional `--run-for-seconds N` requests graceful shutdown after 5–120 seconds. The console uses its own development pipe and the current user’s log. The [installed startup diagnostic](../../docs/verification/2026-12-05-startup-trace-error.md) and [isolated MSI registration and removal checks](../../docs/verification/2026-12-06-installer-folder-release.md) document separate installed-service checks.
