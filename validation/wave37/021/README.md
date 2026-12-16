# Wave 37 / 021 — ClientModules form parity

Compared `staged/M2Engine/Forms/ClientModules.cs` with `M2Engine/Forms/ClientModules.pas` and its DFM. The C# list views explicitly kept selected rows visible after focus moved elsewhere, while the Delphi DFM omits this property and VCL `TCustomListView.HideSelection` defaults to `True`. The C# property now matches that default. Delphi also defaults `MultiSelect` to `False`, matching the existing C# setting. See [Embarcadero HideSelection documentation](https://docwiki.embarcadero.com/Libraries/Florence/en/Vcl.ComCtrls.TCustomListView.HideSelection) and [MultiSelect documentation](https://docwiki.embarcadero.com/Libraries/Florence/en/Vcl.ComCtrls.TCustomListView.MultiSelect).

The focused Release validator checks the source normalization and persistence anchors, DFM dimensions/font/list properties, instantiated WinForms dimensions and tab/list projection, hide-selection behavior, host-driven `Open` state, local/remote row labels, selection, identity-based removal, white/black insertion and opposite-list duplicate removal, duplicate rejection, both save/load calls, and configuration write keys. It uses an in-memory fake host and does not load modules, DLLs, services, or production configuration.

The C# footer uses a compact non-overlapping selection control in the area where the DFM places `RadioGroupModule` over `CheckBoxClientAddModule`. This review leaves that visual layout adaptation unchanged. List serialization and global M2 share-state integration remain host responsibilities. The check does not demonstrate module scanner or client plug-in integration.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/021/ClientModulesParity.Check.csproj -c Release -p:NuGetAudit=false
```
