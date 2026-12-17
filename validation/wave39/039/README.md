# Wave 39 / 039 - ObjNpc Lifecycle Parity

Standalone Release validation for the `ObjNpc.pas` lifecycle slice added to
`staged/M2Engine/ObjNpc.cs`. The production change is intentionally limited to that
file; this directory contains only the fake-host validator project and its notes.

## Delphi References

- `M2Engine/ObjNpc.pas:5879-6020`: `TNormNpc` constructor/destructor, select-label list.
- `M2Engine/ObjNpc.pas:3071-3180`: `TMerchant` constructor defaults and teardown.
- `M2Engine/ObjNpc.pas:4164-4195`: exact `TMerchant.ClearScript` flag list.
- `M2Engine/ObjNpc.pas:4383-4458`: `TNormNpc.ClearScript`, `Destroy`, and `Click`.
- `M2Engine/ObjNpc.pas:9263-9573`: `TNormNpc.GotoLable` association, fallback, last-label,
  and external-jump rules.
- `M2Engine/ObjNpc.pas:9575-9743`: script/icon load paths and `TNormNpc.Run` effigy,
  dynamic-name, and auto-color handling.
- `M2Engine/ObjNpc.pas:9789-9862`: NPC say, user message, menu, user-select, and custom
  message callbacks.
- `M2Engine/ObjNpc.pas:9864-9952`: initialization and NPC add-data load/save.
- `M2Engine/ObjNpc.pas:2087-2900`: `TMerchant.UserSelect` parsing, gates, trade dispatch,
  `@back`, plugin fallback, and parameter cleanup.
- `M2Engine/ObjNpc.pas:2901-3045`: `TMerchant.Run` timers, exception stage codes, fixed
  hide, and inherited-run suppression.
- `M2Engine/ObjNpc.pas:3180-3230`: merchant script/icon naming, including `IsAddMapName`
  and `m_boFB`.
- `M2Engine/LocalDB.pas:7800-7827`: reload ghosting and player NPC/ITEMBOX cleanup.
- `M2Engine/UsrEngn.pas:9014-9110`: merchant/normal reload behavior.
- `M2Engine/NpcCommon.pas:93-101,1892-1965`: `@back`, `@main`, process commands, and
  the `@@getmarry`/`@@getmaster` entries.
- `M2Engine/M2Definition.pas:13-19`: `POISON_*` and `STATE_*` auto-color indices.
- `Common/HUtil32.pas:1523,2142`: `GetValidStr3_Ex` and `CompareLStr` semantics.

## Implemented Parity

- Constructor defaults and independent tick sampling match Delphi: two reads for a
  normal NPC, four reads for a merchant, while a null host uses zero without reading.
- Add-data initialization, custom-NPC walk speed, initialization state, save, and
  idempotent disposal follow `TNormNpc.Initialize`, `LoadAddData`, `SaveAddData`, and
  `Destroy`.
- Quest, non-quest, and merchant script/icon requests use the Delphi directories,
  name/map suffix rules, `IsFb` override, `IsAddMapName`, and callback ordering.
- `TMerchant.ClearScript` clears the exact 27 historical flags and preserves the four
  Delphi-omitted flags (`SendMessage`, `UpgradeNew`, `ArmRemoveStone`, `IsFb`) plus
  add-data and blocked labels.
- Merchant reload skips ghosts, unchanged files reload only the icon, changed files call
  `ClearScript` before `LoadNpcScript`, and reload cleanup ghosts only `ListFlag = -1`
  merchants before clearing player `CurrentNpc`/`ItemBoxNpc`.
- `TNormNpc.Run` clears `Master`, handles effigy expiry/countdown, dynamic global names,
  and the eight-state auto-color mask. `TMerchant.Run` preserves separate tick reads,
  exception stage codes `0/1/3`, fixed-hide transitions (`Disappear`, `Turn`, `Hit`),
  and suppression of inherited run while fixed hidden.
- `GotoLable` stale-association cleanup, `@main` P-variable clearing, current-script and
  eligible-script fallback, special-global ownership, external-jump gating, and
  `LastLabel` updates match Delphi. A selected script survives a missing target label
  with its script/NPC association intact, and returns `false` without executing.
- `SameText`/`CompareLStr` use Delphi ASCII folding rather than .NET full Unicode case
  folding. `GetValidStr3_Ex` parsing drops leading CR dividers and separates the first
  label while preserving the payload.
- `Click`, inherited `UserSelect`, `@HeroMap`, `@back`, and merchant selection route
  script jumps through the lifecycle host. Merchant selection preserves blocked-prefix
  behavior and the Mission `GotoLable` override, parses `@@` parenthesized labels,
  captures `@FOUNDRYITEM_`/`@SHOWITEM_` item names, applies MessageBox fallback, and
  clears all script parameters only after a normal path.
- Trade command gates and modes map to the Delphi `TMerchant.UserSelect` switch.
  Delphi's `nNF_GetMarry` and `nNF_GetMaster` branches both call `GetBackupgWeapon` in
  the source; the dispatcher preserves that quirk while retaining the original label in
  `NpcTradeCommand`.
- `@back` installs `@main` only when no parent exists; `@@rmst`/`@@useitemname` prefix
  branches bypass the plugin hook; unknown labels reach `PluginUserSelect`; preset
  process commands do not.
- `SendNpcSay` enforces use-NPC and offline/dummy gates, assigns `ItemBoxNpc` after
  expansion, refreshes jump labels, and uses mission-label or character-name prefixes.
  User messages, menu boxes, and custom-message feature/filter/send-flag ordering match
  the Delphi callbacks.

## Fake-Host Validator

`Program.cs` compiles only `staged/M2Engine/ObjNpc.cs`, links the Delphi reference files
into the output for anchor checks, and uses `FakeHost`/`FakePlayer` implementations of
`INpcLifecycleHost`, `INpcDialogueHost`, and `INpcDialoguePlayer`. It verifies callback
order, tick reads, persistent flags, exception stage codes, reload messages, dialogue
associations, trade dispatch, and both null-host and disposed-NPC boundaries.

The project sets `TreatWarningsAsErrors=true`, `Nullable=enable`, and
`LangVersion=latest`.

Run from `E:\GxxSource\GameOfGeeM2\CSharpPort`:

```powershell
dotnet run --project validation\wave39\039\ObjNpcLifecycleParity.Check.csproj -c Release -p:NuGetAudit=false
```

Expected final line:

```text
Wave 39 / 039 ObjNpc lifecycle Release checks passed.
```

## Remaining Boundaries

- Full script execution remains host-owned: script-record lookup, nine script parameter
  parsing/execution, goto-loop throttling, conditions/actions, and complete line-variable
  expansion are represented by resolution and execution callbacks rather than an
  in-process interpreter.
- Merchant inventory, pricing, stock refill, upgrade records, repair/deal-gold/hero
  flows, and binary `RM_*` packet encoding remain outside this slice. `NpcTradeCommand`
  records the gated semantic command for the host. `@@InputInteger`, `@@InputString`,
  `m_NpcInputText`/`@InputBoxFilter`, and `@@copytoclipboard` input subflows are not
  modeled.
- `TMerchant.Run` random turning, `MapRandomMove`, and multi-point walking are omitted;
  fixed-hide visibility restoration and timer/exception ordering are covered.
- Castle references are host-supplied through `IsCastle`/`IsCastleUnderWar` instead of
  `g_CastleManager.InCastleWarArea` during `Initialize`. Mirror-map reload skips,
  script-created NPC reloads, database/CRC/global-config/plugin-manager integration, and
  full `TBaseObject` target cleanup in `MakeGhost` remain integration boundaries.
