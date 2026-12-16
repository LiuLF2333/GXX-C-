# Wave 35 / 009 — ViewSession tab order

Compared `M2Engine/Forms/ViewSession.pas` and its DFM with `staged/M2Engine/Forms/ViewSession.cs`.

The Delphi DFM assigns `TabOrder = 0` to the refresh button and `TabOrder = 1` to the status panel. The WinForms projection already placed both controls on the form, but relied on the default `TabIndex` for the panel. Explicit assignments now preserve the source order.

The isolated Release checks read the DFM, inspect the constructed managed form, and reuse the existing session-refresh behavior program. They do not connect to the session server or use live sessions. The `manifest_053` validator also compiles the form candidate.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/009/ViewSessionTabOrder.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/009/ViewSessionBehavior.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_053/Manifest053.Check.csproj -c Release -p:NuGetAudit=false
```

This is a form-layout boundary review. It does not claim integration with a production `IdSrvClient` session-list adapter.
