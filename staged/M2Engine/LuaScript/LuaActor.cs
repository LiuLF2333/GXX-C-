using System.Runtime.CompilerServices;

namespace GameOfGeeM2.CSharp.M2Engine.LuaScript;

/// <summary>Lua C API calls used by the actor bridge; an adapter binds the project's Lua binding library.</summary>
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

    private static int GetGold(object target, IntPtr luaState, int parameterIndexStart, int parameterCount)
    {
        _ = parameterIndexStart;
        _ = parameterCount;
        if (target is not ILuaBaseActor actor) throw new InvalidCastException("TActor.gold requires a TBaseObject-compatible instance.");
        // The Delphi getter returns one Lua stack value.
        GetApi(target).PushInteger(luaState, actor.Gold);
        return 1;
    }

    private static int SetGold(object target, IntPtr luaState, int parameterIndexStart, int parameterCount)
    {
        _ = parameterCount;
        if (target is not ILuaBaseActor actor) throw new InvalidCastException("TActor.gold requires a TBaseObject-compatible instance.");
        // Preserve source order: write m_nGold first, then cast/call TPlayObject.GoldChanged.
        actor.Gold = GetApi(target).ToInteger(luaState, parameterIndexStart);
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

    private static ILuaActorApi GetApi(object target) =>
        target is LuaActorProxy proxy ? proxy.Api : LuaActorRegistration.RequireApiFor(target);
}

/// <summary>
/// Registration and existing-instance bridge for the source unit. Construction from Lua is
/// deliberately absent because the original TActor constructor callback is commented out.
/// </summary>
public static class LuaActorRegistration
{
    private static readonly ConditionalWeakTable<object, ApiHolder> TargetApis = new();
    private static readonly object Sync = new();
    private static ILuaActorApi? _registeredApi;
    private static LuaActorClassInfo? _classInfo;

    public static LuaActorClassInfo RegisterLuaActor(ILuaActorApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        lock (Sync)
        {
            if (_registeredApi is not null && !ReferenceEquals(_registeredApi, api))
                throw new InvalidOperationException("TActor has already been registered with a different Lua state adapter.");
            _registeredApi = api;
            _classInfo ??= new LuaActorClassInfo(api);
            api.RegisterClass(_classInfo);
            return _classInfo;
        }
    }

    public static LuaActorDelegate RegisterExistingActor(ILuaActorApi api, string instanceName, ILuaBaseActor instance)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceName);
        ArgumentNullException.ThrowIfNull(instance);
        LuaActorClassInfo classInfo = RegisterLuaActor(api);
        TargetApis.Remove(instance);
        TargetApis.Add(instance, new ApiHolder(api));
        object? instanceInfo = api.RegisterExisting(instanceName, instance, classInfo);
        // In Delphi the delegate is allocated, while both constructor/destructor OnClick hooks remain commented out.
        return new LuaActorDelegate(api, instanceInfo, instance);
    }

    internal static ILuaActorApi RequireApiFor(object target)
    {
        if (TargetApis.TryGetValue(target, out ApiHolder? holder)) return holder.Api;
        lock (Sync) return _registeredApi ?? throw new InvalidOperationException("Register TActor with a Lua state before invoking its callbacks.");
    }

    private sealed record ApiHolder(ILuaActorApi Api);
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

// Provides the class callback with the adapter that owns a registered instance while keeping
// the actor model independent from any concrete Lua C API package.
internal sealed class LuaActorProxy : ILuaBaseActor
{
    public LuaActorProxy(ILuaActorApi api, ILuaBaseActor target) { Api = api; Target = target; }
    public ILuaActorApi Api { get; }
    public ILuaBaseActor Target { get; }
    public int Gold { get => Target.Gold; set => Target.Gold = value; }
}
