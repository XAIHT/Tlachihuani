# JSON controller

`Tlachihuani.Control.exe --api` is the door that Tlamatini's agent Tlachihuani-Controller uses for HandGI, Flow Pills, XT, the phone connection and the services. It came with 1.15.0. See [the door](../../docs/controller-door.md).

The separate lifecycle commands are `status`, `events [--cursor N]`, `start`, `stop` and `restart`. Exactly one JSON reply goes to stdout. Their exit codes are 0 completed, 2 invalid input, 3 absent installation, 4 denied, 5 conflict/identity changed, 6 timeout, 7 incompatible protocol, 8 other failure. No caller-selected service, executable, PID, shell or elevation is accepted. Force-stop and persistent operation receipts are outside this CLI. XT provides its own [aggregate Stop Services](../../docs/panel-and-tray.md#tray) for the three Windows services and two user applications.
