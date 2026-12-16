# Wave 35 / 003 — global-session fixed row

Compared `TfrmGlobaSession.RefShow` in `M2Engine/Forms/GlobaSession.pas` and `GlobaSession.dfm` with `staged/M2Engine/Forms/GlobaSession.cs`.

Delphi sets `FixedRows := 1` only when the row count is greater than one. With an empty session list, `RowCount` becomes one and `FixedRows` remains zero. The managed grid represented captions as its first data row but did not freeze it when session rows existed. The port now freezes the caption row only while at least one session slot is present, then unfreezes it on refresh to an empty list. This task does not alter the host-side session snapshot or DBServer session lifecycle.

The focused Release check anchors the Pascal and DFM declarations and checks the empty → populated → empty fixed-row transition, five-column layout, blank row for a nil session slot, ordering, and current-culture display values. It uses a fake host and does not access a live DBServer.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/003/GlobalSessionFixedRow.Check.csproj -c Release -p:NuGetAudit=false
```
