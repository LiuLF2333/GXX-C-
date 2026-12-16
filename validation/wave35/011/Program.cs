using GameOfGeeM2.CSharp.M2Engine.LuaScript;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LuaScript.pas"));
int constructor = pascal.IndexOf("constructor TLuaScript.Create", StringComparison.Ordinal);
int allocation = pascal.IndexOf("FLua := TLua.Create", constructor, StringComparison.Ordinal);
int registration = pascal.IndexOf("FLua.RegisterLuaMethod('print'", allocation, StringComparison.Ordinal);
int scriptExecution = pascal.IndexOf("FLua.ExecuteFile", registration, StringComparison.Ordinal);
int destructor = pascal.IndexOf("destructor TLuaScript.Destroy", scriptExecution, StringComparison.Ordinal);
int release = pascal.IndexOf("FLua.Free", destructor, StringComparison.Ordinal);
Check(constructor >= 0 && allocation > constructor && registration > allocation &&
      scriptExecution > registration && destructor > scriptExecution && release > destructor,
    "Delphi constructor allocates before setup and the destructor releases the runtime");

var successHost = new FakeHost();
using (var script = new TLuaScript(successHost))
{
    Check(successHost.Runtime!.DisposeCount == 0, "success retains the runtime");
    Check(successHost.Runtime.Steps.SequenceEqual(new[] { "register-print", "lua-path", "register-event", "register-actor", "execute-main" }),
        "successful setup retains Delphi initialization order");
}
Check(successHost.Runtime!.DisposeCount == 1, "successful script disposes runtime on object disposal");

foreach (string failurePoint in new[] { "register-print", "lua-path", "register-event", "register-actor", "execute-main" })
{
    var host = new FakeHost(failurePoint);
    var original = new InvalidOperationException("fixture failure at " + failurePoint);
    host.RuntimeFactory = () => new FakeRuntime(failurePoint, original);
    Exception? observed = null;
    try { _ = new TLuaScript(host); }
    catch (Exception error) { observed = error; }

    Check(ReferenceEquals(observed, original), $"constructor rethrows original failure at {failurePoint}");
    Check(host.Runtime!.DisposeCount == 1, $"partially initialized runtime is released once at {failurePoint}");
    Check(host.Runtime.Steps.Last() == "dispose", $"runtime cleanup follows failed step at {failurePoint}");
    Check(!host.Runtime.Steps.SkipWhile(step => step != failurePoint).Skip(1).Any(step =>
          new[] { "register-event", "register-actor", "execute-main" }.Contains(step)),
        $"later initialization steps do not run after failure at {failurePoint}");
}

Console.WriteLine("LuaScript constructor-failure cleanup checks passed.");

sealed class FakeHost(string? failurePoint = null) : ILuaScriptHost
{
    public string EnvironmentDirectory => @"E:\M2\Envir\";
    public FakeRuntime? Runtime { get; private set; }
    public Func<FakeRuntime> RuntimeFactory { get; set; } = () => new FakeRuntime(failurePoint, null);
    public ILuaScriptRuntime CreateLuaRuntime() => Runtime = RuntimeFactory();
    public void MainOutMessage(string message) { }
}

sealed class FakeRuntime(string? failurePoint, Exception? original) : ILuaScriptRuntime
{
    public object LuaState { get; } = new();
    public List<string> Steps { get; } = [];
    public int DisposeCount { get; private set; }
    public string LuaPath
    {
        set => Step("lua-path");
    }
    public void RegisterLuaMethod(string name, LuaNativeCallback callback) => Step("register-print");
    public void RegisterLuaEvent(object luaState) => Step("register-event");
    public void RegisterLuaActor(object luaState) => Step("register-actor");
    public void ExecuteFile(string path) => Step("execute-main");
    public int GetTop(object luaState) => 0;
    public string TypeName(object luaState, int type) => string.Empty;
    public int TypeAt(object luaState, int index) => 0;
    public string? ToStringAt(object luaState, int index) => null;
    public void Dispose() { DisposeCount++; Steps.Add("dispose"); }

    private void Step(string name)
    {
        Steps.Add(name);
        if (failurePoint == name) throw original!;
    }
}
