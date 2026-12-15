using GameOfGeeM2.CSharp.M2Engine.LuaScript;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var events = new List<string>();
var successful = new TrackedRuntime(events);
var initialized = LuaScriptConstructionPolicy.Initialize(successful, runtime =>
{
    events.Add("register-print");
    events.Add("set-lua-path");
    events.Add("register-event");
    events.Add("register-actor");
    events.Add("execute-main");
});
Require(ReferenceEquals(initialized, successful), "success returns the allocated runtime");
Require(successful.DisposeCount == 0, "successful initialization retains runtime ownership");
Require(events.SequenceEqual(new[] { "register-print", "set-lua-path", "register-event", "register-actor", "execute-main" }), "setup order is preserved");

events.Clear();
var failed = new TrackedRuntime(events);
var original = new InvalidOperationException("main.lua failed");
Exception? observed = null;
try
{
    LuaScriptConstructionPolicy.Initialize(failed, _ =>
    {
        events.Add("register-print");
        events.Add("set-lua-path");
        events.Add("execute-main");
        throw original;
    });
}
catch (Exception error)
{
    observed = error;
}

Require(ReferenceEquals(observed, original), "the constructor failure is rethrown unchanged");
Require(failed.DisposeCount == 1, "a partially initialized runtime is disposed exactly once");
Require(events.SequenceEqual(new[] { "register-print", "set-lua-path", "execute-main", "dispose" }), "cleanup follows the failed setup step and prevents later setup");

Console.WriteLine("Wave8/038 Lua construction checks passed.");

sealed class TrackedRuntime(List<string> events) : IDisposable
{
    public int DisposeCount { get; private set; }

    public void Dispose()
    {
        DisposeCount++;
        events.Add("dispose");
    }
}
