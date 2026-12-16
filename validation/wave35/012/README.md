# Wave 35 / 012 — LuaActor state registration and gold boundary

Compared `TActor_GetGold` and `TActor_SetGold` in `M2Engine/LuaScript/LuaActor.pas` with the staged C# actor bridge and `TBaseObject.m_nGold` in `ObjBase.pas`.

Delphi stores `m_nGold` as a `LongWord` and passes it to `lua_pushinteger`. The M2Server is Win32-only and its pLua binding defines `lua_Integer = PtrInt`. On that target, Delphi widens the 32-bit `LongWord` using signed 32-bit `NativeInt` semantics when pushing values with the high bit set. The C# bridge models the managed field and conversion path with `int`, preserving that behavior. The setter invokes `GoldChanged` after the write.

The registration review also found that the C# type held one process-wide Lua adapter and rejected a subsequent distinct Lua state, and registered the class again for each existing actor. Delphi registers `ActorInfo` once when a Lua state is initialized, then adds existing instances without registering the class again. Registration now caches class metadata by the adapter object passed for each Lua state. The host contract is one stable `ILuaActorApi` instance per Lua state, reused for its actor callbacks. Repeated actor registrations reuse one class registration for that adapter, while a distinct adapter receives its own callbacks. Existing actors registered in independent Lua states can dispatch both property callbacks and object events through the corresponding state.

`RegisterExistingActor` also forwards the instance name directly to `plua_registerExisting`. The managed adapter previously rejected an empty or whitespace-only name before calling its binding. That validation was removed, and the focused fake confirms both values are forwarded unchanged.

The checked Release project source-anchors the field type, Lua push, Win32 target, and pLua integer type. It exercises the `0xFFFFFFFF` and `0xFFFFFFFE` values through the fake Win32 adapter, registers actors against two independent adapters, confirms one class registration per adapter, and verifies that a failed class registration can be retried. A temporary Delphi scalar probe confirmed `NativeInt` conversion of the `LongWord` values. The check does not load a Lua runtime or call a live game object.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/012/LuaActorLongWord.Check.csproj -c Release -p:NuGetAudit=false
```

This check covers the Lua gold property in the current adapter slice. It does not establish a complete Lua host or gameplay integration.
