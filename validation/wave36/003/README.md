# Wave 36 / 003 — ViewOnlineHuman initialization and search input

Compared the implemented `TfrmViewOnlineHuman.FormCreate`, `ResetRefreshTime`, and `ButtonSearchClick` behavior with `staged/M2Engine/Forms/ViewOnlineHuman.cs`.

The Delphi form reads the saved refresh-time index, assigns the combo selection when it is in range, then calls `ResetRefreshTime` during form creation. This starts the 30-, 60-, or 90-second timer immediately for saved selections 1–3. The C# form selected the index before registering the change event, which correctly avoided a spurious configuration write, but it never applied the selected interval at startup. It also defaulted an invalid saved index to selection 0, while the DFM combo starts at `-1` and Delphi leaves it unchanged when the byte value is outside the item range. The managed form now preserves the invalid `-1` state and initializes the timer from the selected value without saving it. Its default disabled interval is set to the VCL `TTimer` default of 1000 ms.

The Delphi search handler calls `SysUtils.Trim`. The managed path used .NET `string.Trim`, which additionally removes Unicode whitespace such as NBSP. A temporary Delphi 37.0 Win32 probe confirmed that `Trim(#160 + 'Player' + #160)` preserves the NBSP and that tab is removed. The C# search now trims only characters with code points at or below U+0020, matching the probed Delphi behavior.

The focused Release check covers startup selections 0–3, invalid saved selections, timer interval/enabled state, absence of configuration writes during initialization, user selection changes, ordinary ASCII-space trimming, NBSP preservation, and Delphi source anchors. A fake host is used, and no game service or production configuration is accessed.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave36/003/ViewOnlineHumanInitialization.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave9/079/Wave9_079.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_053/Manifest053.Check.csproj -c Release -p:NuGetAudit=false
```

This audit is limited to refresh-timer initialization and search-input trimming. Actor snapshots, locks, player mutations, and the live human-information host remain outside the managed slice.
