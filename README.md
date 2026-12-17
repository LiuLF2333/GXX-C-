# GameOfGeeM2 C# migration

This is a staged migration of the first-party applications under `GameOfGeeM2`. The repository-level `Common` and `Component` folders contain third-party Delphi libraries and are outside this migration.

Waves 32–39 extend the M2Engine parity coverage across runtime policies, engine coordinators, item/data helpers, utility boundaries, parsers, Lua bindings, form behavior, storage, persistence, and server-side gameplay slices. Wave 35 contains 55 scoped comparisons, Wave 36 adds eight form slices, Wave 37 adds 26 source-backed reviews and focused checks, Wave 38 adds 15 M2Engine parity tasks, and Wave 39 adds 50 focused validators. The Wave 39 suite and nine affected legacy regression projects pass in Release. The 24-project application solution also builds with warnings treated as errors. `StagedPortableAudit.csproj` compiles the staged source tree with zero errors and five existing CS0414 warnings in `IntroScn.cs`. See [`validation/wave32/README.md`](validation/wave32/README.md), [`validation/wave33/README.md`](validation/wave33/README.md), [`validation/wave34/README.md`](validation/wave34/README.md), [`validation/wave35/README.md`](validation/wave35/README.md), [`validation/wave36/README.md`](validation/wave36/README.md), [`validation/wave37/README.md`](validation/wave37/README.md), [`validation/wave38/README.md`](validation/wave38/README.md), and [`validation/wave39/README.md`](validation/wave39/README.md). These waves document slice-level progress and do not represent full M2Engine or game-stack migration. Wave 39 adds structured storage-human projection and a shared `TStorageDB` bridge for the MySQL/SQLite providers, SQLite auction settlement logic, Castle file parsing and persistence, and typed DataEngn response decoding. Application construction still must supply the configured database connection, item adapter, and diagnostics hosts. Live database and service compatibility, atomic coordination with external host effects, exact Windows profile-API behavior, and UserEngine response integration remain at their documented boundaries. The Delphi DES stack-read behavior remains non-portable and is handled as documented in Wave 38.

The current migration staging area contains over 1,000 non-build C# source files under `staged/` (excluding `bin`, `obj`, and temporary check directories), corresponding to Delphi units and shared runtime slices. The original `.pas`, `.dfm`, and project files remain available for comparison and testing. Many ports are complete unit translations; several very large game-engine units are intentionally scoped behavior slices with remaining coverage and host dependencies documented in source. Recent work expanded coverage across Launcher, LoginGate, SelGate, RunGate, LogDataServer, GameCenter, M2Engine forms/data helpers and runtime policies, MicroServer, MakeGameLogin, client game configuration, DirectX controls, Lua integration, and update/network helpers. The MakeGameLogin staging area contains 137 recovered event handlers with isolated validators under `validation/makegamelogin_fragments/`. Waves 5–8 added recovered runtime slices and validators across M2Engine, client tools, servers, and MakeGameLogin; their scripts and reports remain under `validation/wave5/` through `validation/wave8/`. Wave 17 added full `EncodingHelper` and `MemoryStreamEx` shared candidates and integrated them into Foundation, alongside focused parity fixes documented in `validation/wave17/README.md`. Waves 18–31 added source-backed parity fixes, SDK and WinSock slices, DirectX behavior, data adapters, transport composition seams, GameCenter backup/path setup, DBServer HumanExport and SQLite runtime composition, M2 protocol/gameplay boundaries, application launch targets, LoginGate Int64 recognition and receive-buffer fixes, Delphi form-font parity, the GameCenter directory-button host integration, Client-HGE async wait-all and image-index semantics, source-aligned client lifecycle, hashing, direction, and effect gates, and additional M2Engine box, castle, and utility parity checks; see `validation/wave18/README.md`, `validation/wave20/README.md`, `validation/wave21/README.md`, `validation/wave23/README.md`, [`validation/wave28/README.md`](validation/wave28/README.md), [`validation/wave29/README.md`](validation/wave29/README.md), [`validation/wave30/README.md`](validation/wave30/README.md), [`validation/wave31/README.md`](validation/wave31/README.md), and [`apps/README.md`](apps/README.md). The standalone `Client-HGE.SDK.Port.csproj` compiles ten recovered SDK slices, not the full 822-line SDK unit. Pak1, Pak2, Pak3, and HXM2 LZ archive readers have synthetic fixture coverage; this workspace contains no real Pak assets for end-to-end comparison.

The `apps/` folder now contains ten strict-build WinExe targets, including a standalone LogDataServer. Launcher, GameCenter, the SQLite local-test DBServer shell, TcpListServer and LogDataServer have concrete local entrypoints; RunGate can test its M2 control link. LoginGate, LoginSrv and SelGate have built-in local hosts with bounded service integrations; the Client-HGE target remains diagnostic-only. These bounded applications do not yet represent a complete playable client-to-M2 game-service stack.

Wave 9 reviewed 100 assigned code areas in parallel, integrating verified Delphi behavior gaps and strengthening production-linked checks. The final runner executes 86 Release validation projects with warnings treated as errors; its detailed results are written to `validation/wave9/results/wave9-validation-summary.json`. The checks cover locale and text-conversion rules, record layouts, timer sampling, queue behavior, and UI event ordering. Findings without a concrete runtime host remain isolated rather than being reported as production integrations.

Wave 11 reviewed the 439 mapped first-party Delphi source entries with 100 parallel audit workers. Many staged files are behavior slices or adapter boundaries; source-mapping and project-inclusion gaps remain recorded as incomplete work. The bounded fixes cover production-linked regressions for GUI-editor state, GameCommand, MicroServer update-gate loading, SafeFilter persistence, TcpListServer form behavior, and SerialWindows server selection. Run its six strict Release checks with `pwsh -NoProfile -File validation/wave11/Validate-Wave11.ps1`; results are in `validation/wave11/wave11-validation-summary.json`. The assignment manifest now has 89 populated task slots and 11 empty padding slots.

The staged files are not yet a complete replacement for the Delphi applications. They still need remaining engine behavior, shared record/layout definitions, service and rendering adapters, cross-unit integration, and end-to-end compatibility checks against real game data and protocol captures. Newly migrated unit slices are not automatically included in an application project; the integrated project manifests below intentionally describe the currently buildable subsets.

The current WinExe launch/build inventory is documented in [`apps/README.md`](apps/README.md). It contains ten targets: Launcher, GameCenter, SQLite-backed DBServer test host, LoginGate, LoginSrv, SelGate, RunGate, LogDataServer, TcpListServer, and a Client-HGE host-readiness diagnostic. `GameOfGeeM2.CSharpApps.sln` builds the 14 safe libraries and these 10 launch targets together with warnings treated as errors. The full staged-source audit now also compiles; Client-HGE and M2Server runtime compositions still require their real host integrations.

The buildable app suite entry is `GameOfGeeM2.CSharpApps.sln`; run it from this directory with `dotnet build GameOfGeeM2.CSharpApps.sln -c Release -m:1 -p:TreatWarningsAsErrors=true`. `GameOfGeeM2.CSharpPort.sln` additionally includes `StagedAudit.csproj`; its current Release build passes after `TDummyObject` switched to explicit NPC-script and plugin-runtime injection. Both `StagedAudit.csproj` and `StagedPortableAudit.csproj` currently report five CS0414 unused-field warnings from retained Delphi state fields in `IntroScn.cs`. The staged tree now includes a plain-text NPC parser, a literal-only command compiler, and a per-label executor, but the supported command set is deliberately small and the executor still requires actual registered game handlers. The complete `TMerchant/FunctionNPC` script loading and runtime composition, real `TPlayObject` hierarchy, and Delphi-compatible native `TDummyObject` VMT/plugin bridge remain required before dummy gameplay can run. Both solutions omit ClientBass, all BASS-bearing projects (including MemoryModule), and the quarantined Huorong audit DLL. Passing either solution verifies compilation of current targets, not a playable client-to-M2 service stack.

`Foundation.csproj` builds the integrated .NET 10 Windows compatibility library: protocol/data-format helpers, cryptography, resource readers, cache primitives, and common item records. Separate projects build current subsets for LoginSrv, MakeGameLogin (including its recovered event-handler slices), MicroServer, SelGate, TcpListServer, GameCenter, client controls, client audio, memory-module support, the LoginGate thread and send queues, the shared client actor/resource model (`ClientActor.Core.Port.csproj`), LogDataServer file streams, RunGate blacklists, and DBServer account-creation/settings/routing. `FuncForComm.Port.csproj` covers the LoginGate communications monitor; `SimpleClass.SelGate.Port.csproj` builds its SelGate utility subset. Other small units have isolated checks under `validation/` until they are integrated into a shared project.

`StagedPortableAudit.csproj` compiles the staged source tree except for the two unfinished gameplay units and the scoped `CustomActorHostComposition` adapter that depends on `CustomActor`. The latest Release build succeeds with five CS0414 warnings for retained, assigned Delphi state fields in `IntroScn.cs`. The full gameplay units still need the real `TPlayObject` hierarchy, NPC script host, native plugin bridge, and custom magic-effect/`PlayScene` host graph; no behavior-free stubs are supplied. The staged tree is not yet a complete replacement for the Delphi applications: it still needs shared record/layout definitions, service and rendering adapters, cross-unit integration, and end-to-end compatibility checks against real game data and protocol captures. The DBServer frame validators also retain a documented Delphi/C# divergence for negative frame lengths, so captured-protocol compatibility remains open.

Build the current integrated subset from the workspace root:

ClientBass/BASS projects and the quarantined ProjectAudit checker are intentionally excluded from this build matrix.

```powershell
dotnet build GameOfGeeM2\CSharpPort\Foundation.csproj
dotnet build GameOfGeeM2\CSharpPort\SelGate.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\LoginSrv.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\MakeGameLogin.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\MicroServer.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\TcpListServer.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\ClientControls.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\ThreadPool.LoginGate.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\SendQueue.LoginGate.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\GameCenter.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\FuncForComm.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\ClientActor.Core.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\LogDataServer.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\StagedPortableAudit.csproj
dotnet build GameOfGeeM2\CSharpPort\RunGateProcessBlacklist.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\DBServer.Setting.Port.csproj
dotnet build GameOfGeeM2\CSharpPort\SimpleClass.SelGate.Port.csproj
```

`ClientBass.Port.csproj`, `MemoryModule.Port.csproj`, and every other BASS-bearing project are intentionally
excluded from the build matrix. The generated `ClientBass.ProjectAudit.Check.dll`
was quarantined by Huorong as `HEUR:VirTool/MSIL.Obfuscator.gen!BA`; do not build
or distribute that checker. `MemoryModule.Port.csproj` and focused validators that
compile `staged/Client-HGE/Bass/*` are also outside the supported build matrix;
the safe-release script below contains the only allow-listed production projects.

Ports use namespaces rooted at `GameOfGeeM2.CSharp`. Delphi ANSI code pages, packed-record alignment, undocumented pointer behavior, and compression byte-for-byte output are called out in affected files where they still need validation.

## 本机构建与测试包

在 Windows PowerShell 7 和 .NET 10 Windows Desktop SDK 上运行 [Build-TestSuite.ps1](scripts/Build-TestSuite.ps1)，可严格构建安全应用目标、重建 staged 源码审计、运行登录/选角/日志/RunGate 与 Wave26/Wave27 验证，并把 10 个 WinExe 发布到一个全新的目录：

```powershell
pwsh -NoProfile -File scripts/Build-TestSuite.ps1 -OutputDirectory .\artifacts\test-suite-my-run
```

输出含 `applications.json`（程序用途及 exe 哈希）、`run-status.json`（每一步状态）、`logs/`、使用说明和应用目录。发布包依赖 Windows .NET 10 桌面运行时。脚本显式排除 ClientBass、BASS、MemoryModule 与火绒隔离的 ProjectAudit 检查器，并在发布后再次扫描这些文件名。

2026-12-15 最新验证已生成 Windows x64 [Wave27 测试目录](artifacts/test-suite-20261215-wave27-verified)和 [ZIP 测试包](artifacts/GameOfGeeM2-CSharp-TestSuite-win-x64-wave27.zip)。24 个应用/类库目标严格 Release 构建为 0 警告/错误，完整 staged 源码审计为 0 错误/5 条客户端切片警告，31 项构建、服务冒烟、Wave26/Wave27 验证与发布步骤全部通过。目录为 28 MB，ZIP 为 14.8 MB；含十个 EXE、依赖文件、日志和说明。它可用于测试已迁移的界面和受限服务切片；它不含完整 M2Server、可玩 Client-HGE、完整 NPC 游戏状态宿主或 Delphi 原生插件对象桥，不能当作整套游戏已可玩的报告。

Wave27 增补了有限的 NPC 字面值命令编译子集、M2 专属验证码绘图策略 facade，以及客户端图形资源的可复用清理与确定性释放。NPC compiler 仅生成命令数据，不表示游戏 command handlers 已连接；资源清理也不能补出尚未迁移的 HGE renderer。
