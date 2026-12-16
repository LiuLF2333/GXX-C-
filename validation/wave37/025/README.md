# Wave 37 / 025 — CustomNpc checkbox initialization

Compared `FrmCustomNpc.Open` and `chkSendCustomNPCConfigClick` in
`M2Engine/Forms/uFrmCustomNpc.pas` with the managed form's `Open` and checkbox
change handler. Delphi assigns `chkSendCustomNPCConfig.Checked` in `Open`, while
configuration persistence is attached to `OnClick`. Setting a VCL checkbox's
`Checked` property programmatically does not run its click handler. The WinForms
port uses `CheckedChanged`, which does run for programmatic changes, so opening
the form could write an unchanged setting back to the host. The managed form
now suppresses persistence while copying that initial value. A subsequent user
change still updates the host setting and writes the setup key.

The focused Release validator uses an in-memory fake service. It begins with a
true setting while the WinForms checkbox is false, calls `Open`, and asserts the
checkbox reflects the setting without a setup write. It then changes the check
state and confirms exactly one persistence call. No game configuration or
service is used.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/025/CustomNpcOpenCheckbox.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave36/004/CustomNpcBatchWordBoundary.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave6/089/CustomNpcDirectionExport.Check.csproj -c Release -p:NuGetAudit=false
```

All three checks passed. This task covers the checkbox initialization boundary
and does not claim visual parity for the restructured form layout or live
engine integration.
