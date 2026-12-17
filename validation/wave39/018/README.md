# Wave 39 task 018 - HandleNpcCmds parity audit

This standalone Release validator compares `staged/M2Engine/HandleNpcCmds.cs`
with `M2Engine/HandleNpcCmds.pas` and the related definitions it calls:

- `M2Engine/ObjNpc.pas`: `TQuestActionInfo`, `TQuestConditionInfo`,
  `TNormNpc.GetVarValue`, `GetLevelBaseObjectCondition`, and
  `GetLevelBaseObjectAction`.
- `M2Engine/NpcActionCmd.pas`: `ActionOfWhile`, `ActionOfBreak`,
  `ActionOfAddBatch`, and `ActionOfBatchDelay`.

It compiles only `HandleNpcCmds.cs`, the existing Wave 9/099 condition
dispatch policy, and an in-memory fake `INpcCommandHost`. No game server,
native plugin, database, network service, or real world object is used. The
only file read is the copied Delphi `HandleNpcCmds.pas` used for source-shape
checks.

## Corrected source mismatches

- The action entry now resets all ten string parameter globals to
  `string.Empty`, matching Delphi's `g_sNpcParam0..9 := ''` rather than
  leaving `null` entries after `Array.Clear`. New command records also start
  with ten empty raw/processed parameter slots instead of `null` strings.
- `ProcessParameters` now writes directly to the command record's fields via
  ref locals, matching Delphi's `var` arguments. It no longer fills the global
  `StringParameters`/`NumericParameters` slots during ordinary parameter
  expansion; Delphi fills those globals only through actions such as
  `PARAM1` and `BATCHDELAY`. Ref mutations made by the host before an
  exception now remain on the command record, as they do in Delphi.
- AND and OR condition loops capture the initial item count and index the live
  list, matching Delphi's `for I := 0 to ConditionList.Count - 1`. Action loops
  continue to observe `Count` dynamically, matching the Delphi `while` loops.
- The WHILE header now requires its registered action callback and never falls
  back to the plugin hook. Delphi invokes `ActionCmdArray[whileCode]` directly;
  body and ordinary unregistered actions retain the plugin fallback.
- WHILE header and body handlers now receive the same effective break outcome
  through both `ActionControl.Break` and the compatibility `BreakWhile` flag.
  `ActionOfWhile` writes the shared Delphi `boBreak` parameter to control loop
  exit, and `ActionOfBreak` inside the body restarts at the header without
  terminating the whole action list.
- `SendNpcSay` changed by a registered handler now remains visible to the
  caller if that handler throws, matching Delphi's direct `var boSendNpcSay`
  parameter. Plugin hooks still mutate a local copy first, so a throwing plugin
  hook does not commit `SendNpcSay`.

## Checks

The validator covers:

- Command-code capacity for the `1..999` registration range, ten fixed command
  and runtime parameter slots, empty/zero reset state, and batch-list clearing.
- Empty, ordinary AND, minimum-true-count, short-circuit, `TrueCount >= Count`
  reset, `TrueCount` mutation, null target, negation, and return-value rules.
- The intentional AND/OR dispatch difference: OR leaves a valid unassigned slot
  at its false accumulator without calling a plugin, while AND reaches the
  plugin when one exists. Out-of-range codes, plugin precedence, no-plugin
  behavior, and handler/plugin exception boundaries are checked separately.
- Condition and action parameter expansion: raw pass, optional second pass,
  stop-parsing flag, `VariableAttribute = 0` skipping, all ten slots, repeated
  expansion from `RawText`, ref mutations on host exceptions, and isolation
  from the action-global parameter slots.
- Live-list behavior: conditions ignore items appended during iteration, while
  ordinary action execution observes appended actions.
- Ordinary action dispatch, registered/plugin/no-plugin paths, missing target
  continuation with a false return, `Break`, ignored `BreakWhile`, `SendNpcSay`
  on success and exceptions, mutable action lists, and batch-list lifetime
  across actions and exceptions.
- WHILE scanning, missing `ENDWHILE`, target recomputation per header pass,
  body target/PlayObject reuse, header/body `Break` and `BreakWhile`, the
  strict `>` guard against `Max(gotoLimit * 5, 1000)`, registered header
  requirement, plugin body behavior, and handler logging boundaries.
- Unicode, Chinese text, spaces, tabs, and raw `<$...>`-looking variable text
  flowing through `label`, `CommandLine`, `RawText`, processed `Text`, and
  batch map names without trimming or transcoding by this runtime.
- Delphi source anchors for the command limit, 1..999 arrays, parameter-global
  resets, condition loops, direct WHILE header call, shared break variable, and
  loop guard.

## Remaining host and model boundaries

- `ResolveConditionTarget`, `ResolveActionTarget`, and `IsPlayerObject` stand
  in for `GetLevelBaseObjectCondition`, `GetLevelBaseObjectAction`, and
  `m_btRaceServer = RC_PLAYOBJECT`. World-object/hero/pet/master lookup remains
  host state.
- `ResolveRawVariable` and `ResolveVariable` stand in for the two
  `TNormNpc.GetVarValue` overloads, including `GetValNameValue`,
  `GetDynamicValue`, `GetLineVariableText`, `StrToInt64Def`, `<...>` tags, and
  any legacy encoding or culture decisions.
- The actual 1..999 condition/action implementations, `ADDBATCH`/`BATCHMOVE`
  effects, plugin ABI conversion (including `PAnsiChar`/Unicode marshalling),
  and `MainOutMessage` formatting remain host/plugin responsibilities.
- Script file decoding and label/parameter lexing are outside
  `HandleNpcCmds.pas`; its `QuestActionProcess` `sLabel` parameter is not used
  for control flow. The staged parser/executor owns those rules and currently
  rejects label-parameter syntax.
- Delphi action exception logs read `Npc.m_sLastLabel`; the C# diagnostic
  callback receives the executor label argument instead. A real host adapter
  must map that difference for label-parameter or non-canonical-case paths.
  Condition logs have no label argument and likewise rely on the NPC object.
- Delphi's `TConditionList.TrueCount` is a `Byte`; the managed model uses
  `int`, with the staged parser enforcing `0..255`.
- Delphi declares one process-global `g_BatchList`; the managed runtime keeps
  one list per runtime instance. A real server composition must share one
  runtime/state scope if it needs the original global behavior.
- A missing WHILE header target is an intentional fail-closed safety deviation.
  Delphi sets `Result := False`, increments `I`, and `Continue`s the outer
  `while True`, which resets `I` to the header and spins indefinitely. The C#
  runtime logs once and returns `false` immediately.

Run from the `CSharpPort` repository root:

```powershell
dotnet run --project validation/wave39/018/HandleNpcCmds.Wave39_018.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected final line:

```text
Wave39/018 HandleNpcCmds checks passed.
```
