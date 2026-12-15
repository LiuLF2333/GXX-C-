# Wave 14 — MakeGameLogin project integration

Compared `MakeGameLogin.Port.csproj` with `DelphiSource/MakeGameLogin.dpr` and `.dproj`, the staged units, and the recovered handler filenames.

- The Delphi project names `Main` plus nine form units and `RegisterClasses`. The C# project includes the nine corresponding staged form units, registration code, and recovered handler sources. There is no `staged/MakeGameLogin/Main.cs`; therefore the C# artifact remains a library and is not a complete executable/entry-point port of the Delphi DPR.
- The 139 Pascal port files and 138 C# recovered-handler files are accounted for: `TFrmLoginConfig.ButtonOKClick` is implemented in `uFrmLoginConfig.cs`; `TfrmGUI.vstItemHintNodeClick` is represented by `Wave7_087_GuiItemHintNodeClick.cs`.
- Corrected compile dependencies to the codecs actually referenced by staged MakeGameLogin sources: `AESUtils`, `Launcher/ClientDatBuilder/DesUtils`, and `Launcher/ClientDatBuilder/UnitDes`. Removed unused LoginGate/Common codec copies and unrelated Launcher form/client-data units from this project's compile set. This avoids compiling same-purpose helpers from the wrong namespace and keeps the project aligned with the currently staged MakeGameLogin subset.

Validation: from `GameOfGeeM2/CSharpPort`, `dotnet build MakeGameLogin.Port.csproj -c Release -warnaserror` passed with 0 warnings and 0 errors. No Pascal or staged production source was changed.
