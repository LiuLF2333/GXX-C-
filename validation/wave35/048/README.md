# Wave 35 / 048 — LuaActor registration boundary review

This independent review compared `M2Engine/LuaScript/LuaActor.pas` with `staged/M2Engine/LuaScript/LuaActor.cs`, and checked the M2Server chat call site in `UsrEngn.pas`.

The gold getter/setter contract is covered by `validation/wave35/012/LuaActorLongWord.Check.csproj`, and the Lua class/event bridge is covered by `validation/wave3_005/LuaActor.Check.csproj`. During review, both validators used nonempty instance names. The existing Wave 8/052 policy validator passes empty and whitespace strings through unchanged, while the C# registration entrypoint initially rejected them even though Delphi forwards its String directly to `plua_registerExisting`. I reported the mismatch to the Wave 35/012 owner, who removed the whitespace rejection and added empty/all-space registration coverage to the focused test.

There is also a registration-order point. Delphi `LuaScript.Create` registers `ActorInfo` once, then `RegisterExistingActor` reuses that table. `UsrEngn.pas` calls `RegisterExistingActor` in the `CM_SAY` path. The initial C# implementation re-issued class registration for every actor. The Wave 35/012 owner changed the bridge to cache class metadata and register it once per adapter, matching that lifecycle. The focused validator asserts one class registration for repeated actor registration through the same adapter, and separate callback routing for a second adapter.

The C# delegate's `Dispose` only marks the delegate disposed and does not unregister the actor. This matches the Delphi delegate destructor, whose event unsubscription is commented out. Registration metadata is held in a `ConditionalWeakTable`, so it does not independently keep the actor alive.

Checks run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/012/LuaActorLongWord.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave3_005/LuaActor.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave8/052/Wave8_052.Check.csproj -c Release -p:NuGetAudit=false
```

The Wave 35/012, Wave 3/005, Wave 13/manifest 056, and Wave 8/052 Release validators passed after the follow-up. No live Lua runtime or game service was loaded.
