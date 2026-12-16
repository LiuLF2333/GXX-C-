# Wave 33 / 018 — MySqlStorageDB item-write failure semantics

Compared the item-save error boundaries in `M2Engine/M2DataCommon.pas` and `M2Engine/MySqlStorageDB.pas` with `staged/M2Engine/MySqlStorageDB.cs`.

The Delphi owner wrapper catches each `SaveItemToDB` exception. Consequently, bulk storage replacement continues through the item loop and commits its deletes and any successful item writes. Single-item addition likewise reports success once storage was resolved, even when that wrapped item write fails. The C# storage adapter has explicit per-item catches for the same behavior.

The isolated validator uses an in-memory SQLite database and a synthetic adapter that always throws. It checks the bulk commit and diagnostic operation names, then checks that single-item addition still reports success. Source assertions bind those expectations to the Delphi exception wrapper and call sites. No production source change was required.

Run from the `CSharpPort` root with:

```powershell
dotnet run --project validation/wave33/018/MySqlStorageItemFailure.Check.csproj --configuration Release -p:NuGetAudit=false
```
