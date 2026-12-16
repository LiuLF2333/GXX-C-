# Wave 37 / 009 — ObjFireDragon parity audit

Audited `staged/M2Engine/ObjFireDragon.cs` against `M2Engine/ObjFireDragon.pas` and the directly relevant `M2Engine/M2Share.pas` tick helper. One production correction was warranted. The source uses `tick_diff` for the boss and guard hit and walk cooldowns. Its wrap branch computes `High(Cardinal) - start + end`. Ordinary unsigned subtraction returned one greater across wrap and could make a cooldown expire one tick early. `ObjFireDragonTickMath` now preserves the shared Delphi formula at all four call sites. Source-anchored tests exercise both classes at the exact wrapped threshold.

Coverage includes constructor and recalculation defaults, visible-target and range gates, the six-guard light sequence, the source damage range and packed lightning coordinates, boss focus and fire-ring dispatch, map-target filtering, guard coordinate parsing and event creation, guard light expiry and attack dispatch, and boss stale-visible cleanup. The test links `FireDragon.cs` for inherited state and host contracts, plus the two previously recovered tick/coordinate policies. Pascal files are copied only as read-only source anchors.

The audit leaves integration responsibilities at the `IObjFireDragonHost` boundary. The eventual engine must provide Delphi-equivalent tick and random semantics, visible-actor snapshots, proper-target decisions, same-map monster enumeration, map-object queries, target selection, message packing and delivery, fire-burn event registration, search and visible-list cleanup, ability recalculation, base `Run`, and exception logging. The source iterates the general monster list and blindly casts each same-map entry to `TFireDragonGuard`. The C# port skips entries of other types. Exact guard selection therefore assumes the same-map entries relevant to this sequence are guards. The Delphi unit also depends on `TCentipedeKingMonster`, `TAnimalObject`, `UserEngine`, map services, and `g_EventManager`. Those services and real-game behavior were not integration-tested here.

The Release check uses only fake in-memory hosts. It does not connect to a game service or database and does not load native plugins, BASS, or ProjectAudit.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/009/ObjFireDragon.Check.csproj -c Release -p:NuGetAudit=false
```
