# Core lifecycle and health

[Lifecycle](Lifecycle.cs) implements Start, Stop and ordered Restart over `IServiceBackend`. Already running and already stopped satisfy the corresponding requests. The caller supplies the timeout and cancellation token. Restart shares one deadline across both steps. The controller’s [lifecycle gate](../Tlachihuani.Windows/LifecycleGate.cs) supplies the cross-process lock. XT’s [aggregate shutdown](../../docs/lifecycle.md#deadlines-and-recovery) has its own escalation rules.

[HealthState](HealthState.cs) keeps a per-instance heartbeat, uptime and the most recent 256 events in memory. A new instance starts a new event sequence. The library has no Tlamatini dependency.
