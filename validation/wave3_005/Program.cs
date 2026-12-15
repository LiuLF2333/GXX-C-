using GameOfGeeM2.CSharp.M2Engine.LuaScript;

var api = new ProbeLuaApi();
LuaActorClassInfo info = LuaActorRegistration.RegisterLuaActor(api);
if (info.ClassName != "TActor" || info.Properties.Single().Name != "gold" || info.Methods.Single().Name != "levelup")
    throw new InvalidOperationException("Delphi exposed class members differ.");
if (info.Properties.Single().Getter is null || info.Properties.Single().Setter is null)
    throw new InvalidOperationException("Gold accessors were not registered.");

var actor = new ProbePlayer { Gold = 123 };
using LuaActorDelegate actorDelegate = LuaActorRegistration.RegisterExistingActor(api, "player", actor);
if (actorDelegate.NativeClickHookInstalled) throw new InvalidOperationException("Original native click hookup is intentionally disabled.");
var getter = info.Properties.Single().Getter(actor, new IntPtr(1), 0, 0);
if (getter != 1 || api.PushedInteger != 123) throw new InvalidOperationException("gold getter stack contract failed.");
api.InputInteger = 456;
var setter = info.Properties.Single().Setter(actor, new IntPtr(1), 4, 1);
if (setter != 0 || actor.Gold != 456 || actor.GoldChangedCount != 1 || api.LastIntegerIndex != 4)
    throw new InvalidOperationException("gold setter contract failed.");
var levelUp = info.Methods.Single().Callback(actor, new IntPtr(1), 0, 0);
if (levelUp != 0 || api.LastEvent != "levelup" || api.LastEventArguments.Length != 0)
    throw new InvalidOperationException("levelup event callback contract failed.");
actorDelegate.ClickHandler();
if (api.LastEvent != "OnClick" || api.LastEventArguments.Length != 0)
    throw new InvalidOperationException("explicit click handler event contract failed.");

var plain = new PlainActor { Gold = 7 };
using var plainDelegate = LuaActorRegistration.RegisterExistingActor(api, "plain", plain);
api.InputInteger = 9;
try
{
    info.Properties.Single().Setter(plain, new IntPtr(1), 1, 1);
    throw new InvalidOperationException("gold setter should require TPlayObject for GoldChanged.");
}
catch (InvalidCastException)
{
    if (plain.Gold != 9) throw new InvalidOperationException("source setter writes gold before the TPlayObject cast.");
}

Console.WriteLine("LuaActor bridge contract checks passed.");

sealed class ProbePlayer : ILuaPlayableActor
{
    public int Gold { get; set; }
    public int GoldChangedCount { get; private set; }
    public void GoldChanged() => GoldChangedCount++;
}

sealed class PlainActor : ILuaBaseActor { public int Gold { get; set; } }

sealed class ProbeLuaApi : ILuaActorApi
{
    public LuaActorClassInfo? RegisteredClass { get; private set; }
    public int InputInteger { get; set; }
    public int LastIntegerIndex { get; private set; }
    public long PushedInteger { get; private set; }
    public string? LastEvent { get; private set; }
    public object?[] LastEventArguments { get; private set; } = [];
    public void RegisterClass(LuaActorClassInfo classInfo) => RegisteredClass = classInfo;
    public object? GetObjectInfo(object target) => target;
    public void CallObjectEvent(object? instanceInfo, string eventName, params object?[] arguments)
    { LastEvent = eventName; LastEventArguments = arguments; }
    public object? RegisterExisting(string instanceName, object instance, LuaActorClassInfo classInfo) => new { instanceName, instance, classInfo };
    public int ToInteger(IntPtr luaState, int index) { LastIntegerIndex = index; return InputInteger; }
    public void PushInteger(IntPtr luaState, long value) => PushedInteger = value;
}
