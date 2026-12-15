# Client-HGE SDK status (Wave 21)

The standalone `Client-HGE.SDK.Port.csproj` now compiles ten source-backed
SDK slices from `staged/Client-HGE`: global/version state, view defaults,
action-speed tables, fog transforms, hash and character helpers, PE build-time
conversion, Windows path helpers, string-list and sorted-list behavior, and UI
resource loading.  These slices preserve Delphi's Windows ACP and packed-data
conventions where the source requires them and are covered by focused Release
validators under `validation/wave20/sdk_*`.

Run the integrated SDK build from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build Client-HGE.SDK.Port.csproj -c Release -p:TreatWarningsAsErrors=true
```

The project is intentionally a staged compatibility surface.  The full
`SDK.pas` unit still has host boundaries for renderer ownership, WinSock2 and
resource APIs that require an application runtime.  The standalone build does
not claim to replace those native services; add a concrete host adapter before
promoting a slice into an application composition root.

