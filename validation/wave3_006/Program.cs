using GameOfGeeM2.CSharp.M2Engine.LuaScript;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost();
var script = new TLuaScript(host);
var runtime = (FakeRuntime)script.FLua;
Require(runtime.LuaPath == @"E:\M2\Envir\LuaScript\?.lua", "search path matches Delphi concatenation");
Require(runtime.Startup.SequenceEqual(new[] { "register:print", "register:event", "register:actor", @"execute:E:\M2\Envir\LuaScript\main.lua" }), "runtime registration and startup order");

var callback = runtime.Callback ?? throw new InvalidOperationException("print was not registered");
var state = new FakeCallbackState(17, true, "héllo");
Require(callback(state) == 0, "print success result");
Require(host.Messages.Single() == "17\tTrue\théllo", "print uses tostring and tab-separated values");
Require(state.StackCount == 4, "print leaves original arguments and tostring function as in Lua C callback");

var failing = new FakeCallbackState("bad");
failing.ReturnNullForCall = true;
Require(callback(failing) == 777, "luaL_error callback result");
Require(failing.LastError == "\"tostring\" must return a string to \"print\"", "print error text");
Require(host.Messages.Count == 1, "failed conversion does not log partial output");

runtime.StackTop = 2;
runtime.DebugValues.Clear();
runtime.DebugValues[0] = (9, "zero");
runtime.DebugValues[1] = (4, "first");
runtime.DebugValues[2] = (3, "second");
script.DebugOut();
Require(host.Messages.Skip(1).SequenceEqual(new[]
{
    "   (0)  type-9         zero\\n",
    "   (1)  type-4         first\\n",
    "   (2)  type-3         second\\n"
}), "debug dump indices, formatting and literal slash-n");

script.Dispose();
script.Dispose();
Require(runtime.DisposeCount == 1, "runtime disposed exactly once");

var globalHost = new FakeHost();
TLuaScript.LoadLuaScript(globalHost);
Require(TLuaScript.LuaSystem is not null, "global LoadLuaScript creates instance");
TLuaScript.UnLoadLuaScript();
Require(TLuaScript.LuaSystem is null && ((FakeRuntime)globalHost.Runtime!).DisposeCount == 1, "global unload disposes and clears instance");

Console.WriteLine("LuaScript checks passed.");

sealed class FakeHost : ILuaScriptHost
{
    public string EnvironmentDirectory => @"E:\M2\Envir\";
    public List<string> Messages { get; } = new();
    public FakeRuntime? Runtime { get; private set; }
    public ILuaScriptRuntime CreateLuaRuntime() => Runtime = new FakeRuntime();
    public void MainOutMessage(string message) => Messages.Add(message);
}

sealed class FakeRuntime : ILuaScriptRuntime
{
    public object LuaState { get; } = new();
    public string LuaPath { get; set; } = string.Empty;
    public List<string> Startup { get; } = new();
    public LuaNativeCallback? Callback { get; private set; }
    public int StackTop { get; set; }
    public Dictionary<int, (int Type, string Value)> DebugValues { get; } = new();
    public int DisposeCount { get; private set; }
    public void RegisterLuaMethod(string name, LuaNativeCallback callback) { Startup.Add("register:" + name); Callback = callback; }
    public void RegisterLuaEvent(object luaState) => Startup.Add("register:event");
    public void RegisterLuaActor(object luaState) => Startup.Add("register:actor");
    public void ExecuteFile(string path) => Startup.Add("execute:" + path);
    public int GetTop(object luaState) => StackTop;
    public string TypeName(object luaState, int type) => "type-" + type;
    public int TypeAt(object luaState, int index) => DebugValues[index].Type;
    public string? ToStringAt(object luaState, int index) => DebugValues[index].Value;
    public void Dispose() => DisposeCount++;
}

sealed class FakeCallbackState : ILuaCallbackState
{
    private readonly List<object?> _stack;
    public FakeCallbackState(params object?[] arguments) => _stack = arguments.ToList();
    public int ArgumentCount => _stack.Count;
    public bool ReturnNullForCall { get; set; }
    public string? LastError { get; private set; }
    public int StackCount => _stack.Count;
    public void PushGlobal(string name) => _stack.Add(name == "tostring" ? TostringMarker.Value : throw new InvalidOperationException(name));
    public void PushValue(int index) => _stack.Add(_stack[Resolve(index)]);
    public void Call(int argumentCount, int resultCount)
    {
        Require(argumentCount == 1 && resultCount == 1, "expected tostring(value) call");
        object? value = _stack[^1];
        _stack.RemoveRange(_stack.Count - 2, 2); // function copy and argument; preserve original tostring
        _stack.Add(ReturnNullForCall ? null : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
    }
    public string? ToStringAt(int index) => _stack[Resolve(index)] as string;
    public void Pop(int count) => _stack.RemoveRange(_stack.Count - count, count);
    public int RaiseError(string message) { LastError = message; return 777; }
    private int Resolve(int index) => index > 0 ? index - 1 : _stack.Count + index;
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private enum TostringMarker { Value }
}
