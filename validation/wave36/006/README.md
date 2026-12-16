# Wave 36 / 006 — HumanInfo variable-save button defaults

Compared the implemented HumanInfo form slice with `M2Engine/Forms/HumanInfo.pas` and its DFM. The DFM leaves all four variable-save buttons enabled by default. Delphi `Open` explicitly disables only U and T. J and Z remain enabled until their respective save handlers run.

The C# form previously initialized all four buttons disabled and also disabled J and Z on every `Open`. The managed setup now retains the DFM defaults and mirrors the two explicit source assignments. The focused check verifies the initial WinForms state, anchors each default to the DFM, and compares the source and C# `Open` reset lists.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave36/006/HumanInfoSaveButtonDefaults.Check.csproj -c Release -p:NuGetAudit=false
```

The form remains a scoped UI/runtime boundary. Its host still supplies game objects, item lookup, audit logging, and notification callbacks. This check does not claim full migration of the eleven Delphi pages or live-server integration.
