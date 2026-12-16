using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Runtime services used by the legacy ground-item object. The original Delphi unit
/// reaches into g_Config, UserEngine, Envir and M2Share globals; these are explicit
/// integration points so the port does not fabricate server state or log output.
/// </summary>
public interface IItemEventRuntime
{
    uint TickCount { get; }
    uint ClearDropOnFloorItemTime { get; }
    uint FloorItemCanPickUpTime { get; }
    IItemStandardRecord? GetStandardItem(ushort itemIndex);
    void LogItemDisappear(string mapName, int x, int y, string itemName, int makeIndex, string description);
    void ReportItemManagerException(Exception exception);
}

public interface IItemEnvironment
{
    bool IsInstanceMap { get; }
    bool IsInstanceMapCreated { get; }
    string MapName { get; }
    bool DeleteFromMap(int x, int y, ItemObject item);
}

public interface IItemOwnerState
{
    bool IsGhost { get; }
}

public interface IItemStandardRecord
{
    byte NeedIdentify { get; }
    string Name { get; }
}

/// <summary>Small managed representation of Grobal2.TUserItem fields used here.</summary>
public struct ItemUserRecord
{
    public int MakeIndex { get; set; }
    public ushort Index { get; set; }
}

public enum ItemGameObjectKind
{
    None,
    Item
}

/// <summary>Base fields corresponding to ObjGame.TGameObject.</summary>
public abstract class GameObject
{
    protected GameObject(IItemEventRuntime runtime)
    {
        Runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        AddedTick = runtime.TickCount;
    }

    protected IItemEventRuntime Runtime { get; }
    public ItemGameObjectKind Kind { get; protected set; }
    public uint AddedTick { get; set; }
    public int MapX { get; set; }
    public int MapY { get; set; }
}

/// <summary>
/// Managed port of TItemObject. Packed TUserItem layout is intentionally not
/// represented here; its wire/storage layout belongs to the shared Grobal2 port.
/// </summary>
public sealed class ItemObject : GameObject, IDisposable
{
    public ItemObject(IItemEventRuntime runtime) : base(runtime)
    {
        Kind = ItemGameObjectKind.Item;
        Name = string.Empty;
        DatabaseName = string.Empty;
        Looks = 0;
        AnimationCount = 0;
        Reserved = 0;
        Count = 0;
        CanBePickedUpBy = null;
        DroppedBy = null;
        CanPickUpTick = 0;
        Environment = null;
        IsGhost = false;
        GhostTick = 0;
        RunTick = runtime.TickCount;
        Color = byte.MaxValue;
        UserItem = default;
        FloorItemCanPickUpTime = runtime.FloorItemCanPickUpTime;
    }

    public ushort Looks { get; set; }
    public ushort AnimationCount { get; set; }
    /// <summary>Legacy team-pickup flag: 0 permits teammates, 1 forbids them.</summary>
    public byte Reserved { get; set; }
    public byte Color { get; set; }
    public int Count { get; set; }
    public object? CanBePickedUpBy { get; set; }
    public object? DroppedBy { get; set; }
    public uint CanPickUpTick { get; set; }
    public uint FloorItemCanPickUpTime { get; set; }
    public ItemUserRecord UserItem { get; set; }
    public string Name { get; set; }
    public string DatabaseName { get; set; }
    public IItemEnvironment? Environment { get; set; }
    public bool IsGhost { get; private set; }
    public bool IsDeathDrop { get; set; }
    public bool IsHumanOrHeroDrop { get; set; }
    public bool IsNpcThrownItem { get; set; }
    public uint GhostTick { get; private set; }
    public uint RunTick { get; set; }

    public void Run()
    {
        if (!IsGhost)
        {
            if (Elapsed(Runtime.TickCount, AddedTick) > Runtime.ClearDropOnFloorItemTime)
            {
                IsGhost = true;
                GhostTick = Runtime.TickCount;
            }

            // Legacy behavior: uncreated instance maps discard their floor items.
            // Delphi casts m_PEnvir and immediately reads the instance-map flags,
            // so a missing environment raises and is handled by the manager scan.
            var environment = Environment!;
            if (environment.IsInstanceMap && !environment.IsInstanceMapCreated)
            {
                IsGhost = true;
                GhostTick = Runtime.TickCount;
            }
        }

        if (!IsGhost)
        {
            if (CanBePickedUpBy is not null || DroppedBy is not null)
            {
                if (Elapsed(Runtime.TickCount, CanPickUpTick) > FloorItemCanPickUpTime)
                {
                    CanBePickedUpBy = null;
                    DroppedBy = null;
                }

                if (IsGhostOwner(CanBePickedUpBy))
                    CanBePickedUpBy = null;
                if (IsGhostOwner(DroppedBy))
                    DroppedBy = null;
            }
        }
        else if (Environment is { } environment)
        {
            // DeleteFromMap's result was ignored by the Pascal implementation.
            _ = environment.DeleteFromMap(MapX, MapY, this);

            var standardItem = Runtime.GetStandardItem(UserItem.Index);
            if (standardItem is { NeedIdentify: 1 })
            {
                Runtime.LogItemDisappear(environment.MapName, MapX, MapY, standardItem.Name,
                    UserItem.MakeIndex, "到时清理");
            }

            Environment = null;
        }
    }

    public void MakeGhost()
    {
        IsGhost = true;
        GhostTick = Runtime.TickCount;
        // Source deliberately leaves Environment set until Run/Destroy removes the item.
    }

    public void Dispose()
    {
        if (Environment is { } environment)
        {
            _ = environment.DeleteFromMap(MapX, MapY, this);
            Environment = null;
        }
    }

    internal static uint Elapsed(uint now, uint then) => unchecked(now - then);

    private static bool IsGhostOwner(object? owner) => owner switch
    {
        IItemOwnerState state => state.IsGhost,
        TBaseObject actor => actor.m_boGhost,
        _ => false
    };
}

/// <summary>
/// Managed port of TItemManager, including its incremental 5 ms scan budget and
/// five-minute delayed disposal list. It intentionally keeps the source's
/// single-threaded, unsynchronized list semantics.
/// </summary>
public sealed class ItemManager : IDisposable
{
    private readonly IItemEventRuntime _runtime;
    private readonly List<ItemObject?> _items = new();
    private readonly List<ItemObject> _freeItems = new();
    private int _nextItemIndex;

    public ItemManager(IItemEventRuntime runtime) =>
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));

    public int ItemCount => _items.Count;

    // Delphi TGList.Add stores nil pointers. A nil entry is observed later by
    // scans/lookups, while TObject.Free is nil-safe during manager disposal.
    public void AddItem(ItemObject? item) => _items.Add(item);

    public ItemObject? FindItem(IItemEnvironment environment, ItemObject item)
    {
        foreach (var entry in _items)
        {
            ItemObject candidate = entry!;
            if (!candidate.IsGhost && ReferenceEquals(candidate.Environment, environment) && ReferenceEquals(candidate, item))
                return candidate;
        }
        return null;
    }

    public ItemObject? FindItem(IItemEnvironment environment, int x, int y)
    {
        foreach (var entry in _items)
        {
            ItemObject item = entry!;
            if (!item.IsGhost && ReferenceEquals(item.Environment, environment) && item.MapX == x && item.MapY == y)
                return item;
        }
        return null;
    }

    public ItemObject? FindItem(IItemEnvironment environment, int x, int y, ItemObject item)
    {
        foreach (var entry in _items)
        {
            ItemObject candidate = entry!;
            // The source compares candidate identity, then reads coordinates from the argument.
            if (!candidate.IsGhost && ReferenceEquals(candidate.Environment, environment) && ReferenceEquals(candidate, item) &&
                item.MapX == x && item.MapY == y)
                return item;
        }
        return null;
    }

    /// <summary>Returns matching items in the inclusive square around (x,y), as in Delphi.</summary>
    public int FindItems(IItemEnvironment environment, int x, int y, int range, IList<ItemObject>? result = null)
    {
        var count = 0;
        foreach (var entry in _items)
        {
            ItemObject item = entry!;
            if (!item.IsGhost && ReferenceEquals(item.Environment, environment) &&
                Math.Abs((long)item.MapX - x) <= range && Math.Abs((long)item.MapY - y) <= range)
            {
                count++;
                result?.Add(item);
            }
        }
        return count;
    }

    public void Run()
    {
        var startedAt = _runtime.TickCount;
        var index = _nextItemIndex;
        var timeLimitReached = false;

        try
        {
            while (index < _items.Count)
            {
                ItemObject item = _items[index]!;
                if (!item.IsGhost && ItemObject.Elapsed(_runtime.TickCount, item.RunTick) > 250)
                {
                    item.RunTick = _runtime.TickCount;
                    item.Run();
                }

                if (item.IsGhost)
                {
                    _freeItems.Add(item);
                    _items.RemoveAt(index);
                    continue;
                }

                index++;
                if (ItemObject.Elapsed(_runtime.TickCount, startedAt) > 5)
                {
                    timeLimitReached = true;
                    _nextItemIndex = index;
                    break;
                }
            }

            if (!timeLimitReached)
                _nextItemIndex = 0;
        }
        catch (Exception exception)
        {
            _runtime.ReportItemManagerException(exception);
        }

        for (var i = _freeItems.Count - 1; i >= 0; i--)
        {
            ItemObject item = _freeItems[i]!;
            if (ItemObject.Elapsed(_runtime.TickCount, item.GhostTick) > 5 * 60 * 1000)
            {
                _freeItems.RemoveAt(i);
                item.Dispose();
            }
        }
    }

    public void Dispose()
    {
        foreach (var item in _items)
            item?.Dispose();
        foreach (var item in _freeItems)
            item?.Dispose();
        _items.Clear();
        _freeItems.Clear();
    }
}
