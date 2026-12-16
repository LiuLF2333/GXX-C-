# Wave 35 / 028 — MagicIntervalUtils signed hexadecimal parsing

Revisited the existing `validation/wave31/013` audit for `MagicIntervalUtils`. That check covered unsigned `$`-prefixed hexadecimal rows but did not cover the optional sign accepted by Delphi `StrToIntDef`.

A temporary Delphi 37.0 Win32 probe confirmed `$FFFFFFFF = -1`, `+$10 = 16`, `-$FFFFFFFF = 1`, `-$80000000 = Int32.MinValue`, and Delphi's C++ hexadecimal aliases `0x10`, `x10`, and `0X10`. The C# parser now accepts the same optional sign and aliases, reinterpreting 32-bit hex before applying the sign with unchecked Int32 negation. Negative parsed IDs and intervals continue to be rejected by the source's existing `>= 0` checks.

The focused Release check uses a temporary file and anchors `StrToIntDef` use in the Delphi load routine. It does not read production configuration or connect to runtime services.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/028/MagicIntervalSignedHex.Check.csproj -c Release -p:NuGetAudit=false
```
