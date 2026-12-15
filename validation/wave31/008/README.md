# Wave 31 / 008 — ItemEffects parity audit

Compared `M2Engine/ItemEffects.pas` with `staged/M2Engine/ItemEffects.cs`, including the 42-column field order, Delphi `GetValidStr3` token handling, integer defaults and Word/SmallInt narrowing, duplicate-index filtering, deletion and record-count updates, and the save exception boundary. This unit is a data collection and text persistence layer, so it has no random-range or gameplay formula/callback sequence to compare.

No production change was needed. The source contracts and hex-column parsing are covered by the existing Wave 13 manifest check:

```powershell
dotnet run --project validation/wave13/manifest_055/Manifest055.Check.csproj --configuration Release -p:NuGetAudit=false
```

The save failure and serialization exception boundary is covered by:

```powershell
dotnet run --project validation/wave6/027/Wave6ItemEffectsSaveFailurePolicy.Check.csproj --configuration Release -p:NuGetAudit=false
```

Both Release checks passed. NuGet audit was disabled for the offline restore environment. The reviewed Delphi source is `GameOfGeeM2/M2Engine/ItemEffects.pas`.
