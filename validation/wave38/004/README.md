# Wave 38 / 004 - AttackSabukWall trim and ItemEffects integer parity

Compared `staged/M2Engine/Forms/AttackSabukWallConfig.cs` with
`M2Engine/Forms/AttackSabukWallConfig.pas`, and
`staged/M2Engine/ItemEffects.cs` with `M2Engine/ItemEffects.pas`.

Delphi's `SysUtils.Trim(EditGuildName.Text)` in `ButtonOKClick` removes only
edge UTF-16 code units at or below `U+0020`. It retains wider Unicode
whitespace such as NBSP (`U+00A0`) and EM SPACE (`U+2003`), while removing
edge controls. .NET `string.Trim()` does the reverse for those categories.

`ItemEffects.pas` passes raw `GetValidStr3` tokens to `StrToIntDef` for all 42
numeric columns. Delphi `SysUtils.StrToIntDef` uses `Val`, which skips only
leading ordinary spaces (`U+0020`), rejects trailing characters and non-space
padding, and accepts signed decimal plus `$`, `0x`, `0X`, `x`, and `X`
hexadecimal forms. Hexadecimal values are evaluated as a full 32-bit bit
pattern before unchecked negation, so `-$FFFFFFFF` is `1`. The previous C#
implementation used .NET whitespace parsing/`Trim()` and rejected negative
hex magnitudes above `0x80000000`, producing different defaults and row
acceptance. Delphi `_ValLong` treats an embedded NUL after at least one digit
as a successful terminator, so `12\0tail` returns `12`; a NUL before the first
digit still fails.

The focused validator exercises the conversion boundary directly and through
`ItemEffects.LoadFromFile`, including signed hexadecimal negation, leading
and trailing Unicode padding, vertical-tab padding, and fallback values. It
also covers decimal/hexadecimal NUL termination and NUL before the first digit,
and submits the real WinForms dialog against a capture host to verify the guild
lookup string at the production `ButtonOKClick` boundary.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave38/004/DelphiTrimIntegerParity.Check.csproj -c Release -p:NuGetAudit=false
```
