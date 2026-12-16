# Wave 35 / 031 — ViewKernelInfo grid and handle boundaries

Compared `TfrmViewKernelInfo` and its DFM with `staged/M2Engine/Forms/ViewKernelInfo.cs`. The DFM declares two `TStringGrid` controls without a `RowCount` override. The installed Delphi 37 VCL `Vcl.Grids.pas` initializes `TCustomGrid` with five rows and one fixed row. The C# form previously started the thread grid with one row and neither grid froze its header. Initialization now retains the five-row thread-grid default, and both WinForms grids freeze row zero.

The Delphi `Thread.Handle` is a Win32 `THandle`. A temporary Delphi 37 Win32 probe using `Winapi.Windows` confirmed that `IntToStr` formats `$FFFFFFFF` as `4294967295`. The C# snapshot used signed `int` for the handle and could display `-1`, so the projection now uses `uint`, matching the already unsigned thread ID.

The focused Release check uses a fake host and does not start worker threads. It verifies the five-row initial projection, fixed header rows, DFM grid declarations, and unsigned high-bit handle/thread-ID formatting. The existing `validation/port_100/ViewKernelInfo.Check.csproj` remains a broader refresh and timer-policy regression.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/031/ViewKernelInfoBoundary.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/port_100/ViewKernelInfo.Check.csproj -c Release -p:NuGetAudit=false
```

This covers the displayed statistics projection and initial grid state. It does not implement or integrate the M2 server's live worker and memory-pool providers.
