# Wave 35 / 006 — Confirm-replace dialog boundary

The Delphi source identifies `dlgConfirmReplace.pas` as the SynEdit SearchReplaceDemo dialog and grants MPL 1.1 or GPL 2.0-or-later. This unit is third-party code outside the first-party migration scope. No production code was changed.

The staged C# adaptation preserves the prompt, response values, and the editor-relative bounds formula in `PrepareShow`. The focused check anchors the relevant Pascal statements and DFM modal results, then compares the C# bounds against the Windows `MulDiv` implementation for positive, negative, zero, and large editor heights. It also confirms that replacement text containing `%s` or braces remains prompt data.

Known display difference: the DFM leaves `TLabel.ShowAccelChar` unspecified. The VCL default is `True`, so a single ampersand in the replacement text becomes an accelerator marker and `&&` renders as one ampersand. The staged `Label` has `UseMnemonic = false`, so ampersands are displayed literally. The focused check anchors both source facts. Since this is a third-party SynEdit-derived slice outside the first-party task scope, the production setting was not changed. See [Embarcadero's `TLabel.ShowAccelChar` reference](https://docwiki.embarcadero.com/Libraries/Sydney/en/Vcl.StdCtrls.TLabel.ShowAccelChar).

Run from `CSharpPort` on Windows with the .NET 10 Windows Desktop SDK:

```powershell
dotnet run --project validation/wave35/006/ConfirmReplaceDialogBoundary.Check.csproj -c Release -p:NuGetAudit=false
```

The check validates this dialog slice only. It does not establish a full SynEdit port or change the unit's upstream license status.
