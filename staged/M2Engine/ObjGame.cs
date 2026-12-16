using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Ordinals from M2Definition.TObjGame, preserved for shared map dispatch.</summary>
public enum TObjGame : byte
{
    Obj_None = 0,
    Obj_Actor = 1,
    Obj_Item = 2,
    Obj_Event = 3,
    Obj_Gate = 4,
    Obj_Switch = 5,
    Obj_MapEvent = 6,
    Obj_Door = 7,
    Obj_Roon = 8,
    Obj_MapEffect = 9
}

/// <summary>
/// Narrow runtime dependency for the multimedia timer used by MyGetTickCount.
/// Production hosts should bind this to timeGetTime or their shared game tick source.
/// </summary>
public interface IObjGameRuntime
{
    uint TickCount { get; }
}

/// <summary>Equivalent of the TMerchant.MakeGhost call made by TGateObject.Destroy.</summary>
public interface IObjGameMerchant
{
    void MakeGhost();
}

public sealed class ObjGameSystemRuntime : IObjGameRuntime
{
    public static readonly ObjGameSystemRuntime Instance = new();
    private ObjGameSystemRuntime() { }
    public uint TickCount => unchecked((uint)Environment.TickCount64);
}

/// <summary>Equivalent field layout and initialization behavior of Delphi TGameObject.</summary>
public class TGameObject : IDisposable
{
    private readonly IObjGameRuntime _runtime;
    private bool _disposed;

    public TGameObject(IObjGameRuntime? runtime = null)
    {
        _runtime = runtime ?? ObjGameSystemRuntime.Instance;
        m_ObjGame = TObjGame.Obj_None;
        m_dwAddTime = _runtime.TickCount;
        m_nMapX = 0;
        m_nMapY = 0;
    }

    public TObjGame m_ObjGame;
    public uint m_dwAddTime;
    public int m_nMapX;
    public int m_nMapY;

    protected IObjGameRuntime Runtime => _runtime;
    public bool IsDisposed => _disposed;

    public virtual void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Gate/teleport map object. NPC lifetime remains owned by the server's merchant
/// manager; destruction only requests the original MakeGhost transition.
/// </summary>
public sealed class TGateObject : TGameObject
{
    public TGateObject(IObjGameRuntime? runtime = null) : base(runtime)
    {
        m_ObjGame = TObjGame.Obj_Gate;
        m_boFlag = false;
        m_nSMapX = -1;
        m_nSMapY = -1;
        m_sSMapNO = string.Empty;
        m_sDMapNO = string.Empty;
        // Delphi used IntToStr(NativeInt(Self)); an opaque stable per-instance ID is
        // the managed equivalent without exposing or retaining an unsafe pointer.
        m_sName = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this)
            .ToString(System.Globalization.CultureInfo.InvariantCulture);
        m_dwRunTick = Runtime.TickCount;
        m_dwRunTime = 0;
        m_boCenter = true;
        m_DEnvir = null;
        m_BindNPC = null;
    }

    public string m_sName = string.Empty;
    public int m_nSMapX;
    public int m_nSMapY;
    public bool m_boFlag;
    // m_SEnvir was commented out in the source.
    public object? m_DEnvir;
    public string m_sSMapNO = string.Empty;
    public string m_sDMapNO = string.Empty;
    public uint m_dwRunTick;
    public uint m_dwRunTime;
    public bool m_boCenter;
    public object? m_BindNPC;

    public override void Dispose()
    {
        if (IsDisposed) return;
        if (m_BindNPC is not null)
        {
            if (m_BindNPC is not IObjGameMerchant merchant)
                throw new InvalidCastException("The bound gate NPC must implement IObjGameMerchant.");
            merchant.MakeGhost();
        }
        base.Dispose();
    }
}

/// <summary>Mutable door runtime status from M2Definition.TDoorStatus.</summary>
public sealed class TDoorStatus
{
    public bool bo01;
    public bool boOpened;
    public uint dwOpenTick;
    public int nRefCount;
    public int n04;
}

/// <summary>Map door object corresponding to Delphi TDoorObject.</summary>
public sealed class TDoorObject : TGameObject
{
    public TDoorObject(IObjGameRuntime? runtime = null) : base(runtime)
    {
        m_ObjGame = TObjGame.Obj_Door;
        m_n08 = 0;
        m_Status = null;
    }

    public int m_n08;
    public TDoorStatus? m_Status;
}
