# Wave 33 / 005 — ObjGame lifecycle recheck

Compared `GameOfGeeM2/M2Engine/ObjGame.pas` with `staged/M2Engine/ObjGame.cs`, focusing on `TGameObject`, `TGateObject`, and `TDoorObject`.

The base-object kind, zero coordinates, initial `MyGetTickCount` sample, gate and door kind overrides, gate defaults, and second gate tick sample match the Delphi constructors. `TGateObject.Destroy` calls `MakeGhost` on a bound merchant before inherited destruction. The C# implementation propagates a failed ghost transition and allows a retry, which is consistent with the source destructor reaching `inherited` only after `MakeGhost` returns. `TDoorObject` starts with a zero extra field and a null status pointer. No safe production correction was identified in the reviewed behavior slice.

One representational caveat remains. Delphi initializes `m_sName` from the live object's native pointer, while C# uses `RuntimeHelpers.GetHashCode(this)`. The managed identity hash is stable for the object's lifetime but is not guaranteed unique. Normal map-created gates replace this temporary value with the configured gate name in `Envir.pas`; this review did not change the constructor identity because the existing Wave13 manifest explicitly anchors that mapping. If unmanaged or unnamed gates rely on the constructor value as a unique key, that integration needs a dedicated review and coordinated update to the manifest validator.

## Validation

Both existing Release checks passed:

```powershell
dotnet run --project validation/wave8/029/ObjGame.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_061/Manifest061.Check.csproj --configuration Release -p:NuGetAudit=false -p:NoWarn=CS0108
```

The Wave13 validator checks the source assignment for `m_sName` and the shared object-enum ordinals. The Wave8 check covers constructor defaults, tick-read order, and bound-merchant disposal.
