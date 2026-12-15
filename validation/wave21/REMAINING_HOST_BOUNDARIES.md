# Remaining host boundaries after Wave 21

Wave 21 closes the GameCenter backup configuration/composition path and the
DBServer HumanExport composition path. The staged migration still has several
application-level boundaries where the Delphi VCL/service root is intentionally
represented by an injected C# interface. This note records those boundaries so
the staged unit ports are not mistaken for complete application replacements.

| Area | Current staged coverage | Remaining application boundary |
| --- | --- | --- |
| GameCenter backup | `GameCenterBackupComposition`, path rebasing, ClearServer config, AutoStart, and WinForms timer host are covered by Wave 21 validators. | A deployed GameCenter executable still has to provide its real configuration location, database-preparation callback, and form lifetime. |
| DBServer HumanExport | `DbServerRuntimeComposition`, `MySqlHumanExportDataSource`, menu owner propagation, and Delphi-compatible query error handling are covered. | A deployment must supply the configured provider/connection factory and the DBServer process-wide runtime state. SQLite role-query composition remains host-owned. |
| LoginGate | Configuration/IP-filter adapter, packet-rule slices, codec, thread and send-queue projects are available. | The full `ILoginGateHost` still needs concrete session objects, IOCP listener/acceptor startup, GameCenter IPC, protocol framing, logging, timers, and license verification wiring. |
| SelGate | Managed transport composition wraps client/game-server/IOCP lifetimes and callback forwarding. | The `ISelGateRuntime` host still needs production configuration and logging, session persistence, GameCenter/DB IPC, dialog ownership, and concrete socket policy. |
| LoginSrv | Account database adapters and startup/lifecycle slices are buildable. | `ILoginSrvMainHost` is still an integration seam for VCL form state, config loading, packet parser ownership, MAS/socket startup, timers, and UI actions. |
| MakeGameLogin | Recovered event-handler slices and strict project checks are present. | Main-form startup and configuration loading still require the application-owned INI, socket, and service composition root. |
| RunGate | GateShare ANSI/WM_COPYDATA, process-blacklist, and search-policy slices are covered. | The large RunGate dashboard (`uFrmMain`) still needs its online-user/process views, IOCP callbacks, timers, menus, and update-worker host. |
| Client-HGE SDK | Ten SDK slices, path helpers, string lists, fog, hashes, PE time, and view/action defaults build independently. | Full `SDK.pas` integration still needs renderer/resource ownership, WinSock2/API adapters, texture/audio invalidation, and the application startup globals. |
| M2Engine gameplay | Numerous behavior slices and validators are integrated; portable audit intentionally excludes the unfinished engine units. | `ObjDummy`, `CustomActor`, and related combat/map/renderer types still require the complete gameplay hierarchy and scene/effect lifecycle before end-to-end builds are possible. |

These are composition tasks rather than missing unit-level parity claims. They
should be implemented behind the existing interfaces and validated with fake
providers before binding real sockets, databases, renderers, or VCL replacement
forms. `ClientBass`/BASS projects and the quarantined `ClientBass.ProjectAudit.Check.dll`
remain excluded from all migration work.

