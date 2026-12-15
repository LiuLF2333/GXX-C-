namespace GameOfGeeM2.CSharp.M2Engine.LuaScript;

/// <summary>Thin managed representation of TLuaObject created for TEvent in LuaEvent.pas.</summary>
public sealed class LuaEventObject
{
    public LuaEventObject(object? luaState, object? parent)
    {
        LuaState = luaState;
        Parent = parent;
    }

    public object? LuaState { get; }
    public object? Parent { get; }
}

/// <summary>Arguments exposed by the host Lua C API adapter for one registered method call.</summary>
public interface ILuaEventBindingContext
{
    int ArgumentCount { get; }
    object? GetLuaObject(int stackIndex);
    int ToInteger(int stackIndex);
    string ToString(int stackIndex);
}

/// <summary>LuaWrapper bridge for RegisterTLuaObject and RegisterMethod.</summary>
public interface ILuaEventRegistrar
{
    void RegisterLuaObject(
        string className,
        Func<object?, object?, LuaEventObject> constructor,
        string methodName,
        Func<ILuaEventBindingContext, int> method);
}

/// <summary>LuaWrapper bridge for TLua.FunctionExists/CallFunction.</summary>
public interface ILuaEventFunctionRuntime
{
    bool FunctionExists(string functionName);
    void CallFunction(string functionName, params int[] arguments);
}

/// <summary>
/// Port of M2Engine/LuaScript/LuaEvent.pas.
/// The source contains a count but no named event enum; names are registered by numeric slot.
/// It also intentionally leaves DoEvent's Boolean result False even after invoking Lua.
/// </summary>
public static class LuaEvent
{
    public const int LUAEVENTCOUNT = 60;

    /// <summary>Global event-name table equivalent to sLuaEvent[0..59].</summary>
    public static readonly string[] sLuaEvent = new string[LUAEVENTCOUNT];

    static LuaEvent()
    {
        // Delphi managed strings are initialized to empty strings. C# reference arrays
        // default to null, so establish the same initial state for every event slot.
        Array.Fill(sLuaEvent, string.Empty);
    }

    /// <summary>Equivalent to new_event: creates TEvent with the Lua state and optional parent.</summary>
    public static LuaEventObject CreateEvent(object? luaState, object? parent = null) => new(luaState, parent);

    /// <summary>Equivalent to RegisterLuaEvent; registers the TEvent class and its bind method.</summary>
    public static void RegisterLuaEvent(ILuaEventRegistrar registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);
        registrar.RegisterLuaObject("TEvent", CreateEvent, "bind", Bind);
    }

    /// <summary>
    /// Implements the Lua C callback. The event object is read from stack slot 1 but unused,
    /// as in Delphi; slots 2 and 3 provide the event index and Lua function name.
    /// </summary>
    public static int Bind(ILuaEventBindingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.ArgumentCount < 1)
            return 0;

        _ = context.GetLuaObject(1);
        int functionType = context.ToInteger(2);
        string functionName = context.ToString(3);
        sLuaEvent[functionType] = functionName;
        return 0;
    }

    /// <summary>Invokes the registered Lua function with the original fixed arguments [1, 2].</summary>
    public static bool DoEvent(int index, ILuaEventFunctionRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        // Keep the source behavior even if a caller assigns null through the public table.
        string functionName = sLuaEvent[index] ?? string.Empty;
        if (functionName.Length == 0)
            return false;

        if (runtime.FunctionExists(functionName))
            runtime.CallFunction(functionName, 1, 2);

        // Delphi initializes Result=False and never changes it; retain that observable behavior.
        return false;
    }

    /// <summary>
    /// Matches the BaseObject overload. Delphi accepts the object but does not pass it to Lua,
    /// instead making the same CallFunction(name, [1, 2]) call as the parameterless overload.
    /// </summary>
    public static bool DoEvent(int index, object? baseObject, ILuaEventFunctionRuntime runtime)
    {
        _ = baseObject;
        return DoEvent(index, runtime);
    }
}
