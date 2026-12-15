# Wave 18: continued Delphi parity fixes

This follow-up continued the first-party Delphi-to-C# migration. It compared staged C# behavior with the corresponding Pascal/DFM source, avoided editing Delphi files, and excluded ClientBass plus all BASS-bearing builds.

Focused fixes and regression checks cover:

- M2Engine: castle hire index bounds, full-bag loot retention, truncated trade-file headers, tick-wrap arithmetic, `M2Definition` enum/record layout and list growth, storage delete/clear lookup behavior, legacy shop ordering, Windows ANSI defaults, and castle wall refresh behavior.
- LoginGate, LoginSrv, SelGate, LogDataServer, DBServer, GameCenter, MicroServer, and RunGate: pointer identity, exact thread priorities, date fallback, modal-form lifecycle, file sharing, Delphi whitespace rules, radio/button dispatch, heartbeat sampling, IP parsing, SafeFilter state, short-string bounds, IOCP buffer defaults, and form layout.
- MakeGameLogin: `SysUtils.Trim` parity, incremental cancellable directory scanning, and DFM-compatible dialog button routing.
- Client-HGE: Login defaults, Progress/FilterItems trim rules, independent timer reads, editor coordinate/deletion behavior, document stream truncation, direct-list virtual hooks, image state preservation, GUI file-version gates, IECache ABI, memo defaults, QR background fill, and virtual hash dispatch.

The relevant Release validators passed, including `port_047`, `port_059`, `port_046`, `GameGoldDealDB/Check`, M2Engine castle/storage/shop/box checks, MakeGameLogin fragments 053/063/067/138, Client-HGE checks under manifests 003/014/015/017/018 and Wave11/010, and the RunGate/MicroServer focused checks. Core Release builds passed for Foundation, LoginSrv, MakeGameLogin, MicroServer, SelGate, TcpListServer, ClientControls, and GameCenter; the successful builds reported zero warnings and errors. Several old validator projects had recursive `obj` inclusion and were adjusted or invoked through isolated project configurations.

The migration is still staged rather than a complete Delphi application replacement. Remaining boundaries include the large M2Engine gameplay hierarchy and host adapters, an unintegrated DBServer Human Export runtime adapter, and partial Client-HGE SDK/Winsock and rendering surfaces. Some legacy edge cases also remain documented in their focused reports. No BASS project was built.

## Wave 19 follow-up: M2Engine object core

Wave 19 continued with source-anchored checks across ObjBase, ObjMon, ObjMon2, ObjPlayer, ObjHero, ObjGuard, ObjAxeMon, ObjCustomMon, ObjFireDragon and M2Share. Targeted fixes cover extended-hide movement handling, AttackTarget tick rollover, map object identity, negative internal experience multipliers, repeated tick sampling, race-155 target filtering, and Delphi `SysUtils.Trim` semantics. ObjHero, ObjGuard and ObjFireDragon slices matched their reviewed Pascal behavior and their existing focused validators passed.

Release checks passed for the new validators under `validation/wave19/objbase`, `objmon`, `objmon2`, `objplayer`, `objaxemon`, `objcustommon` and `m2share`, and for existing `manifest_062`, `port_061`, and Wave9 FireDragon checks. No Pascal files or BASS projects were touched. The staged object classes remain scoped slices; their map, combat, animation and server adapters still need full application integration.

## Wave 19 follow-up: remaining staged units and adapters

The same wave continued with narrow source-backed fixes and explicit migration slices:

- M2Engine services and data: DataEngn's five-second send throttle, Delphi ASCII/ordinal text comparisons for Nations and ItemDropLimit, SellPlayer Windows ACP encoding, plus focused parity checks for DataManage, LocalDB, SafeAreaManager, StruckDamageAbsorbUtils and custom hero magic.
- Client-HGE and DirectX: mutable-record aliases for NearActorHintEffect and DropItemEffectList, indexed DIB palette serialization, UIB direct-load behavior, disjoint rectangle clipping, DxMemo timeout units, locale enumeration failure handling, Winsock synchronous imports, AsyncCalls cancellation/thread-pool semantics, and a focused SDK UI-file loader.
- Login/launcher and service forms: GeneralConfig/IPAddrFilter slices for LoginGate, SelGate FD macros and case-insensitive IP deduplication, LoginSrv socket ordering/parsing/tick sampling, LogManage integer parsing, TcpListServer path semantics, MakeGameLogin file/path parsing and DFM button behavior, account-list coloring and controls, plus Launcher ACP handling.
- RunGate protocol: IP sentinel ranges, delayed-gate packet counts, Paradox default code page, buffer-pool limits, and Unicode Delphi `Char` ABI layout.
- GameCenter: added an injectable active `DataBackUp` task/manager service and regression suite. It models scheduling, target naming, result counts, and manager serialization; production GMain wiring, VCLZip, and filesystem adapters remain host work. DBServer Human Export likewise lacks a production runtime/database composition root and remains unintegrated.

Wave 19 focused Release validators and strict builds passed for the changed slices. The integrated Release build matrix passed for Foundation, LoginSrv, MakeGameLogin, MicroServer, SelGate, TcpListServer, ClientControls, ClientActor.Core, GameCenter, DBServer settings, and RunGate blacklist; each reported zero warnings and errors. `StagedPortableAudit` continues to pass with 16 existing warnings and zero errors. The stale `manifest_057` TVarInfo assertion was corrected to match Delphi 10.3 `-$Z1` layout; manifest 057 now passes. No Pascal files or BASS projects were modified or built.

Notable integration limits remain: LoginGate configuration and IP filtering require a production `ILoginGateHost` composition; MakeGameLogin's recovered handlers and integration settings lack a production main-form/config loader; PlayScn's new locked-selection contract has no production actor-source adapter; WinSock2 and `SDK.pas` are still partial ports. These are explicit host or coverage boundaries, not completed application wiring.
