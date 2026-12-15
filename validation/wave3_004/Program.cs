using GameOfGeeM2.CSharp.M2Engine.LuaScript;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(LuaEvent.LUAEVENTCOUNT == 60 && LuaEvent.sLuaEvent.Length == 60, "Event table must contain slots 0..59.");
var luaState = new object();
var parent = new object();
var luaObject = LuaEvent.CreateEvent(luaState, parent);
Check(ReferenceEquals(luaObject.LuaState, luaState) && ReferenceEquals(luaObject.Parent, parent), "TEvent object did not retain Lua state/parent.");

var registrar = new FakeRegistrar();
LuaEvent.RegisterLuaEvent(registrar);
Check(registrar.ClassName == "TEvent" && registrar.MethodName == "bind", "TEvent.bind registration mismatch.");
var constructed = registrar.Constructor(luaState, parent);
Check(ReferenceEquals(constructed.LuaState, luaState), "Registered constructor mismatch.");

var noArgs = new FakeBindingContext(0, 0, string.Empty);
Check(registrar.Method(noArgs) == 0 && noArgs.ObjectReads == 0, "Empty bind call should return without reading arguments.");

var binding = new FakeBindingContext(3, 59, "OnFinalSlot");
Check(registrar.Method(binding) == 0 && binding.ObjectReads == 1, "bind callback return/stack behavior mismatch.");
Check(LuaEvent.sLuaEvent[59] == "OnFinalSlot", "bind must store function name at requested event index.");

var runtime = new FakeRuntime { Exists = true };
Check(!LuaEvent.DoEvent(59, runtime), "Delphi DoEvent always returns False.");
Check(runtime.ExistenceChecks.SequenceEqual(["OnFinalSlot"]), "Function existence check mismatch.");
Check(runtime.Calls.Count == 1 && runtime.Calls[0].Name == "OnFinalSlot" && runtime.Calls[0].Args.SequenceEqual([1, 2]), "Dispatch arguments must remain [1,2].");

runtime.Clear();
Check(!LuaEvent.DoEvent(59, new object(), runtime), "BaseObject overload also returns False.");
Check(runtime.Calls.Single().Args.SequenceEqual([1, 2]), "BaseObject overload must preserve source behavior and ignore BaseObject.");

runtime.Clear(); runtime.Exists = false;
Check(!LuaEvent.DoEvent(59, runtime) && runtime.Calls.Count == 0, "Missing Lua function must not be called.");
runtime.Clear();
Check(LuaEvent.sLuaEvent[0] == string.Empty, "Unbound slots must start as Delphi-style empty strings.");
Check(!LuaEvent.DoEvent(0, runtime) && runtime.ExistenceChecks.Count == 0 && runtime.Calls.Count == 0,
    "Untouched unbound slot must return False without throwing or looking up a Lua function.");
LuaEvent.sLuaEvent[1] = null!;
runtime.Clear();
Check(!LuaEvent.DoEvent(1, runtime) && runtime.ExistenceChecks.Count == 0 && runtime.Calls.Count == 0,
    "Null event-name entries must behave as unbound slots without throwing.");

bool rangeThrown = false;
try { _ = LuaEvent.DoEvent(60, runtime); }
catch (IndexOutOfRangeException) { rangeThrown = true; }
Check(rangeThrown, "Out-of-range event indexes must fail in managed code.");

Console.WriteLine("OK: registration, 60-slot binding, dispatch arguments, ignored base object, false result, and bounds verified.");

sealed class FakeRegistrar : ILuaEventRegistrar
{
    public string? ClassName { get; private set; }
    public string? MethodName { get; private set; }
    public Func<object?, object?, LuaEventObject> Constructor { get; private set; } = null!;
    public Func<ILuaEventBindingContext, int> Method { get; private set; } = null!;
    public void RegisterLuaObject(string className, Func<object?, object?, LuaEventObject> constructor, string methodName, Func<ILuaEventBindingContext, int> method)
    {
        ClassName = className; Constructor = constructor; MethodName = methodName; Method = method;
    }
}

sealed class FakeBindingContext(int argumentCount, int eventIndex, string functionName) : ILuaEventBindingContext
{
    public int ArgumentCount { get; } = argumentCount;
    public int ObjectReads { get; private set; }
    public object? GetLuaObject(int stackIndex) { ObjectReads++; return new object(); }
    public int ToInteger(int stackIndex) => stackIndex == 2 ? eventIndex : 0;
    public string ToString(int stackIndex) => stackIndex == 3 ? functionName : string.Empty;
}

sealed class FakeRuntime : ILuaEventFunctionRuntime
{
    public bool Exists { get; set; }
    public List<string> ExistenceChecks { get; } = [];
    public List<(string Name, int[] Args)> Calls { get; } = [];
    public bool FunctionExists(string functionName) { ExistenceChecks.Add(functionName); return Exists; }
    public void CallFunction(string functionName, params int[] arguments) => Calls.Add((functionName, arguments));
    public void Clear() { ExistenceChecks.Clear(); Calls.Clear(); }
}
