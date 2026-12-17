# Wave 39 / 045 - PluginManager parity validator

This directory is an isolated Release validator for the managed port of
`GameOfGeeM2/M2Engine/PluginManager.pas`.

The project compiles the production sources directly rather than test copies:

- `staged/M2Engine/PluginInterface.cs`
- `staged/M2Engine/PluginManager.cs`
- `validation/wave39/045/Program.cs`

It targets `net10.0`, enables `Nullable`, and sets
`TreatWarningsAsErrors=true`. No production host or native plugin is required.

## Run

```powershell
dotnet run --project validation/wave39/045/PluginManager.Wave39.Check.csproj -c Release -p:NuGetAudit=false
```

The validator uses `FakeRuntime`, `FakeAppFunctionTable`, `FakeNativeLibrary`,
and `FakeManagedPlugin`. It creates and removes only temporary fixture
directories under `Path.GetTempPath()`.

## Delphi Anchors And Parity Fixes

| Area | Delphi source | C# source | Contract checked |
| --- | --- | --- | --- |
| ABI and ANSI strings | `PluginInterface.pas:77-111`; `PluginManager.pas:921-955`, `1030-1059` | `PluginManager.cs:164-238`, `1155-1181` | `TScriptCmdParam` field order/offsets, CP936 bytes, non-null NUL-terminated strings for non-empty values, null `PAnsiChar` for empty/absent values, and object handles passed as `IntPtr` values. |
| Plugin description | `PluginManager.pas:1928-1939`, `2286-2356`, `2421-2427` | `PluginManager.cs:527-548`, `587-590` | The fixed 400-byte zero-filled buffer is decoded up to its first NUL; the returned description length is ignored and access is bounded to 400 bytes. |
| `PlugList.txt` parsing | `PluginManager.pas:2277-2377` | `PluginManager.cs:920-955`, `1063-1101` | Legacy-encoding line reads, Delphi whitespace trimming (`<= U+0020` only), comment/blank skipping, immediate per-line load, missing-file handling, and no unintended retry of an old failed entry on a later scan. |
| Registration, lookup, menus | `PluginManager.pas:501-538`, `588-647` | `PluginManager.cs:462-500`, `836-918` | 500-code base ranges, manager/list snapshots, `Remove` detaches ownership without forcing disposal, and a menu whose parent is not registered under the same plugin falls back to the root list. |
| Lifecycle and unload | `PluginManager.pas:385-499`, `588-604` | `PluginManager.cs:663-800`, `891-912`, `1441-1472` | Detach before `UnInit`, then module/release/table/managed/menu cleanup, each step isolated so one exception cannot skip later steps. Repeated dispose and reentrant `UnLoad`/`Dispose` are idempotent; `Clear` drains plugins registered reentrantly. |
| Callback reentrancy and ref values | `PluginManager.pas:867-1073`, `1259-1300`, `1626-1731` | `PluginManager.cs:1109-1356` | Dispatch uses a snapshot and skips plugins detached by an earlier callback. A throwing action hook preserves `sendNpcSay`/`shouldBreak` writes. Handled-message short-circuiting follows the Delphi try/except structure, including skipping hook-less plugins after a throwing hook left `boReturn` set. |
| Concurrent load and dispose | `PluginManager.pas:2379-2446` (single-threaded) | `PluginManager.cs:836-1046` | A per-entry `Loading` claim prevents duplicate table creation/init for one index. Disposing during table creation cancels commit and disposes the created table exactly once. |

## Minimal Test Groups And Expected Values

1. **ABI and CP936 encoding** (`Program.cs:28`): checks natural pointer/integer
   layout for the current process (Win32 Delphi layout is 136 bytes), object
   handle translation, and fixed CP936 fixtures: `战士` = `D5 BD CA BF`,
   `法师` = `B7 A8 CA A6`, `条件` = `CC F5 BC FE`, and `\u3000` = `A1 A1`.
2. **Fixed description decoding** (`Program.cs:70`): a 400-byte buffer stops at
   the first NUL, a zero buffer returns `""`, and a full 400-byte non-NUL buffer
   returns exactly 400 characters without overrun.
3. **NPC commands and native parameters** (`Program.cs:91`): plugin base codes
   are `0` and `500`; condition return `3` maps to `2003` and action return `6`
   maps to `2506`; callback-local codes are `3` and `6`; raw/parsed empty slots
   are null pointers while CP936 strings end in NUL; numeric values map to
   slots 1 and 8; a throwing action hook returns `false` while keeping
   `sendNpcSay=true` and `shouldBreak=true`.
4. **PlugList parsing and immediate loading** (`Program.cs:222`): CP936 input
   produces `战士.dll`, `\u3000space.dll`, and `missing.dll`; NBSP
   (`\u00A0`) is preserved; only existing files request tables (2 calls, all
   disposed once) with feature flag `-1`; a second scan creates one new table
   (total `2`) and does not retry the old failed entry.
5. **Menu registration fallback** (`Program.cs:289`): an unregistered parent
   falls back to root, later child additions find the registered parent, and
   depth-first rendering yields `A`, indented `D`, `B`, indented `C` with one
   leading line break per item.
6. **Callback reentrancy and Remove** (`Program.cs:323`): a callback removing
   the next plugin produces `A`, `C` and skips `B`; `Remove` leaves the managed
   plugin undisposed until explicit disposal; a detached single-hook plugin
   still serves its hook until disposal; `Clear` disposes a reentrantly added
   replacement; disposing an uninitialized pending plugin detaches it.
7. **Message dispatch** (`Program.cs:431`): `ProcessMsgBegin` stops after `b1`
   when handled; `ProcessMsgEnd` logging `e1`, throwing after setting handled,
   then calling `e2` yields `e1, e2`; `DummyObjectRunBegin` stops after `d1`;
   `BaseObjectProcessMsg` stops after `p1`; a throwing `BaseObjectProcessMsg`
   hook that set its local return still reaches the next assigned hook after a
   hook-less plugin; `UserCommand` stops after `u1, u2`.
8. **Dispose and unload isolation** (`Program.cs:570`): cleanup events are
   exactly `uninit, release, table, menus` once each even when every callback
   throws; reentrant `Unload`/`Dispose` inside `UnInit` does not duplicate any
   step; a throwing managed `Dispose` still clears hooks/menus; a failed
   embedded registration releases its table and module and removes the plugin.
9. **Concurrent LoadPlugin and Dispose** (`Program.cs:726`): a concurrent load
   of the same index returns `null`, performs one table creation, and disposes
   it once; manager disposal while table creation is gated leaves `Count=0`
   and disposes the late table once without attaching a plugin.

## Fake Host Coverage

- `FakeRuntime` supplies the callback-table factory, logging, legacy encoding,
  embedded-plugin hook, and menu-removal bridge. It records feature flags and
  can inject table/menu cleanup exceptions.
- `FakeNativeLibrary` models module identity and export misses. It does not
  execute native code; on x64, `M2PluginAbi.EnsureSupportedProcessArchitecture`
  rejects file-backed native load as intended, and the failed-load cleanup is
  still exercised.
- `FakeAppFunctionTable` supplies a synthetic pointer, size, CRC, and idempotent
  disposal observation.
- `FakeManagedPlugin` drives hooks, ref outputs, exceptions, and managed
  disposal. `AddEmbeddedPlugin` also exercises host-supplied `UnInit` and
  `releaseModule` cleanup ordering without a DLL.

## Remaining Boundaries

- The real Delphi `TAppFuncDef` and Win32 `stdcall` ABI are Win32-only
  (`PluginInterface.cs:10-24`). A 64-bit process must reject file-backed native
  plugins before loading them; this validator runs the managed paths on the
  current 64-bit host and verifies the fail-closed cleanup path.
- The host adapter must create the exact `TAppFuncDef` memory/CRC/thunks, place
  the plugin identity in `PluginID`, and implement resource-backed
  `MemoryModuleEx` loading. `PluginManager.cs` only calls the supplied
  `IPluginRuntime`/`IPluginNativeLibrary` abstractions.
- Successful native `Init`/`UnInit`/hook calls, real DLL exports, SNI, VCL menu
  objects, and deliberate native access violations are not reproducible in
  pure managed fixtures. The validator covers the same sequencing through
  host-initialized embedded plugins and failed module loads.
- Hook command/parameter strings and plugin descriptions use
  `IPluginRuntime.LegacyEncoding`; the host must inject the engine's ANSI code
  page (CP936 for this source tree). Supplying UTF-8 or another fallback
  changes both `PlugList.txt` and native string bytes.
- Callback invocation is not serialized and does not hold a native-module
  lifetime lease across the call. A host must quiesce engine worker threads
  before disposing/unloading a native plugin; reentrant managed dispatch is
  safe, but concurrently unloading a native module while its hook executes can
  still fault.
- Menu additions are host/UI-thread operations; the optional VCL bridge is
  represented only by `IPluginMenuRuntime`.
- Path resolution intentionally adds containment and reparse-point checks in
  `TryResolveConfiguredPluginPath` (`PluginManager.cs:1063-1101`). It rejects
  rooted entries, `..` traversal, and symlink/junction components, and treats
  a whitespace-only entry (including U+3000-only) as invalid. Raw Delphi
  concatenation had no such policy.
- Callback iteration uses a snapshot plus a membership check. This avoids the
  Delphi live-`TList` index shift when a callback removes itself, and `Clear`
  drains reentrant additions instead of orphaning them.
