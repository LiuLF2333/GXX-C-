# Wave 38 / 014 - GroupItems trim, ExtractStrings, and integer parity

Compared `staged/M2Engine/GroupItems.cs` with `M2Engine/GroupItems.pas`, `M2Engine/M2Share.pas`, `Common/HUtil32.pas`, and Delphi's `System.SysUtils.Trim` / `StrToIntDef` / `System._ValLong` and `System.Classes.ExtractStrings` implementations.

Delphi trims the complete item-name, flags, rates, and values fields with `SysUtils.Trim`, which removes only edge code units in `U+0000..U+0020`, then calls `ExtractStrings(['|'], [], PChar(Trim(field)), TempList)`. For item names, `M2Share.TrimStringList` only deletes entries whose trimmed text is empty; it does not replace surviving entries with their trimmed text. `FillFlags` and `FillIntegers` do not call `TrimStringList`: pure-whitespace tokens stay in position and the integer parser returns its fallback zero. Flags compare each token with exactly `"1"`. Rates and values pass each token directly to `StrToIntDef` without per-token trimming.

For the fixed `['|'], []` configuration, `ExtractStrings` adds CR/LF to both the whitespace and separator sets, adds NUL/CR/LF/single-quote/double-quote to the separator set, and stops at the first embedded NUL because the input is a `PChar`. Quotes toggle quoting state, protect `|` and CR/LF inside quoted spans, and remain in the emitted token. `SplitDelimited` now mirrors this loop instead of splitting directly on `|`.

`GroupItems.pas` uses `SysUtils.StrToIntDef` for indices, counts, rates, and values. It does not call `HUtil32.Str_ToInt`. The C# parser now follows `System._ValLong`: it skips only leading ordinary spaces, accepts one optional sign before decimal or hexadecimal text, accepts `$`, `0x`/`0X`, and bare `x`/`X` hexadecimal prefixes, does not trim trailing whitespace, and stops at an embedded NUL as Delphi does. Hexadecimal input accumulates through a signed 32-bit result with unchecked sign negation, so `$80000000` is `Int32.MinValue` and `-$FFFFFFFF` is `1`. Decimal overflow returns the caller's fallback instead of applying `Str_ToInt`'s Int64-to-LongInt narrowing.

The production fix in `staged/M2Engine/GroupItems.cs` adds a Delphi-trim helper, an exact `ExtractStrings`-style delimiter scanner for the GroupItems configuration, and the direct `_ValLong` parser. Item names use whole-field Delphi trim, delimiter scanning, and trimmed-empty filtering without rewriting surviving tokens. Flags and integer fields use whole-field Delphi trim and delimiter scanning without per-token trimming or `TrimStringList`.

The focused validator checks the Delphi call sites and Common `<= ' '` conditions, invokes the private delimiter scanner, integer parser, and `FillIntegers` for direct boundary assertions, and loads synthetic `GroupItemList.txt` data through the production `GroupItems.LoadFromFile` path. It covers pipes, CR/LF separators, quoted pipes and line breaks, quote retention, unclosed and mid-token quotes, opposite quote characters nested inside a quoted span, embedded NUL truncation, trimmed-empty name deletion without rewriting, pure-whitespace integer tokens, ordinary and Unicode whitespace, representative control edges in `U+0000..U+0020` (including NUL, SOH, VT, and US), malformed entries, signs before `$`/`0x`/`x`, 32-bit hexadecimal bit patterns, signed decimal boundaries, decimal overflow fallbacks, and trailing-whitespace rejection.

The end-to-end `GroupItemList.txt` fixture is explicitly UTF-8 and exercises the host-supplied `TextEncoding` contract. It does not represent Delphi's parameterless `TStringList.LoadFromFile` ANSI default or other code pages. Other uncovered boundaries are exhaustive `GetValidStr3` field-tokenization edge cases, host-owned skill-power INI parsing and byte narrowing, BOM handling, `SaveToFile` serialization, and a live M2Engine host.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave38/014/GroupItemsFillFlagsTrimParity.Check.csproj -c Release -p:NuGetAudit=false
```
