# Wave 35 / 049 — custom monster Delphi integer formats

Compared `MonsterIniDocument.ReadInt32` with the `TIniFileEx.ReadInteger` call sites in `uCustomMonsterUtils.pas` and the shared `Common/IniFilesEx.pas` implementation. Delphi rewrites a leading `0x`/`0X` prefix, then calls `StrToIntDef`, which also accepts `$`, `x`/`X`, and optional signs. The C# reader previously recognized only unsigned `0x`/`0X` and otherwise fell back to decimal parsing.

The reader now accepts signed `$`, `0x`/`0X`, and `x`/`X` hexadecimal values. It retains Delphi's 32-bit bit-pattern interpretation and unchecked sign application, including `$FFFFFFFF` → `-1`, `-$FFFFFFFF` → `1`, and `-$80000000` → `Int32.MinValue`. Leading characters through U+0020 are accepted; trailing whitespace, malformed values, and values wider than 32 bits use the supplied fallback. Decimal `Int32.MinValue` remains valid.

The focused Release project compiles with overflow checking enabled. It verifies the source call path, prefixes, signs, boundary values, decimal and hexadecimal overflow, whitespace, fallbacks, and Boolean reads. It uses an in-memory `MonsterIniDocument` and does not open game configuration.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/049/CustomMonsterIntegerFormats.Check.csproj -c Release -p:NuGetAudit=false
```
