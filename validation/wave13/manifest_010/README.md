# Wave 13 manifest 010

This strict Release validator compiles every staged candidate mapped to task `010`
in `validation/wave11/audit-assignments.json`, including both `Share.cs` paths.
It checks `Main.cs` against the real `DLoginDlg` header in `Client-HGE/DxComponent/GUI_Backup/Mir.GUI`,
the magnetic snap/message path, object-inspector selection and dispatch order,
`DxComponent/Share.cs` defaults, clipboard stream behavior, and the separate IP
helpers in `Common/Share.cs`.

Wave 12 has no validator for these source units. Wave 13 `manifest_005` already
checks the Main GUI header plus rectangle helpers and compiles `StreamClipbrd.cs`;
wave 8 task `062` separately verifies the clipboard facade's serialized bytes.
Those earlier checks were reviewed and this validator adds the three uncovered
unit areas (`Magnetic`, `Objects`, and `DxComponent/Share`) while compiling all
task candidates together.

`CSharpPort/staged/Common/Share.cs` corresponds to the separate
`Common/Share.pas` unit (IP and Windows-version helpers), while the assigned
`Client-HGE/DxComponent/Share.pas` maps to `DxComponent/Share.cs` (GUI editor
globals). Both candidates are compiled; the separate Common mapping is recorded
here because the manifest groups same-name staged files under one source entry.

The audit found and fixed one Magnetic behavior mismatch: Delphi's child-window
snap loop calls `IsWindowVisible` on registry index zero (the null HWND), so that
candidate is skipped; the C# port had allowed the desktop work area to snap an
attached child. A deterministic regression check now verifies the Delphi result.
The staged `Main.cs` is a scoped GUI record/controller slice,
not a full translation of the 2,782-line Delphi editor and payload serializers.
The remaining editor form lifecycle, type-specific records, HGE/VCL adapters,
and conditional `CLIENTEXE` behavior remain coverage/integration gaps. Magnetic's
Win32 behavior is behind `IMagneticWindowHost`; actual desktop dispatch and
deferred window placement still require a Windows host integration check.

Run with:

```powershell
dotnet run --project validation/wave13/manifest_010/Manifest010.Check.csproj -c Release
```
