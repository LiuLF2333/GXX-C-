# C# application launch targets

These are actual `WinExe` project outputs, but they do not all represent a complete operational replacement for the Delphi suite.

| Target | Launch behavior | Remaining requirement |
| --- | --- | --- |
| `Launcher/Launcher.App.csproj` | Starts the migrated Launcher form. | Deployment configuration and pointed-to game assets. |
| `DBServer/DBServer.App.csproj` | Starts the staged DBServer form against an explicitly configured SQLite role database. | It is a bounded local test host; it is not the full DataSaveDB/GameCenter/provider deployment composition. |
| `GameCenter/GameCenter.App.csproj` | Uses the hand-editable WinForms designer tree in `staged/GameCenter/GameCenterMainForm.Designer.cs` and `.resx` (19 pages, 353 Delphi visual components, all 11 button glyphs, About bitmap and 26 hints); `--preview-ui` opens the layout, and `--check-ui` verifies its structure and key styles. The seven main-page service selection checks update the loaded startup flags. Normal launch uses the built-in INI, logging, SQLite schema inspection, backup scheduler and configured child-process lifecycle. | Raize controls use editable standard WinForms equivalents. RunGate instance selectors and most wizard, backup, and cleanup controls await their configuration generation and event flows. Child-process launch does not establish protocol readiness; the configured service executables must exist and their runtime behavior still needs integration testing. |
| `LoginGate/LoginGate.App.csproj` | Starts with the built-in local host; accepts clients, manages sessions, relays framed packets over TCP, and reads the configured IP lists. | Loopback transport is tested, but Delphi WinLicense verification, protected-key exchange and end-to-end login against a production LoginSrv are not covered. |
| `LoginSrv/LoginSrv.App.csproj` | Starts LoginSrv with the built-in SQLite, MAS, feed-parser, and Gate TCP host; handles certification, ID/password login, sessions, and server selection. `--local-test-root <dir> --seed-account <name> --seed-password <password>` binds an isolated SQLite test profile to loopback. | Built-in host rejects MySQL, remote-control port, captcha/L2/new-login-dialog settings; registration, phone/recovery handlers, and GameCenter WM_COPYDATA remain incomplete. Supply a deployment provider for those integrations. |
| `SelGate/SelGate.App.csproj` | Starts with the built-in local host; reads Config.ini and IP lists, runs managed client/upstream TCP transports, and relays character-selection packets. | Login transport loopback passes; M2 gameplay, real GameCenter IPC target, and full service readiness still require deployment integration. |
| `RunGate/RunGate.App.csproj` | Starts a built-in dashboard and M2 control-link test client with version handshake, heartbeat, timeout and reconnect. `--self-test-m2-link` runs a real loopback TCP smoke test. | Client-facing game listener, business packet forwarding, player context, database, anti-cheat and download services remain incomplete; the current target tests only the M2 control link. |
| `LogDataServer/LogDataServer.App.csproj` | Starts the UDP `.nlf` log receiver/writer and optional authenticated TCP query server. `--headless --ini <path>` runs without the UI; `--duration-seconds <n>` bounds a smoke launch. | Requires the game-server log sender and remote query client for complete deployment integration; GameCenter `WM_COPYDATA` is not wired in this standalone host. |
| `TcpListServer/TcpListServer.App.csproj` | Starts the migrated list-server WinForms UI and listener bound to `127.0.0.1`. | Uses local `Setup.ini` and file-list assets. |
| `ClientHostReadiness/ClientHostReadiness.App.csproj` | Reports which Client-HGE hosts are missing and exits nonzero. | Diagnostic only; no real HGE renderer, scene, gameplay host, or audio backend is available. |

The targets listed here build with `TreatWarningsAsErrors=true`. MakeGameLogin, MicroServer, M2Server, and the asset tools still have library slices but no user-facing WinExe target in this folder. Some network servers are bounded test hosts; building and starting those subsets does not mean the full Delphi protocol/service graph is ready.

Build the 14 safe libraries and 10 WinExe targets together from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build GameOfGeeM2.CSharpApps.sln -c Release -m:1 -p:TreatWarningsAsErrors=true
```

All local SQLite app/test projects resolve `Microsoft.Data.Sqlite` 10.0.4 plus `SQLitePCLRaw.bundle_e_sqlite3` 3.0.5 (SQLite 3.53.4), instead of the vulnerable 2.1.11 native bundle.

The app solution above most recently built with 0 warnings and 0 errors, including strict .NET application/library compilation. The separate full-source solution, `GameOfGeeM2.CSharpPort.sln`, also includes `StagedAudit.csproj`; its latest Release build has 0 errors and 5 CS0414 warnings for fields that the Delphi and C# IntroScn slices both only assign. C# now includes an independently validated plain-text NPC parser, literal command compiler, and per-label executor slice. The compiler supports a small command list, and the executor still requires a real host to register game handlers. A production M2 host must provide complete `TMerchant/FunctionNPC` file loading, variables, real game-state handlers and object composition, plus the Delphi-compatible native `TDummyObject` VMT/plugin bridge. The Delphi-backed dummy configuration is injected, and source-backed target movement is implemented. `StagedPortableAudit.csproj` excludes unfinished gameplay units and BASS-bearing files; its successful build does not claim those gameplay hosts are complete.

The combined LoginGate → LoginSrv → SQLite loopback check verifies protocol certification and encrypted account login across both real TCP services. Separate checks cover LoginSrv selection/MAS session issuance, SelGate client-to-upstream relay, LogDataServer UDP/TCP, RunGate's M2 control link, and GameCenter configuration validation. The character-login path is now connected locally, but M2 gameplay, character selection through the complete service topology, and a playable Client-HGE remain unverified.

Run the combined login smoke test with:

```powershell
dotnet run --project validation/wave25/login_stack/LoginStack.EndToEnd.Check.csproj -c Release
```

ClientBass, all BASS-bearing projects (including `MemoryModule.Port`), and the quarantined `ClientBass.ProjectAudit.Check.dll` remain excluded from builds and runtime loading.
