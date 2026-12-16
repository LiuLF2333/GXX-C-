# Wave 35 / 047 — OnlineMsg independent combo-search review

Independently reviewed the Wave 35/037 `OnlineMsgForm` changes against `M2Engine/Forms/OnlineMsg.pas`, its DFM, Embarcadero VCL source, and the Win32 combo-box control.

The initialization error-boundary change is supported by the source. `TfrmOnlineMsg.FormCreate` calls `TStringList.LoadFromFile` or `SaveToFile` without a local exception handler. The managed constructor now allows those operations to propagate I/O and access failures. No contrary source behavior was found.

The case-insensitive exact-match intent is also supported. Delphi 37's `TCustomComboBoxStrings.IndexOf` calls `CB_FINDSTRINGEXACT` with `WPARAM(-1)`. Windows documents that message as case-insensitive, exact-length matching and as searching from the first item when the start index is -1. The C# loop likewise returns the first exact-length case-insensitive entry, so duplicate ordering is preserved.

One Unicode edge remains between the current managed comparison and the native control. A temporary Win32 combo-box probe on this host found that `CB_FINDSTRINGEXACT` matches U+212A KELVIN SIGN (`K`) against `k`, while `.NET StringComparison.OrdinalIgnoreCase` reports them as different. Ordinary casing variants and Greek sigma/final-sigma matched in both. The probe ran under the host's Windows locale, so it does not establish identical behavior under every system locale. If strict native parity is required for arbitrary Unicode message text, query the combo box with `CB_FINDSTRINGEXACT` or add locale-sensitive cases before choosing an equivalent managed comparer.

Validation rerun from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/037/OnlineMsgBoundaries.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave9/053/Wave9_053.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_048/Manifest048.Check.csproj -c Release -p:NuGetAudit=false
```

All three passed. This was a read-only review of production sources. It did not send a message, access production configuration, or alter the OnlineMsg implementation.

The local VCL implementation inspected was `C:\Program Files (x86)\Embarcadero\Studio\37.0\source\vcl\Vcl.StdCtrls.pas`. Windows message semantics are documented in [Microsoft's `CB_FINDSTRINGEXACT` reference](https://learn.microsoft.com/en-us/windows/win32/controls/cb-findstringexact).
