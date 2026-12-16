# Wave 35 / 034 — Global variable editor save-state behavior

Compared the implemented `GlobalVarEditSession` and WinForms shell with `uFrmGlobalVarEdit.pas` and its DFM.

Delphi's `strngrdVarSetEditText` enables `btnSave` only when `ACol = 1`; every other column enables `btnSaveDesc`. The staged session previously enabled description saving for column 2 only. Editing the name column now retains the edited name and also enables description saving. The integer parser accepts signed hexadecimal using Delphi `$` and C++-style `0x`, `x`, or `X` prefixes, and applies explicit unchecked 32-bit negation. Temporary Delphi Win32 probes confirmed prefix and whitespace handling, including `-$80000000` producing `Int32.MinValue`, `-$FFFFFFFF` producing `1`, and leading but not trailing whitespace being accepted.

The Release check uses a fake host. It covers edit-column button state, signed hexadecimal values, G-versus-A save semantics, description keys, and the Delphi behavior that the clear button becomes enabled for save even when the user declines confirmation. It does not open real configuration files or assert a complete application integration.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/034/GlobalVarEdit.Check.csproj -c Release -p:NuGetAudit=false
```
