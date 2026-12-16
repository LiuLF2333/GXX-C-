using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.LuaScript;

/// <summary>Lua C callback implemented by the host's Lua binding adapter.</summary>
public delegate int LuaNativeCallback(ILuaCallbackState state);

/// <summary>
/// Minimal Lua C-stack operations used by the source unit's print callback.
/// Implementations must preserve Lua's negative stack indices and luaL_error semantics.
/// </summary>
public interface ILuaCallbackState
{
    int ArgumentCount { get; }
    void PushGlobal(string name);
    void PushValue(int index);
    void Call(int argumentCount, int resultCount);
    string? ToStringAt(int index);
    void Pop(int count);
    int RaiseError(string message);
}

/// <summary>Adapter around Lua state creation, registration, file execution and stack inspection.</summary>
public interface ILuaScriptRuntime : IDisposable
{
    object LuaState { get; }
    string LuaPath { set; }
    void RegisterLuaMethod(string name, LuaNativeCallback callback);
    void RegisterLuaEvent(object luaState);
    void RegisterLuaActor(object luaState);
    void ExecuteFile(string path);
    int GetTop(object luaState);
    string TypeName(object luaState, int type);
    int TypeAt(object luaState, int index);
    string? ToStringAt(object luaState, int index);
}

/// <summary>Host configuration and main-server logging used by the Lua unit.</summary>
public interface ILuaScriptHost
{
    string EnvironmentDirectory { get; }
    ILuaScriptRuntime CreateLuaRuntime();
    void MainOutMessage(string message);
}

/// <summary>
/// Managed lifecycle port of M2Engine/LuaScript/LuaScript.pas. Lua bindings and
/// server globals remain explicit host adapters; this class owns runtime startup,
/// script path setup, registration, print formatting, debug output and shutdown.
/// </summary>
public sealed class TLuaScript : IDisposable
{
    private readonly ILuaScriptHost _host;
    private bool _disposed;

    public TLuaScript(ILuaScriptHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        FLua = host.CreateLuaRuntime() ?? throw new InvalidOperationException("The Lua host returned no runtime.");

        try
        {
            // Match the Delphi initialization order: install print, set search path,
            // bind event/actor classes, then execute the root script file.
            FLua.RegisterLuaMethod("print", Print);
            FLua.LuaPath = _host.EnvironmentDirectory + "LuaScript\\?.lua";
            FLua.RegisterLuaEvent(FLua.LuaState);
            FLua.RegisterLuaActor(FLua.LuaState);
            FLua.ExecuteFile(_host.EnvironmentDirectory + "LuaScript\\main.lua");
        }
        catch
        {
            // Delphi destroys the partially constructed TLuaScript when its
            // constructor raises. Its destructor releases the allocated TLua.
            FLua.Dispose();
            throw;
        }
    }

    public ILuaScriptRuntime FLua { get; }

    /// <summary>The Lua global print replacement; values are converted through global tostring.</summary>
    public int Print(ILuaCallbackState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        int count = state.ArgumentCount;
        var message = new System.Text.StringBuilder();
        state.PushGlobal("tostring");
        for (int i = 1; i <= count; i++)
        {
            // Stack top keeps the tostring function. Push a copy followed by the value,
            // call it with one argument/one result, then discard only that result.
            state.PushValue(-1);
            state.PushValue(i);
            state.Call(1, 1);
            string? value = state.ToStringAt(-1);
            if (value is null)
                return state.RaiseError("\"tostring\" must return a string to \"print\"");

            if (i > 1) message.Append('\t');
            message.Append(value);
            state.Pop(1);
        }

        _host.MainOutMessage(message.ToString());
        return 0;
    }

    /// <summary>
    /// Dumps Lua stack slots using the original 0..top inclusive iteration and
    /// preserves the source's literal backslash-n suffix in each log entry.
    /// </summary>
    public void DebugOut()
    {
        ThrowIfDisposed();
        object state = FLua.LuaState;
        int top = FLua.GetTop(state);
        for (int i = 0; i <= top; i++)
        {
            int type = FLua.TypeAt(state, i);
            string typeName = FLua.TypeName(state, type);
            string value = FLua.ToStringAt(state, i) ?? string.Empty;
            string line = string.Format(CultureInfo.CurrentCulture,
                "   ({0})  {1}         {2}\\n", i, typeName, value);
            _host.MainOutMessage(line);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        FLua.Dispose();
    }

    /// <summary>Static holder corresponding to the Delphi unit-level LuaSystem variable.</summary>
    public static TLuaScript? LuaSystem { get; private set; }

    public static void LoadLuaScript(ILuaScriptHost host) => LuaSystem = new TLuaScript(host);

    public static void UnLoadLuaScript()
    {
        LuaSystem?.Dispose();
        LuaSystem = null;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
