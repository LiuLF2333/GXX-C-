# Wave 37 / 010 — GeneralConfig defaults and save parity

Compared `staged/M2Engine/Forms/GeneralConfig.cs` with the first-party `M2Engine/Forms/GeneralConfig.pas` and `GeneralConfig.dfm`. The SQLite path edit was initialized to the global database path in the WinForms constructor even though the DFM declares its initial `Text` as `HeroDB`. The Delphi `Open()` method assigns the configured global path before showing the dialog, so the C# form now starts from the DFM text and continues to replace it from host settings during load.

The focused Release check compares all mapped edit defaults directly with the DFM and exercises the source-backed load and save behavior through an in-memory fake host. It uses temporary directories and a temporary guild file for the directory-save path. It does not write application configuration, connect to services, or load native plugins or BASS.

Run from `CSharpPort` on Windows with:

```powershell
dotnet run --project validation/wave37/010/GeneralConfig.Check.csproj -c Release -p:NuGetAudit=false
```

The tested Pascal behaviors include retaining the DFM message-server values during `Open()`, selecting BDE and disabling SQLite when SQLite mode is off, validating but not applying the server-index edit, writing `TestServer` as Delphi's numeric boolean string, and mapping the save actions to their original INI sections.
