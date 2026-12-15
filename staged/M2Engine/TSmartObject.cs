using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>A map path point as used by TSmartObject.MovePath.</summary>
public readonly record struct SmartMovePoint(int X, int Y);

/// <summary>
/// Shared smart-actor movement layer from ObjBase.pas. It owns the cached path cursor and
/// implements the source's walk/run choice and frozen-state gates. Map movement and protocol
/// side effects remain in IObjectRuntime, which is the adapter for the original environment.
/// </summary>
public partial class TSmartObject : TBaseObject
{
    // Delphi ObjBase stores the route in a mutable dynamic array. Keep one shared
    // backing array so TDummyObject's SetLength/Array.Resize operations and the
    // normal smart-object traversal cannot drift into duplicate path state.
    public SmartMovePoint[] m_MovePath = Array.Empty<SmartMovePoint>();

    public TSmartObject(TBaseObject.IObjectRuntime runtime, int statusCount = 64)
        : base(runtime, statusCount)
    {
        MoveIndex = -1;

        // ObjBase.pas:TSmartObject.Create seeds movement with a randomized
        // initial wait and starts the first-hit cooldown at construction time.
        // Without these assignments the managed fields stay at zero, making
        // newly-created actors immediately eligible to move and attack.
        uint moveTick = Runtime.TickCount;
        m_dwMoveTimeTick = unchecked(moveTick - (uint)Runtime.NextRandom(3000));
        m_dwHitTick = Runtime.TickCount;
    }

    public int MoveIndex { get; set; }
    public int m_nMoveIndex { get => MoveIndex; set => MoveIndex = value; }
    public bool IsDuanJin { get; set; }
    public bool IsCobwebWindingStatus { get; set; }
    /// <summary>Delphi ObjBase.pas source-name projections over the existing status state.</summary>
    public bool m_boDuanJin { get => IsDuanJin; set => IsDuanJin = value; }
    public bool m_boCobwebWindingStatus { get => IsCobwebWindingStatus; set => IsCobwebWindingStatus = value; }
    public uint LastRunPosAttackCount { get; set; }
    public IReadOnlyList<SmartMovePoint> MovePath => m_MovePath;

    /// <summary>Sets the source path and resets the zero-based path cursor.</summary>
    public void SetMovePath(IEnumerable<SmartMovePoint>? path)
    {
        m_MovePath = path is null ? Array.Empty<SmartMovePoint>() : new List<SmartMovePoint>(path).ToArray();
        MoveIndex = m_MovePath.Length == 0 ? -1 : 0;
    }

    public void ClearMovePath()
    {
        MoveIndex = -1;
        m_MovePath = Array.Empty<SmartMovePoint>();
    }

    /// <summary>Matches TSmartObject.WalkToNext: locked states reject movement.</summary>
    public virtual bool WalkToNext(int x, int y)
    {
        if (IsForeverFrozen || IsDingShen || IsTanHuan) return false;
        return WalkTo(GetNextDirection(X, Y, x, y), false);
    }

    /// <summary>Matches TSmartObject.RunToNext and delegates run packet/map behavior to the host.</summary>
    public virtual bool RunToNext(int x, int y)
    {
        if (IsForeverFrozen || IsDingShen || IsTanHuan) return false;
        return Runtime.RunTo(this, GetNextDirection(X, Y, x, y), false);
    }

    public override bool IsProperTarget(TBaseObject? target) => base.IsProperTarget(target);

    /// <summary>
    /// Consumes cached path points until the next actual move. Adjacent cells use walking;
    /// longer jumps use running. Failed movement clears the cached route as Delphi does.
    /// </summary>
    public virtual bool GotoNext()
    {
        bool moved = false;
        while (MoveIndex >= 0 && MoveIndex < m_MovePath.Length)
        {
            SmartMovePoint point = m_MovePath[MoveIndex];
            if (point.X == X && point.Y == Y)
            {
                MoveIndex++;
                continue;
            }

            bool adjacent = Math.Abs(point.X - X) <= 1 && Math.Abs(point.Y - Y) <= 1;
            bool stepMoved = adjacent ? WalkToNext(point.X, point.Y) : RunToNext(point.X, point.Y);
            if (!stepMoved) break;

            MoveIndex++;
            moved = true;
            if (MoveIndex < m_MovePath.Length) return true;
            break;
        }

        ClearMovePath();
        return moved;
    }

    public virtual bool GotoNext(IEnumerable<SmartMovePoint> path)
    {
        bool moved = false;
        int moveCount = 0;
        foreach (SmartMovePoint point in path)
        {
            if (moveCount >= 3) break;
            if (point.X == X && point.Y == Y) continue;
            bool adjacent = Math.Abs(point.X - X) <= 1 && Math.Abs(point.Y - Y) <= 1;
            bool stepMoved = adjacent ? WalkToNext(point.X, point.Y) : RunToNext(point.X, point.Y);
            if (!stepMoved) break;
            moveCount++;
            moved = true;
        }
        return moved;
    }

    /// <summary>Ports TAnimalObject.Wondering's 1-in-20 turn/walk cadence.</summary>
    public virtual void Wondering()
    {
        if (Runtime.NextRandom(20) != 0) return;
        if (Runtime.NextRandom(4) == 1)
            Runtime.TurnTo(this, Runtime.NextRandom(8));
        else if (Runtime.CanMove(this))
            WalkTo(Direction, false);
    }

    /// <summary>Eight-way direction mapping used by the Delphi direction helper.</summary>
    public static byte GetNextDirection(int fromX, int fromY, int toX, int toY)
        => M2ShareHelpers.GetNextDirection(fromX, fromY, toX, toY);
}
