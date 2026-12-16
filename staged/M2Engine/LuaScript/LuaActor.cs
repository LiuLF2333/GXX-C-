using System.Runtime.CompilerServices;

namespace GameOfGeeM2.CSharp.M2Engine.LuaScript;

/// <summary>
/// Lua C API calls used by the actor bridge. Hosts should keep one adapter instance
/// per Lua state and reuse it for actor registration and callbacks.
/// </summary>
public interface ILuaActorApi
{
    void RegisterClass(LuaActorClassInfo classInfo);
    object? GetObjectInfo(object target);
    void CallObjectEvent(object? instanceInfo, string eventName, params object?[] arguments);
    object? RegisterExisting(string instanceName, object instance, LuaActorClassInfo classInfo);
    int ToInteger(IntPtr luaState, int index);
    void PushInteger(IntPtr luaState, long value);
}

/// <summary>The state and operations exposed by ObjBase.TBaseObject to scripts.</summary>
public interface ILuaBaseActor
{
    int Gold { get; set; }
}

/// <summary>TPlayObject-specific callback used by the original gold setter.</summary>
public interface ILuaPlayableActor : ILuaBaseActor
{
    void GoldChanged();
}

public delegate int LuaActorPropertyGetter(object target, IntPtr luaState, int parameterIndexStart, int parameterCount);
public delegate int LuaActorPropertySetter(object target, IntPtr luaState, int parameterIndexStart, int parameterCount);
public delegate int LuaActorMethod(object target, IntPtr luaState, int parameterIndexStart, int parameterCount);

public sealed record LuaActorProperty(string Name, LuaActorPropertyGetter Getter, LuaActorPropertySetter Setter);
public sealed record LuaActorMethodBinding(string Name, LuaActorMethod Callback);

/// <summary>Immutable counterpart of pLua's TLuaClassInfo for TActor.</summary>
public sealed class LuaActorClassInfo
{
    internal LuaActorClassInfo(ILuaActorApi api)
    {
        ClassName = "TActor";
        Properties = [new LuaActorProperty("gold", GetGold, SetGold)];
        Methods = [new LuaActorMethodBinding("levelup", LevelUp)];
        Api = api;
    }

    public string ClassName { get; }
    public IReadOnlyList<LuaActorProperty> Properties { get; }
    public IReadOnlyList<LuaActorMethodBinding> Methods { get; }
    internal ILuaActorApi Api { get; }

    private int GetGold(object target, IntPtr luaState, int parameterIndexStart, int parameterCount)
    {
        _ = parameterIndexStart;
        _ = parameterCount;
        if (target is not ILuaBaseActor actor) throw new InvalidCastException("TActor.gold requires a TBaseObject-compatible instance.");
        // On the Win32 target pLua declares lua_Integer as PtrInt, so the LongWord
        // argument is sign-extended when passed to lua_pushinteger.
        Api.PushInteger(luaState, actor.Gold);
        return 1;
    }

    private int SetGold(object target, IntPtr luaState, int parameterIndexStart, int parameterCount)
    {
        _ = parameterCount;
        if (target is not ILuaBaseActor actor) throw new InvalidCastException("TActor.gold requires a TBaseObject-compatible instance.");
        // Preserve source order: write m_nGold first, then cast/call TPlayObject.GoldChanged.
        actor.Gold = Api.ToInteger(luaState, parameterIndexStart);
        if (actor is not ILuaPlayableActor player) throw new InvalidCastException("Setting TActor.gold requires a TPlayObject-compatible instance.");
        player.GoldChanged();
        return 0;
    }

    private int LevelUp(object target, IntPtr luaState, int parameterIndexStart, int parameterCount)
    {
        _ = luaState;
        _ = parameterIndexStart;
        _ = parameterCount;
        if (target is not ILuaBaseActor actor) throw new InvalidCastException("TActor.levelup requires a TBaseObject-compatible instance.");
        object? instanceInfo = Api.GetObjectInfo(actor);
        Api.CallObjectEvent(instanceInfo, "levelup", Array.Empty<object?>());
        // The Delphi method invokes the event but reports zero Lua return values.
        return 0;
    }
}

/// <summary>
/// Registration and existing-instance bridge for the source unit. Construction from Lua is
/// deliberately absent because the original TActor constructor callback is commented out.
/// </summary>
public static class LuaActorRegistration
{
    private static readonly ConditionalWeakTable<ILuaActorApi, Registration> Registrations = new();
    private static readonly object Sync = new();

    public static LuaActorClassInfo RegisterLuaActor(ILuaActorApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        lock (Sync)
        {
            Registration registration = Registrations.GetValue(api,
                static key => new Registration(new LuaActorClassInfo(key)));
            if (!registration.Registered)
            {
                // Delphi registers the class once when each Lua state is created.
                // Keep class callbacks bound to that state's adapter.
                api.RegisterClass(registration.ClassInfo);
                registration.Registered = true;
            }
            return registration.ClassInfo;
        }
    }

    public static LuaActorDelegate RegisterExistingActor(ILuaActorApi api, string instanceName, ILuaBaseActor instance)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(instance);
        LuaActorClassInfo classInfo = RegisterLuaActor(api);
        object? instanceInfo = api.RegisterExisting(instanceName, instance, classInfo);
        // In Delphi the delegate is allocated, while both constructor/destructor OnClick hooks remain commented out.
        return new LuaActorDelegate(api, instanceInfo, instance);
    }

    private sealed class Registration(LuaActorClassInfo classInfo)
    {
        public LuaActorClassInfo ClassInfo { get; } = classInfo;
        public bool Registered { get; set; }
    }
}

/// <summary>Owns only the Lua object event link; native click hooking stays disabled like the Delphi source.</summary>
public sealed class LuaActorDelegate : IDisposable
{
    private readonly ILuaActorApi _api;
    private readonly object? _instanceInfo;
    private bool _disposed;

    internal LuaActorDelegate(ILuaActorApi api, object? instanceInfo, ILuaBaseActor target)
    {
        _api = api;
        _instanceInfo = instanceInfo;
        Target = target;
    }

    public ILuaBaseActor Target { get; }
    public bool NativeClickHookInstalled => false;

    /// <summary>Can be called by a host if it independently routes a click; source has no active hookup.</summary>
    public void ClickHandler(object? sender = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _api.CallObjectEvent(_instanceInfo, "OnClick", Array.Empty<object?>());
    }

    public void Dispose() => _disposed = true;
}
