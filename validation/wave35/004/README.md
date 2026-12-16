# Wave 35 / 004 — Custom-magic copy dialog

Compared `M2Engine/Forms/uFrmCustomMagicCopySetting.pas` and its DFM with the staged WinForms replacement.

The implemented slice matches the ordinal list of non-source enhancement levels, display names, initial selection, OK/cancel behavior, dialog dimensions, and fixed-window style. Both modal helpers leave the caller's destination unchanged when the user cancels. No production change was needed.

The DFM also contains a top-level `Label1` at the same form coordinates as the group's `lbl1`. The C# form renders the visible group label and does not add the coincident sibling label. The managed validator checks the rendered source label and does not assume that an obscured duplicate label must be reproduced.

Run the focused strict Release check from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/004/CustomMagicCopyDialog.Check.csproj -c Release -p:NuGetAudit=false
```

Existing selection coverage also lives in `validation/magic_copy_dialog` and `validation/wave13/manifest_049`. The former project currently encounters duplicate generated attributes after nested `obj` files exist, so use the isolated Wave 35 project for this check.
