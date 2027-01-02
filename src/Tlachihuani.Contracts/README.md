# Local protocol contracts

[Protocol.cs](Protocol.cs) defines the primary service’s version 1.0 requests, health, event and controller records. Pipe frames carry a four-byte little-endian length and 1–65,536 bytes of UTF-8 JSON. Record properties use case-sensitive snake case with a maximum JSON depth of 16. The primary service requires a `0x06` acknowledgement before reusing the pipe. See the [local protocol](../../docs/control-protocol.md) for the separate command-line and session interfaces.

[TraceLog](TraceLog.cs) handles log rotation, secret masking and [suppression of repeated diagnostic passes](TraceLog.Passes.cs). The process chooses its own log location and retention settings.
