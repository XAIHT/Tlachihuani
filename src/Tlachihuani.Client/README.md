# Shared controller client

Combines authoritative SCM observations with a separate bounded pipe-health query. Verifies installation/path/PID and a held process identity before trusting replies. Start/Stop/Restart use SCM even if IPC is unavailable. For the development console host, lifecycle requests are read-only and report SCM as `not_applicable`.

[Door.cs](Door.cs) handles `Tlachihuani.Control.exe --api` separately. It serves guides and the ability catalog and forwards supported requests to XT, Flow Pills or HandGI. Some operations change settings or start installed services. See the [controller guide](../../docs/controller-door.md) for the protocol, permission prompts and testing limits.
