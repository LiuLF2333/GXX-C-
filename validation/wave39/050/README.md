# Wave 39 / 050 - UserCmds parsing, dispatch, and persistence parity

This validator compares `staged/M2Engine/UserCmds.cs` and the command-routing
slice in `staged/M2Engine/HandleCommands.cs` with Delphi `M2Engine/UserCmds.pas`,
`M2Engine/HandleCommands.pas`, and the Unicode `HUtil32.GetValidStr3` overload.
It is an independent Release executable targeting `net10.0`, has nullable
analysis and `TreatWarningsAsErrors=true`, references no packages, and uses
fake `IUserCommandRuntime` and `IHandleCommandsHost` implementations. It never
opens a network connection or touches production configuration.

## Parity repairs in `UserCmds.cs`

- `LoadFromFile` now clears commands and `RecordCount` before checking or
  reading the file. It reads and decodes the whole file before replacing the
  list, so a read or decoding failure leaves the list empty rather than
  retaining stale or partially parsed commands.
- File decoding follows the Delphi RTL BOM order: UTF-8, UTF-16LE, then
  UTF-16BE; otherwise the supplied/default legacy encoding is used. UTF-8 is
  strict. UTF-16 ignores an odd trailing byte only when at least one complete
  code unit exists, rejects a one-byte payload, and copies raw UTF-16 code
  units. UTF-32 is not recognized as a BOM encoding. BOM-less UTF-8 is not
  sniffed.
- Text is split on CRLF, LF, and CR without creating an extra record after a
  trailing line break. Only a semicolon in column one starts a comment.
  Command and index fields use `HUtil32.GetValidStr3` whitespace rules: only
  ASCII space and tab separate fields, leading separator runs are discarded,
  and an all-separator remainder remains in the destination field.
- Index parsing mirrors `SysUtils.StrToIntDef` / `System._ValLong`: leading
  ASCII spaces only, an optional single sign before the radix prefix, decimal
  and `$`/`0x`/`0X`/`x`/`X` hexadecimal forms, 32-bit wrapping hexadecimal
  accumulation, decimal overflow fallback, and NUL termination after at least
  one digit. Load still rejects any negative result.
- Name lookup, `Find`, and `Delete` use Delphi `CompareText` semantics:
  ordinal UTF-16 comparison with ASCII `a-z` folding only. Embedded NUL stays
  in command names and affects length; non-ASCII letters stay distinct under
  all cultures, including Turkish. Null C# command arguments normalize to the
  empty command name, which `Add` also stores as an empty name.
- `SaveToFile` writes `name`, tab, invariant decimal index, and CRLF for every
  row, then writes the encoding preamble (when present) and encoded text. It
  uses a fresh default encoding, matching the new `TStringList` in Delphi, and
  never creates a missing directory. File creation/truncation happens before
  encoding, and save exceptions propagate.
- Both `GotoLable` overloads keep the Delphi order: reject a negative index or
  nil runtime, reject a null play object only when dispatch will occur, reset
  the script goto count, then call `@UserCmd<index>` with `False`. The bool
  overload returns true only after both callbacks complete; callback
  exceptions propagate unchanged.

## Dispatch, permissions, and exception boundaries

- `UserCmds.pas` contains no administrator or permission checks. Its two
  `GotoLable` overloads only check `Index >= 0` and `g_FunctionNPC <> nil`.
- `HandleCommands.pas` routes in this order: empty input, pending password,
  non-`@` chat, parse and publish input parameters, permission-gated built-in
  commands, `g_UserCmds.GotoLable` fallback, plugin hook, then permission
  denied. The UserCmd fallback is outside all built-in permission blocks, so
  low-permission players still reach it. Built-in denial paths consume their
  own commands through `Exit`; that ownership belongs to the host.
- Only a successful UserCmd dispatch clears `g_sInputParam0..6` and
  `g_sInputParams`. Plugin success, built-in success, and final denial do not
  clear them.
- The whole Delphi command body catches `Exception`, logs current `sData` and
  the exception message, and swallows the exception. An exception from the
  logger itself is outside that handler and propagates. The optional
  `IHandleCommandsExceptionContext` mirrors handlers that mutate local `sData`
  before failure.

## Coverage

The validator anchors the reviewed Delphi/RTL source rules, then exercises:

- all `_ValLong` valid/invalid vectors, 32-bit hex wrapping, decimal overflow,
  explicit fallback, NUL termination, signs, whitespace classes, and malformed
  prefixes;
- UTF-8 BOM strict failures, BOM-less default decoding, UTF-16LE/BE, odd tails,
  one-byte payload errors, unpaired raw UTF-16 units, untouched UTF-32 BOMs,
  mixed line endings, trailing line breaks, comments, separators, and NULs;
- null/empty names, duplicates, negative indexes, first-match deletion,
  mutation counters, range errors, Turkish culture behavior, and non-ASCII
  case distinctions;
- fake-runtime dispatch ordering, exact labels/flags, null play objects, nil
  runtime, negative indexes, bool returns, and reset/goto exceptions;
- fake-host dispatch order, password and chat branches, built-in permission
  consumption, low-permission UserCmd fallback, plugin fallback, parameter
  capture, clear behavior, every caught exception stage, logger propagation,
  and exception-context input rewriting;
- exact save bytes for ASCII, UTF-8 with/without BOM, UTF-16LE/BE, empty lists,
  fresh default encoding after BOM load, embedded NUL, extreme integers,
  missing directories, and truncation before encoding failure.

## Verification

Run from the `CSharpPort` directory:

```powershell
dotnet build validation/wave39/050/UserCommandParity.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
dotnet run --project validation/wave39/050/UserCommandParity.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Verified result:

```text
Wave 39/050 UserCmds parity checks passed (fake host/runtime).
```

The Release build reports `0` warnings and `0` errors. Existing validators
`wave9/017`, `wave13/manifest_068`, `wave34/006`, and
`npc_interaction_behavior` also pass with their build artifacts redirected
under `validation/wave39/050/artifacts/`.

## Remaining boundaries

- Delphi `TStrings.LoadFromStream` switches to a `TStreamReader` path for
  files at least `$15000000` bytes. The C# loader intentionally uses one
  whole-file decode path and does not model that huge-file split.
- `UserCmds.cs` is a data/dispatch slice. Production wiring from
  `IHandleCommandsHost.TryRunUserCommand` to a `TUserCmds` instance, built-in
  permission thresholds, GM red-message rewriting, and script/NPC execution
  are host responsibilities and are not present in this validator's fake host.
- Exception category names are .NET exceptions (`DecoderFallbackException`,
  `EncoderFallbackException`, `DirectoryNotFoundException`) rather than
  Delphi classes such as `EEncodingError`; propagation order, list state, and
  swallowed-vs-unhandled boundaries are what the validator enforces.
- The default legacy encoding uses the Windows active code page through
  `CodePagesEncodingProvider`, or Latin-1 on non-Windows hosts. Exact Win32
  best-fit mappings for every invalid byte in every installed ANSI code page
  are not exhaustively compared.
