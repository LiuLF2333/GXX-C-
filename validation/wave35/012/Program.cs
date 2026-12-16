using GameOfGeeM2.CSharp.M2Engine.LuaScript;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string objectSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.pas"));
string actorSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LuaActor.pas"));
string projectSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.dproj"));
string luaBindingSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LuaBinding.pas"));
Check(objectSource.Contains("m_nGold: LongWord", StringComparison.Ordinal) &&
      actorSource.Contains("lua_pushinteger(l, BaseObject.m_nGold)", StringComparison.Ordinal) &&
      actorSource.Contains("BaseObject.m_nGold := lua_tointeger(l, paramidxstart)", StringComparison.Ordinal),
    "Delphi exposes the LongWord gold field to Lua as an integer");
Check(projectSource.Contains("<Platform Condition=\"'$(Platform)'==''\">Win32</Platform>", StringComparison.Ordinal) &&
      luaBindingSource.Contains("LUA_INTEGER_ = type PtrInt", StringComparison.Ordinal),
    "M2Server target and pLua's integer ABI are Win32 pointer-sized");

var api = new ProbeLuaApi();
LuaActorClassInfo info = LuaActorRegistration.RegisterLuaActor(api);
var actor = new ProbePlayer { Gold = -1 };
using LuaActorDelegate actorDelegate = LuaActorRegistration.RegisterExistingActor(api, "actor", actor);
var anotherActor = new ProbePlayer { Gold = 88 };
using LuaActorDelegate anotherDelegate = LuaActorRegistration.RegisterExistingActor(api, "another", anotherActor);
Check(api.RegistrationCount == 1,
    "RegisterExistingActor reuses class registration already performed for the same Lua state");

LuaActorProperty gold = info.Properties.Single(property => property.Name == "gold");
Check(gold.Getter(actor, IntPtr.Zero, 0, 0) == 1 && api.PushedInteger == -1,
    "gold getter sign-extends the LongWord through Win32 pLua's PtrInt parameter");

api.InputInteger = -2;
Check(gold.Setter(actor, IntPtr.Zero, 1, 1) == 0 && actor.Gold == -2 && actor.GoldChangedValue == -2,
    "gold setter preserves the LongWord bit pattern before the player callback");
Check(gold.Getter(actor, IntPtr.Zero, 0, 0) == 1 && api.PushedInteger == -2,
    "gold getter preserves the Win32 lua_Integer conversion after the setter");

var secondApi = new ProbeLuaApi();
LuaActorClassInfo secondInfo = LuaActorRegistration.RegisterLuaActor(secondApi);
var secondActor = new ProbePlayer { Gold = 12 };
using LuaActorDelegate secondDelegate = LuaActorRegistration.RegisterExistingActor(secondApi, "second", secondActor);
Check(!ReferenceEquals(info, secondInfo) && secondApi.RegisteredClass is not null,
    "each Delphi-style Lua state can register its own callback adapter");
Check(secondApi.RegistrationCount == 1,
    "the independent Lua state receives exactly one class registration");
secondInfo.Methods.Single().Callback(secondActor, IntPtr.Zero, 0, 0);
info.Methods.Single().Callback(actor, IntPtr.Zero, 0, 0);
Check(secondApi.LastEvent?.Name == "levelup" && secondApi.LastEvent?.Instance == secondActor &&
      api.LastEvent?.Name == "levelup" && api.LastEvent?.Instance == actor,
    "callbacks remain isolated to the Lua state that registered each actor");
secondActor.Gold = 51;
secondInfo.Properties.Single(property => property.Name == "gold").Getter(secondActor, IntPtr.Zero, 0, 0);
gold.Getter(actor, IntPtr.Zero, 0, 0);
Check(secondApi.PushedInteger == 51 && api.PushedInteger == -2,
    "gold property callbacks retain the adapter for their own Lua state");

using LuaActorDelegate emptyNameDelegate = LuaActorRegistration.RegisterExistingActor(api, string.Empty, actor);
using LuaActorDelegate whitespaceNameDelegate = LuaActorRegistration.RegisterExistingActor(api, "  ", secondActor);
Check(api.RegisteredNames.Contains(string.Empty) && api.RegisteredNames.Contains("  "),
    "empty and whitespace instance names are forwarded to the Lua binding without validation");

var retryApi = new ProbeLuaApi { FailNextRegistration = true };
try
{
    LuaActorRegistration.RegisterLuaActor(retryApi);
    throw new InvalidOperationException("The configured first registration should fail.");
}
catch (InvalidOperationException ex) when (ex.Message == "fixture class registration failure") { }
LuaActorClassInfo retriedInfo = LuaActorRegistration.RegisterLuaActor(retryApi);
Check(retryApi.RegistrationCount == 2 && ReferenceEquals(retryApi.RegisteredClass, retriedInfo),
    "a failed registration remains retryable and is cached only after success");

Console.WriteLine("LuaActor Win32 LongWord conversion checks passed.");

sealed class ProbePlayer : ILuaPlayableActor
{
    public int Gold { get; set; }
    public int GoldChangedValue { get; private set; }
    public void GoldChanged() => GoldChangedValue = Gold;
}

sealed class ProbeLuaApi : ILuaActorApi
{
    public LuaActorClassInfo? RegisteredClass { get; private set; }
    public int InputInteger { get; set; }
    public int RegistrationCount { get; private set; }
    public bool FailNextRegistration { get; set; }
    public long PushedInteger { get; private set; }
    public (string Name, object Instance)? LastEvent { get; private set; }
    public List<string> RegisteredNames { get; } = [];
    public void RegisterClass(LuaActorClassInfo classInfo)
    {
        RegistrationCount++;
        if (FailNextRegistration)
        {
            FailNextRegistration = false;
            throw new InvalidOperationException("fixture class registration failure");
        }
        RegisteredClass = classInfo;
    }
    public object? GetObjectInfo(object target) => target;
    public void CallObjectEvent(object? instanceInfo, string eventName, params object?[] arguments)
    {
        if (instanceInfo is not null) LastEvent = (eventName, instanceInfo);
    }
    public object? RegisterExisting(string instanceName, object instance, LuaActorClassInfo classInfo)
    {
        RegisteredNames.Add(instanceName);
        return instance;
    }
    public int ToInteger(IntPtr luaState, int index) => InputInteger;
    public void PushInteger(IntPtr luaState, long value) => PushedInteger = value;
}
