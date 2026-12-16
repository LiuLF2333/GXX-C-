# Wave 35 / 040 — FSrvValue numeric boundaries

Compared `M2Engine/Forms/FSrvValue.pas` and its DFM with `staged/M2Engine/Forms/FSrvValue.cs`. The review also read the shared `TSpinEditEx` implementation as a read-only dependency to establish how `MinValue` and `MaxValue` are interpreted.

The live M2 setting `g_dwMonLimit` starts at 30 in `M2Share.pas`, while `ButtonDefaultClick` intentionally sets it to 10. The C# settings projection incorrectly initialized this live value to 10. It now starts at 30 and keeps 10 for the dialog's explicit reset operation. Resetting from 30 changes the numeric control while Delphi's `boOpened` guard is active, so the save button becomes enabled. The existing port_079 test had asserted that this operation left the dialog clean. Its assertion now reflects the source sequence and the declared initial value.

Several DFM edits declare `MinValue = 0` and `MaxValue = 0`. `TSpinEditEx.CheckValue` treats equal bounds as unbounded and `GetValue` parses an `Int32`. The C# `NumericUpDown` controls had a zero minimum, rejecting inputs the Delphi controls permit. Their lower bound is now `Int32.MinValue`. Controls with explicit non-equal Delphi bounds keep those bounds. For the five dialog callbacks assigning a signed result to `LongWord` globals, the C# projection now preserves the low 32 bits for negative values.

The focused Release check anchors these observations to the Pascal source, M2Share declaration, DFM, and shared spin-edit source. It uses an in-memory host only and exercises initial/reset values, negative inputs, LongWord bit representation, and explicit control limits.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/040/FSrvValue.Check.csproj -c Release -p:NuGetAudit=false
```

Related checks are `validation/port_079/FSrvValue.Check.csproj` and `validation/wave13/manifest_045/Manifest045.Check.csproj`. This remains a form/settings slice. It does not prove integration with a running M2Server or its live configuration.
