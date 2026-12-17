# Wave 39 / 023 - M2UserMagic training, narrowing, and skill-state parity

`M2Engine/M2UserMagic.pas` does not exist in the Delphi tree. The audit therefore
compared `staged/M2Engine/M2UserMagic.cs` with the actual owning definitions and
call sites:

- `M2Definition.pas` (`TMagic` and `TUserMagic`), `Common/Grobal2.pas`
  (`TMagicAttr` and `TAbilityNG`), and `M2Server.cfg` (`-$B-`, `-$Q-`, `-$R-`,
  `-$Z1`)
- `ObjBase.pas` (`TrainSkillNG`, `TrainSkill`, `CheckMagicLevelup`,
  `sub_4C713C`, `AddItemSkill`, `DelItemSkill`, `IsTrainingSkill`)
- `ObjDummy.pas`, `HandleCommands.pas`, `NpcActionCmd.pas`, `ObjPlayer.pas`,
  and `ObjHero.pas` (level cleanup, defaults, hotkeys, learning, ownership)
- `UsrEngn.pas`, `LocalDB.pas`, and `M2Share.pas` (persistence fields, zero
  initialization, and client projection)

The standalone validator links only the real staged `M2UserMagic.cs` and copies
those Delphi sources to its output directory for source-anchor checks.

## Production corrections

1. Preserved the Delphi widths and defaults: one-byte `TMagicAttr`, 16-entry
   `TrainLevel`/`MaxTrain` arrays, zero initialization of `TMagic`, and whole
   record copying for `TUserMagic` including `MagicInfo` identity and
   `boUsesItemAdd`.
2. Added explicit narrowing for assignments compiled with range and overflow
   checks disabled. This includes `Min(value, limit)` followed by unchecked
   Byte truncation, `Word` and enum truncation, and non-defense hotkeys assigned
   from signed integers.
3. Ported the training state machine with Delphi's short-circuit order and
   unchecked Int32 arithmetic: race `0/1/150` fast-train multiplication,
   `Random(3) + 1`, negative `MaxTrain` subtraction semantics, post-level
   `Word`/`Byte` hit-point comparison, and the heal-gauge side effect.
4. Kept the observable level-up order: subtract experience, increment
   `btLevel`, issue the 800 ms replacement update, recalculate abilities only
   for players and heroes, conditionally send `RM_SUBABILITY`, then execute
   `sub_4C713C`. A non-leveling training path issues the 3000 ms append update
   carrying the post-training state and `MakeWord(level, newLevel)`.
5. Added explicit failures before mutation for Delphi's unchecked
   `TrainLevel[16..255]` and `MaxTrain[16..255]` reads. Managed code does not
   reinterpret adjacent memory as those out-of-bounds source reads.
6. Added source-backed creation and state policies for player/hero book
   learning, item-added skills, command hotkey defaults and toggles,
   `IsTrainingSkill`'s widened `Word`-to-`Integer` comparison, the
   `boUsesItemAdd` ownership flag, and player-only item-skill removal.

## Validation coverage

The Release validator checks:

- source anchors, field/property types, enum storage, defaults, and clone
  behavior;
- dummy level cleanup across `0..15` and `16..255`, plus invalid-looking
  null-record boundaries;
- signed-to-Word/Byte/enum truncation, including `Min(Level, 255)` and
  `Min(100, nNewLevel)` with negative and extreme inputs;
- training gate order, unread properties on short-circuit branches, slot 15,
  slot 16 failure, race `150`, and fast-train Int32 overflow;
- non-leveling and leveling `TrainSkillNG` transitions, 800/3000 ms payload
  fields, `PackedLevels`, suppression of the outer delay on level-up, and
  callback failure ordering;
- negative and extreme `MaxTrain`, exact threshold behavior, ability
  recalculation order, `m_btHitPoint: Word` versus `btOldHitPoint: Byte`
  comparison, and heal-gauge visibility rules;
- learned/item-added defaults, `wMagIdx` lookup independent of `MagicInfo`,
  duplicate suppression, item-skill removal eligibility, and key toggles.

## Run

From the `CSharpPort` root:

```powershell
dotnet run --project validation/wave39/023/M2UserMagicParity.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected output:

```text
Wave 39 / 023 M2UserMagic parity checks passed.
```

## Remaining boundaries

- This write scope adds policies and their host contract but does not wire them
  into `ObjBase.cs`, `ObjPlayer.cs`, `ObjHero.cs`, or the duplicate local loop
  in `ObjDummy.cs`. `IUserMagicTrainingHost` owns the real actor state,
  `RecalcAbilitys`, `SendSubAbility`, decimal magic-attribute formatting, and
  message-queue behavior.
- The host must implement `SendDelayMsg`/`SendUpdateDelayMsg` semantics:
  the 3000 ms path appends, while the 800 ms path removes queued updates with
  the same ident (`RM_MAGIC_LVEXP`) and magic id before appending. Delphi's
  offline, dummy, and ghost delivery suppression is host-owned and is not
  simulated by the pure policy.
- Delphi reads out-of-bounds array memory with range checks disabled; those
  states can read unrelated memory or raise an access violation. The managed
  policy instead throws `InvalidOperationException` before state mutation.
- ANSI `ShortString`, native record packing, Win32 Boolean/enum ABI layout, and
  `UserMagicToClientMagic` wire conversion remain codec/serialization
  responsibilities rather than properties of this managed model.
- `Random(3)` is injected. A provider returning outside `0..2` is treated as a
  contract violation and throws before training state changes.
- Delphi `New(TUserMagic)` leaves storage uninitialized until each caller sets
  all fields. Managed objects start from deterministic zero values; the covered
  creation factories model the reachable paths that assign every field.
