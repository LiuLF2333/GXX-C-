// Managed integration port of M2Engine/PathFindClient.pas.
//
// The M2-specific unit duplicates the weighted-wave algorithm from the client's
// PathFind.pas and changes only the live-scene walkability policy plus global
// horse/config reads. The algorithm itself is shared with the staged client port;
// this facade keeps the M2 source names and injects those formerly-global facts.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using GameOfGeeM2.CSharp.ClientHge;

namespace GameOfGeeM2.CSharp.M2Engine.ClientPathFinding;

public enum TTerrainTypes : byte { ttNormal, ttSand, ttForest, ttRoad, ttObstacle, ttPath }

public readonly record struct TTerrainParam(Color CellColor, string CellLabel, int MoveCost);

public static class TerrainParams
{
    public static readonly TTerrainParam[] Values =
    [
        new(Color.White, "平地", 4), new(Color.Olive, "沙地", 6),
        new(Color.Green, "树林", 10), new(Color.Silver, "马路", 2),
        new(Color.Black, "障碍物", -1), new(Color.Red, "路径", 0)
    ];
}

public readonly record struct TCellParams(TTerrainTypes TerrainType, bool OnPath);
public readonly record struct TWaveCell(int X, int Y, int Cost, int Direction);
public delegate int TGetCostFunc(int x, int y, int direction, int pathWidth);

/// <summary>Live state formerly read from g_MySelf and g_ClientConfig.</summary>
public interface IM2ClientPathfindingHost
{
    int MapWidth { get; }
    int MapHeight { get; }
    bool IsMounted { get; }
    bool HorseRun3GridEnabled { get; }
    bool NewCanWalk(int mapX, int mapY);
    bool NewCanWalkIgnoringMonsters(int mapX, int mapY);
}

/// <summary>
/// Fixed-width source declarations. TMapInfo is explicitly packed to match the twelve
/// byte Delphi record; TMapHeader stores its short string as a length byte plus bytes.
/// These structures are retained for clients of this unit; pathfinding itself does not
/// use MapData in the original implementation.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 12)]
public struct TMapInfo
{
    public ushort wBkImg, wMidImg, wFrImg;
    public byte btDoorIndex, btDoorOffset, btAniFrame, btAniTick, btArea, btLight;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TMapHeader
{
    public ushort wWidth, wHeight;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public byte[] sTitle;
    public double UpdateDate;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 23)] public byte[] Reserved;
}

/// <summary>
/// M2 facade over the shared client weighted-wave implementation. It deliberately keeps
/// map dimensions, horse state, and collision policy at the host boundary rather than
/// inventing a second algorithm or reading unavailable Delphi globals.
/// </summary>
public class TPathMap
{
    protected readonly PathMap Core;
    private TGetCostFunc? _getCostFunc;

    public TPathMap() : this(new PathMap()) { }

    protected TPathMap(PathMap core)
    {
        Core = core;
        Core.ScopeValue = 120;
    }

    public int Width { get => Core.Width; set => Core.Width = value; }
    public int Height { get => Core.Height; set => Core.Height = value; }
    public Point[]? Path { get => Core.Path; set => Core.Path = value; }
    public Point[]? RunPath { get => Core.RunPath; set => Core.RunPath = value; }
    public GameOfGeeM2.CSharp.ClientHge.PathMapCell[,] PathMapArray
    {
        get => Core.PathMapArray;
        set => Core.PathMapArray = value;
    }
    public Rectangle ClientRect => Core.ClientRect;
    public int ScopeValue { get => Core.ScopeValue; set => Core.ScopeValue = value; }
    public bool StartFind { get => Core.StartFind; set => Core.StartFind = value; }
    public int PathWidth { get => Core.PathWidth; set => Core.PathWidth = value; }
    public bool IsRun3Grid => Core.IsRun3Grid;
    public TGetCostFunc? GetCostFunc
    {
        get => _getCostFunc;
        set
        {
            _getCostFunc = value;
            Core.GetCostFunc = value is null ? null : (x, y, direction, pathWidth) => value(x, y, direction, pathWidth);
        }
    }

    public void GetClientRect(int x1, int y1, int x2, int y2) => Core.GetClientRect(x1, y1, x2, y2);
    public void FindPathOnMap(int x, int y) => Core.FindPathOnMap(x, y);
    public void WalkToRun() => Core.WalkToRun();
    public int MapX(int x) => Core.MapX(x);
    public int MapY(int y) => Core.MapY(y);
    public int LoaclX(int x) => Core.LocalX(x);
    public int LoaclY(int y) => Core.LocalY(y);

    public void FindPath(int startX, int startY, int stopX, int stopY)
    {
        Core.FindPath(startX, startY, stopX, stopY, PathWidth);
    }

    public virtual void Stop() => Core.Stop();
}

/// <summary>
/// M2's source-named legend-map wrapper. The two PlayScene walk checks preserve the
/// normal and monster-excluding collision modes; diagonal steps retain the source's 1.5x cost.
/// </summary>
public sealed class TLegendMap : TPathMap
{
    private readonly IM2ClientPathfindingHost _host;
    private readonly LegendMap _legendCore;
    private readonly SearchState _searchState;
    private readonly object _operationGate = new();
    private readonly object _pendingGate = new();
    private readonly object _cancellationGate = new();
    private readonly HashSet<CancellationTokenSource> _findCancellations = new();
    private bool _excludeMonster;
    private Task? _pendingFind;

    public TLegendMap(IM2ClientPathfindingHost host)
        : this(host, CreateCore(host)) { }

    private TLegendMap(IM2ClientPathfindingHost host, CoreBundle bundle) : base(bundle.Core)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _legendCore = bundle.Core;
        _searchState = bundle.State;
    }

    private static CoreBundle CreateCore(IM2ClientPathfindingHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var state = new SearchState();
        LegendMap? core = null;
        bool CanWalk(Func<int, int, bool> check, int x, int y)
        {
            if (state.IsCancellationRequested)
            {
                core?.Stop();
                return false;
            }
            return check(x, y);
        }

        core = new LegendMap((x, y) => CanWalk(host.NewCanWalk, x, y),
            (x, y) => CanWalk(host.NewCanWalkIgnoringMonsters, x, y))
        {
            Width = host.MapWidth,
            Height = host.MapHeight,
            HorsePresent = host.IsMounted,
            HorseRun3Grid = host.HorseRun3GridEnabled
        };
        return new CoreBundle(core, state);
    }

    public string Title { get => _legendCore.Title; set => _legendCore.Title = value ?? string.Empty; }
    public int FindCount => _legendCore.FindCount;
    public int BeginX => _legendCore.BeginX;
    public int BeginY => _legendCore.BeginY;
    public int EndX => _legendCore.EndX;
    public int EndY => _legendCore.EndY;
    public int FindX => _legendCore.FindX;
    public int FindY => _legendCore.FindY;
    public int PathPoisonIndex => _legendCore.PathPoisonIndex;
    public TMapInfo[][]? MapData { get; set; }

    /// <summary>Asynchronous counterpart of the Delphi auto-free TFindPathThread.</summary>
    public void Find(int startX, int startY, int stopX, int stopY, bool excludeMonster = false)
    {
        // Delphi's Find creates an auto-free worker and returns immediately. Its
        // Execute calls the four-argument FindPath overload, so PathSpace is 0.
        lock (_pendingGate)
        {
            _pendingFind = FindPathAsync(startX, startY, stopX, stopY, 0, excludeMonster);
        }
    }

    public async Task FindPathAsync(int startX, int startY, int stopX, int stopY, int pathSpace = 0,
        bool excludeMonster = false, CancellationToken cancellationToken = default)
    {
        var operationCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_cancellationGate)
            _findCancellations.Add(operationCancellation);

        try
        {
            await Task.Run(() =>
            {
                operationCancellation.Token.ThrowIfCancellationRequested();
                lock (_operationGate)
                {
                    operationCancellation.Token.ThrowIfCancellationRequested();
                    SetLiveConfig();
                    PathWidth = pathSpace;
                    _excludeMonster = excludeMonster;
                    _searchState.Set(operationCancellation);
                    // Only the operation that currently owns the shared LegendMap may
                    // stop it. Registering before taking _operationGate would let a
                    // canceled queued request terminate another active search.
                    using var cancellationRegistration = operationCancellation.Token.Register(_legendCore.Stop);
                    try
                    {
                        operationCancellation.Token.ThrowIfCancellationRequested();
                        _legendCore.FindPath(startX, startY, stopX, stopY, pathSpace, excludeMonster);
                        operationCancellation.Token.ThrowIfCancellationRequested();
                    }
                    finally
                    {
                        _searchState.Clear(operationCancellation);
                        if (operationCancellation.IsCancellationRequested)
                            _legendCore.Stop();
                    }
                }
            }, operationCancellation.Token).ConfigureAwait(false);
        }
        finally
        {
            lock (_cancellationGate)
            {
                _findCancellations.Remove(operationCancellation);
                operationCancellation.Dispose();
            }
        }
    }

    public Task? PendingFind => _pendingFind;

    public void FindPath(int stopX, int stopY, bool excludeMonster = false)
    {
        lock (_operationGate)
        {
            SetLiveConfig();
            _excludeMonster = excludeMonster;
            _legendCore.FindPath(stopX, stopY, excludeMonster);
        }
    }

    public void FindPath(int startX, int startY, int stopX, int stopY,
        int pathSpace = 0, bool excludeMonster = false)
    {
        lock (_operationGate)
        {
            SetLiveConfig();
            PathWidth = pathSpace;
            _excludeMonster = excludeMonster;
            _legendCore.FindPath(startX, startY, stopX, stopY, pathSpace, excludeMonster);
        }
    }

    public void SetStartPos(int startX, int startY, int pathSpace)
    {
        lock (_operationGate)
        {
            SetLiveConfig();
            PathWidth = pathSpace;
            _legendCore.SetStartPos(startX, startY, pathSpace);
        }
    }

    public override void Stop()
    {
        // StartFind is the cooperative cancellation flag checked by FillPathMap and
        // route reconstruction. Flip it before waiting for the operation lock, or the
        // lock would prevent an active search from ever reaching those checks.
        _legendCore.Stop();
        lock (_cancellationGate)
        {
            foreach (var cancellation in _findCancellations)
                cancellation.Cancel();
        }

        lock (_operationGate)
        {
            _legendCore.Stop();
            lock (_pendingGate)
                _pendingFind = null;
        }
    }

    private void SetLiveConfig()
    {
        _legendCore.Width = _host.MapWidth;
        _legendCore.Height = _host.MapHeight;
        _legendCore.HorsePresent = _host.IsMounted;
        _legendCore.HorseRun3Grid = _host.HorseRun3GridEnabled;
    }

    private sealed record CoreBundle(LegendMap Core, SearchState State);

    private sealed class SearchState
    {
        private CancellationTokenSource? _activeCancellation;

        public bool IsCancellationRequested => Volatile.Read(ref _activeCancellation)?.IsCancellationRequested == true;

        public void Set(CancellationTokenSource cancellation) => Volatile.Write(ref _activeCancellation, cancellation);

        public void Clear(CancellationTokenSource cancellation)
        {
            if (ReferenceEquals(Volatile.Read(ref _activeCancellation), cancellation))
                Volatile.Write(ref _activeCancellation, null);
        }
    }
}

/// <summary>Managed equivalent of the source's FreeOnTerminate route request.</summary>
public sealed class TFindPathThread : IDisposable
{
    private readonly Task _task;
    public TFindPathThread(TLegendMap map, int startX, int startY, int stopX, int stopY, bool excludeMonster = false)
    {
        ArgumentNullException.ThrowIfNull(map);
        _task = map.FindPathAsync(startX, startY, stopX, stopY, 0, excludeMonster);
    }
    public Task Completion => _task;
    public void Dispose() { /* Task lifetime is managed by the runtime. */ }
}
