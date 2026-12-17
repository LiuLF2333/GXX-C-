# Wave 39 / 017 - HandleCommands parser, routing, and host-boundary parity

Compared `M2Engine/HandleCommands.pas`, the active Unicode
`Common/HUtil32.GetValidStr3`, and M2 callers against
`staged/M2Engine/HandleCommands.cs`.

## Source anchors

- `HandleCommands.pas:7404-7427` enters the routine's `try` block, computes
  `Length(sData)`, and returns immediately for `sData = ''`. Only after that does
  it inspect `m_boSetStoragePwd` and the other pending password states.
- `HandleCommands.pas:7429-7548` consumes pending password input before the
  `sData[1] <> '@'` test, and passes non-command text unchanged to
  `ProcessSayMsg(sData)`.
- `HandleCommands.pas:7549-7589` removes the leading `@`, extracts `sCmd` and
  `sParam1..sParam7` using `GetValidStr3(..., [' ', ':', ',', #9])`, saves
  `sTemp` immediately after `sCmd` is removed, and assigns only
  `g_sInputParam0..6` (`sCmd` plus `sParam1..sParam6`) and `g_sInputParams`
  (`sTemp`).
- `Common/HUtil32.pas:1255-1311` is the active Unicode `GetValidStr3`. It
  initializes `Dest := Str`, skips a leading delimiter run, returns the text
  after the first delimiter following a token, and leaves an all-delimiter
  string intact in `Dest` with an empty remainder.
- `HandleCommands.pas:8127-8147` is the GM red-message special case. It reads
  `sData[2]`, strips positions 1-2 with `Copy(sData, 3, ...)`, optionally
  truncates the resulting local `sData`, broadcasts it, and exits even when the
  throttle suppressed the broadcast.
- `HandleCommands.pas:8738-8744` shows `SendTopChatBoardMsg` replacing
  `sParam1` with the raw `sTemp` tail before truncation and dispatch.
- `HandleCommands.pas:9119-9130` clears the global parameters only after a
  successful `g_UserCmds.GotoLable(PlayObject, sCmd)`. Built-in and plugin
  `Exit` paths leave them assigned.
- `HandleCommands.pas:9133-9148` calls the plugin with original
  `sCmd`/`sParam1..sParam7` converted to `AnsiString`/`PAnsiChar`, emits the
  permission-denied message, and catches `Exception` while logging the current
  local `sData` plus `E.Message`.
- `ObjPlayer.pas:25833,25957` and `NpcActionCmd.pas:6891-6900` supply synthetic
  unlock commands, only nonempty chat lines, and a synchronous six-parameter
  `@...` command whose player flags are restored in `finally`.
- `M2Share.pas:3946,3977-3984` and `ObjNpc.pas:6257-6272` confirm the
  configurable GM red marker and the seven `g_sInputParam0..6` globals plus
  `g_sInputParams`.

## Production corrections

- **Original line for built-in dispatch:** `RawParameters` is Delphi's `sTemp`
  and has already consumed the first delimiter after the command name. A host
  therefore could not reproduce the GM red check and `Copy(sData, 3, ...)` from
  `ParsedUserCommand` alone. `ParsedUserCommand.OriginalInput` now carries the
  exact input line, including that delimiter, embedded NUL, and discarded
  leading separators.
- **Exception logging after local `sData` mutation:** Delphi's catch block logs
  local `sData`, which is normally the original line but is replaced in the GM
  red broadcast branch before broadcasting. The optional
  `IHandleCommandsExceptionContext` hook lets a host that owns that mutation
  return the current stripped/truncated buffer; otherwise logging keeps the
  original input fallback without breaking existing host implementations.
- **Script global projection:** `ParsedUserCommand.ScriptInputParameters`
  explicitly exposes `g_sInputParam0..6` (`Name` plus `Parameter1..6`).
  `Parameters` remains `sParam1..sParam7` for built-ins and the plugin, making
  clear that `Parameter7` is not a Delphi script global.
- **Case semantics:** `HandleCommands.CommandNamesEqual` implements Delphi
  `CompareText`/`SameText` as ordinal UTF-16 comparison with ASCII-only folding.
  Host dispatch and UserCmd matching can use it without changing the original
  spelling seen by script globals, plugins, and permission-denied messages.
  Non-ASCII case pairs, multi-character folds, and embedded-NUL length
  differences do not match.
- **Accurate record documentation:** The parser result is documented as `sCmd`,
  seven positional `sParam` fields, `sTemp`, and the original `sData`, rather
  than an ambiguous eight-positional-parameter count.

## Verified Delphi behavior

- Empty or null input returns before the pending password hook. Nonempty input
  reaches the pending password hook before the `@` test.
- Only ASCII space, colon, comma, and tab separate fields. Carriage return, line
  feed, vertical tab, NBSP, ideographic space, NUL, and UTF-16 surrogate pairs
  remain token data; no `.NET Trim()` normalization occurs.
- Repeated separators are skipped between fields, while an all-separator tail
  is retained in the corresponding field exactly as `GetValidStr3` does.
- Fields are extracted in `sParam1..sParam7` order. An eighth field stays only
  in `RawParameters`/`OriginalInput`.
- NUL does not terminate the managed parser. Native plugin `PAnsiChar` NUL
  truncation and ANSI conversion remain a host/native-bridge responsibility.
- Routing order is pending password, chat or parse, `SetInputParameters`,
  built-in, UserCmd, plugin, permission denial. `ClearInputParameters` runs only
  after a successful UserCmd result; built-in/plugin/denied/error paths retain
  assigned globals.
- Exceptions from pending handling, chat, global assignment, every dispatch
  stage, clearing, plugin, and denial are contained and logged. Exceptions from
  the catch-block context/logger are outside the original `try` and propagate.
- `ProcessUserLineMsg` performs no integer parsing or narrowing. `StrToIntDef`
  and `StrToInt64Def` calls, plus handler-specific narrowing to `Byte`, `Word`,
  or `LongWord`, remain inside host-owned built-in implementations. The
  validator confirms the common layer preserves out-of-range numeric text and
  `$`-hex spelling byte-for-byte.

## Validation

The validator includes an independent implementation of the active Unicode
`GetValidStr3` algorithm and compares it with `HandleCommands.ParseCommand`
over every suffix up to length five from an eight-character alphabet containing
letters, all four separators, NUL, and `@`. It also drives the staged production
code through a fake host that implements the optional exception context.

```powershell
dotnet run --project validation/wave39/017/HandleCommandsParity.Check.csproj `
  --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

## Remaining boundaries

- The 219 built-in command branches, permission thresholds, throttling state,
  localization, and world mutations remain in the host. This slice verifies
  their ordering and data contract, not each command body.
- The GM red host must implement `IHandleCommandsExceptionContext` to report
  the rewritten local `sData` if broadcasting throws; without it the callback
  intentionally falls back to the original line.
- Native plugin conversion through `AnsiString`/`PAnsiChar`, including embedded
  NUL truncation and lossy non-ANSI conversion, is outside this managed seam.
- Per-command `StrToIntDef`/`StrToInt64Def` parsing and narrowing are outside
  this slice; a future built-in dispatcher must reproduce the Delphi helpers at
  each call site.
