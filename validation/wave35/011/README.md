# Wave 35 / 011 — LuaScript constructor cleanup

Compared `TLuaScript.Create` and `TLuaScript.Destroy` in `M2Engine/LuaScript/LuaScript.pas` with the managed `TLuaScript` lifecycle.

Delphi allocates `TLua` before registering `print`, setting the script path, registering event and actor bindings, and executing `main.lua`. A temporary Delphi 37.0 Win32 language probe confirmed that when a class constructor raises, Delphi invokes that object's destructor before propagating the original exception. The Delphi destructor calls `FLua.Free`. The managed constructor previously propagated failures from its setup steps without disposing the already-created runtime. It now disposes that runtime once and rethrows the original setup exception.

The focused Release check anchors the Pascal allocation, setup and release ordering. Fake runtimes exercise failure at each of the five managed setup steps and verify exception identity, cleanup count, ordering and short-circuit behavior. It also checks successful runtime ownership and disposal. No Lua engine, native plugin, script file, game service or user configuration is loaded.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/011/LuaScriptConstructorFailure.Check.csproj -c Release -p:NuGetAudit=false
```

This covers the lifecycle and callback slice implemented in `LuaScript.cs`; it does not claim a production Lua binding or complete server integration.
