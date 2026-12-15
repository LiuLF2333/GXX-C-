# Wave 14: ClientControls project audit

## Scope and result

Audited `ClientControls.Port.csproj` against the client UI units in `GameOfGeeM2/Client-HGE/DxComponent`, `DxImageButtonEx.pas`, `LoadDxControl.pas`, and `LoadDxControlEx.pas`, then compared the explicit compile list with staged Client-HGE UI candidates. All 34 Delphi `DxComponent` Pascal units have corresponding staged C# sources, and every one of the 37 staged C# files under `staged/Client-HGE/DxComponent` is explicitly compiled by this project. All explicit project source paths exist.

Added `staged/Client-HGE/RecoveredSlices/Wave9_099_DelphiImageMarkupFieldsPolicy.cs` to the project. It preserves the repeated `GetValidStr3_Ex(..., ':')` field extraction used by `DxImageButtonEx.pas`; the existing C# caption parser still uses `Split(':')`, so this compile inclusion makes the owned policy candidate available but does not claim that behavior is wired into the parser. The Delphi-facing source and candidate implementations were not edited. Other omitted UI recovered slices (including `Wave8_024_DxShareFileNameIndexPolicy`, `Wave8_047_DelphiProgressTipsPolicy`, `Wave8_090_DxSexPanelAssignSettings`, `Wave9_042_StructureDeletePolicy`, and `Wave9_067_ProgressSettingAssignPolicy`) remain separate validated candidates; none is referenced by the currently compiled production source list, so this audit did not add unrelated helper slices.

## Resource and dependency review

No `.resx` or other managed resource sidecar is present or referenced by the project sources. The Delphi UI units with `{$R *.dfm}` are `LoginDlg`, `Main`, `Objects`, and `Structure`; corresponding DFM files are present in the Pascal source tree, but none is compiled or needed as a .NET resource by this C# assembly. `LoginDlg.cs` constructs a WinForms dialog in code; `Main.cs`, `Objects.cs`, and `Structure.cs` expose editor/state behavior through host interfaces rather than DFM-backed VCL forms. `DXConsts.pas` also uses Delphi `resourcestring`; the current C# constants source does not depend on a generated resource bundle.

The matching Pascal unit names do not mean every form/control is a drop-in port. The Delphi implementation depends on HGE/DirectX textures, image libraries and HGE fonts, VCL control lifecycle and message routing, Win32/IMM services, game-loop callbacks, and Delphi GUI record payload implementations. Those are represented in staged code by renderer, input, clock, loader, and control-host interfaces; concrete game-host adapters and full runtime hookup remain outside this project audit. The extended loader requires a host to instantiate controls and apply type-specific payloads, and encrypted headers require the explicit decryptor adapter.

## Validation

Strict Release build from the workspace root:

```powershell
dotnet build GameOfGeeM2/CSharpPort/ClientControls.Port.csproj -c Release -warnaserror
```

Passed: 0 warnings, 0 errors.


