using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// First-stage port of the data/index and object-registry portions of Delphi TUserEngine.
/// The original unit is a 11,000-line game-server coordinator; its map, DB, protocol,
/// monster-AI and event loops are represented by explicit host contracts below and are
/// not silently replaced with no-op behavior.
/// </summary>
public sealed class UserEngine : IDisposable
{
    private readonly ReaderWriterLockSlim _playersLock = new(LockRecursionPolicy.NoRecursion);
    private readonly ReaderWriterLockSlim _heroesLock = new(LockRecursionPolicy.NoRecursion);
    private readonly ReaderWriterLockSlim _monstersLock = new(LockRecursionPolicy.NoRecursion);
    private readonly ReaderWriterLockSlim _itemsLock = new(LockRecursionPolicy.NoRecursion);
    private readonly ReaderWriterLockSlim _mapCountsLock = new(LockRecursionPolicy.NoRecursion);
    private readonly ReaderWriterLockSlim _dummyLogonsLock = new(LockRecursionPolicy.NoRecursion);

    private readonly List<IPlayerObject> _players = new();
    private readonly List<IHeroObject> _heroes = new();
    private readonly List<MonsterInfo> _monsters = new();
    private readonly List<StandardItem> _items = new();
    private readonly List<MapMonsterCount> _mapMonsterCounts = new();
    private readonly List<DummyLogon> _dummyLogons = new();
    private readonly Dictionary<string, (int Index, StandardItem Item)> _itemsByName =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly IUserEngineHost _host;
    private bool _disposed;

    public UserEngine(IUserEngineHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public int MonsterCount
    {
        get
        {
            _monstersLock.EnterReadLock();
            try { return _monsters.Count; }
            finally { _monstersLock.ExitReadLock(); }
        }
    }

    public int OnlinePlayObject => SnapshotPlayers().Count;
    public int OnlineRealPlayObject => SnapshotPlayers().Count(p => !p.IsDummy);
    public int PlayObjectCount => SnapshotPlayers().Count;
    public int OfflineCount => SnapshotPlayers().Count(p => p.IsOffline);
    public int ReallyCount => SnapshotPlayers().Count(p => !p.IsOffline && !p.IsDummy);
    public int DummyObjectCount => SnapshotPlayers().Count(p => p.IsDummy);

    /// <summary>Registers an already-created player object; character names are case-insensitive.</summary>
    public bool AddPlayObject(IPlayerObject player)
    {
        ArgumentNullException.ThrowIfNull(player);
        _playersLock.EnterWriteLock();
        try
        {
            if (_players.Any(p => Same(p.CharacterName, player.CharacterName))) return false;
            _players.Add(player);
            return true;
        }
        finally { _playersLock.ExitWriteLock(); }
    }

    public bool RemovePlayObject(IPlayerObject player)
    {
        ArgumentNullException.ThrowIfNull(player);
        _playersLock.EnterWriteLock();
        try { return _players.Remove(player); }
        finally { _playersLock.ExitWriteLock(); }
    }

    public IPlayerObject? GetPlayObject(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        _playersLock.EnterReadLock();
        try
        {
            foreach (var player in _players)
            {
                if (Same(player.CharacterName, name))
                {
                    if (player.IsGhost || (player.IsPasswordLocked && player.IsObserverMode && player.IsAdminMode))
                        return null;
                    return player;
                }
            }
            return null;
        }
        finally { _playersLock.ExitReadLock(); }
    }

    public IPlayerObject? GetPlayObject(IPlayerObject? player)
    {
        if (player is null) return null;
        _playersLock.EnterReadLock();
        try { return _players.FirstOrDefault(p => ReferenceEquals(p, player)); }
        finally { _playersLock.ExitReadLock(); }
    }

    public IPlayerObject? GetPlayObjectOfAccount(string account) =>
        SnapshotPlayers().FirstOrDefault(p => Same(p.Account, account));

    public IPlayerObject? GetPlayObjectExOfOffline(string account) =>
        SnapshotPlayers().FirstOrDefault(p => p.IsOffline && Same(p.Account, account));

    public IPlayerObject? GetPlayObjectExOfOffline(string account, string characterName) =>
        SnapshotPlayers().FirstOrDefault(p => p.IsOffline && Same(p.Account, account) && Same(p.CharacterName, characterName));

    public int GetDummyObjectCount(string? mapName)
    {
        var players = SnapshotPlayers();
        return players.Count(p => p.IsDummy && (mapName is null || Same(p.MapName, mapName)));
    }

    public bool HumanIsLogined(string account, string characterName) =>
        _host.CheckHumanInSaveList(account, characterName) || SnapshotPlayers().Any(p =>
            Same(p.Account, account) && Same(p.CharacterName, characterName) && !p.IsGhost);

    public bool FindDummyLogon(string characterName)
    {
        _dummyLogonsLock.EnterReadLock();
        try { return _dummyLogons.Any(d => Same(d.CharacterName, characterName)); }
        finally { _dummyLogonsLock.ExitReadLock(); }
    }

    public void AddDummyLogon(DummyLogon dummy)
    {
        ArgumentNullException.ThrowIfNull(dummy);
        _dummyLogonsLock.EnterWriteLock();
        try { _dummyLogons.Add(dummy with { }); }
        finally { _dummyLogonsLock.ExitWriteLock(); }
    }

    public bool DelDummyLogon(string characterName)
    {
        _dummyLogonsLock.EnterWriteLock();
        try
        {
            var index = _dummyLogons.FindIndex(d => Same(d.CharacterName, characterName));
            if (index < 0) return false;
            _dummyLogons.RemoveAt(index);
            return true;
        }
        finally { _dummyLogonsLock.ExitWriteLock(); }
    }

    /// <summary>Creates a dummy through the engine host, then registers it as a player.</summary>
    public bool RegenDummyObject(DummyLogon dummy)
    {
        ArgumentNullException.ThrowIfNull(dummy);
        if (GetPlayObject(dummy.CharacterName) is not null) return false;
        var player = _host.CreateDummy(dummy);
        if (player is null) return false;
        player.HomeMap = _host.GetHomeMap(player, out var homeX, out var homeY);
        player.HomeX = homeX;
        player.HomeY = homeY;
        return AddPlayObject(player);
    }

    /// <summary>Finds a monster using the source's case-insensitive lower-bound binary search.</summary>
    public bool FindMonster(string name, out int index)
    {
        _monstersLock.EnterReadLock();
        try
        {
            var low = 0;
            var high = _monsters.Count - 1;
            var found = false;
            while (low <= high)
            {
                var mid = low + ((high - low) >> 1);
                var compare = Compare(_monsters[mid].Name, name);
                if (compare < 0) low = mid + 1;
                else
                {
                    high = mid - 1;
                    if (compare == 0) found = true;
                }
            }
            index = low;
            return found;
        }
        finally { _monstersLock.ExitReadLock(); }
    }

    public void SetMonsterCatalog(IEnumerable<MonsterInfo> monsters)
    {
        ArgumentNullException.ThrowIfNull(monsters);
        var replacement = monsters.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
        _monstersLock.EnterWriteLock();
        try { _monsters.Clear(); _monsters.AddRange(replacement); }
        finally { _monstersLock.ExitWriteLock(); }
    }

    public MonsterInfo? GetMonInfo(string name) => FindMonster(name, out var index) ? GetMonsterAt(index, name) : null;
    public int GetMonRace(string name) => GetMonInfo(name)?.Race ?? -1;
    public int GetMonRaceImg(string name) => GetMonInfo(name)?.RaceImage ?? -1;

    public bool GetMonRaceImgAndAppearance(string name, out byte raceImage, out ushort appearance, out byte race)
    {
        var info = GetMonInfo(name);
        if (info is null)
        {
            raceImage = 0; appearance = 0; race = 0;
            return false;
        }
        raceImage = info.RaceImage;
        appearance = info.Appearance;
        race = info.Race;
        return true;
    }

    public string GetMonName(int race)
    {
        _monstersLock.EnterReadLock();
        try { return _monsters.FirstOrDefault(m => m.Race == race)?.Name ?? string.Empty; }
        finally { _monstersLock.ExitReadLock(); }
    }

    /// <summary>Rebuilds the one-based item lookup used by Delphi StdItemList.</summary>
    public void SetStandardItems(IEnumerable<StandardItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _itemsLock.EnterWriteLock();
        try
        {
            _items.Clear();
            _items.AddRange(items);
            _itemsByName.Clear();
            for (var i = 0; i < _items.Count; i++)
                _itemsByName.TryAdd(_items[i].Name, (i, _items[i]));
        }
        finally { _itemsLock.ExitWriteLock(); }
    }

    public StandardItem? GetStdItem(int oneBasedIndex)
    {
        var index = oneBasedIndex - 1;
        _itemsLock.EnterReadLock();
        try { return index >= 0 && index < _items.Count && _items[index].Name.Length != 0 ? _items[index] : null; }
        finally { _itemsLock.ExitReadLock(); }
    }

    public StandardItem? GetStdItem(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        _itemsLock.EnterReadLock();
        try { return _itemsByName.TryGetValue(name, out var entry) ? entry.Item : null; }
        finally { _itemsLock.ExitReadLock(); }
    }

    /// <summary>
    /// Looks up an item name and writes the one-based source index only on success.
    /// The Delphi API uses a <c>var</c> parameter and leaves its caller's value untouched
    /// when the name is empty or missing.
    /// </summary>
    public StandardItem? GetStdItemEx(string name, ref int oneBasedIndex)
    {
        if (string.IsNullOrEmpty(name)) return null;
        _itemsLock.EnterReadLock();
        try
        {
            if (!_itemsByName.TryGetValue(name, out var entry)) return null;
            oneBasedIndex = entry.Index + 1;
            return entry.Item;
        }
        finally { _itemsLock.ExitReadLock(); }
    }

    public int GetStdItemWeight(int oneBasedIndex)
    {
        var index = oneBasedIndex - 1;
        _itemsLock.EnterReadLock();
        try { return index >= 0 && index < _items.Count ? _items[index].Weight : 0; }
        finally { _itemsLock.ExitReadLock(); }
    }
    public string GetStdItemName(int oneBasedIndex) => GetStdItem(oneBasedIndex)?.Name ?? string.Empty;

    public string GetStdItemChangeName(UserItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var standard = GetStdItem(item.Index);
        if (standard is null) return string.Empty;
        return item.Values.Length > 13 && item.Values[13] == 1 && item.Name.Length != 0 ? item.Name : standard.Name;
    }

    public int AddMapMonGenCount(string mapName, int count)
    {
        _mapCountsLock.EnterWriteLock();
        try
        {
            var entryIndex = _mapMonsterCounts.FindIndex(x => Same(x.MapName, mapName));
            if (entryIndex >= 0)
            {
                var updated = _mapMonsterCounts[entryIndex] with
                {
                    MonsterCount = unchecked(_mapMonsterCounts[entryIndex].MonsterCount + count)
                };
                _mapMonsterCounts[entryIndex] = updated;
                return updated.MonsterCount;
            }
            var entry = new MapMonsterCount(mapName, count, unchecked((uint)Environment.TickCount), unchecked((uint)Environment.TickCount));
            _mapMonsterCounts.Add(entry);
            return entry.MonsterCount;
        }
        finally { _mapCountsLock.ExitWriteLock(); }
    }

    public MapMonsterCount? GetMapMonGenCount(string mapName)
    {
        _mapCountsLock.EnterReadLock();
        try { return _mapMonsterCounts.FirstOrDefault(x => Same(x.MapName, mapName)); }
        finally { _mapCountsLock.ExitReadLock(); }
    }

    public IReadOnlyList<MapMonsterCount> GetMapMonsterCounts()
    {
        _mapCountsLock.EnterReadLock();
        try { return _mapMonsterCounts.Select(x => x with { }).ToArray(); }
        finally { _mapCountsLock.ExitReadLock(); }
    }

    public IReadOnlyList<IPlayerObject> PlayersOnMap(string mapName) =>
        SnapshotPlayers().Where(p => Same(p.MapName, mapName) && !p.IsGhost).ToArray();

    public int GetMapOfRangeHumanCount(string mapName, int x, int y, int range) =>
        SnapshotPlayers().Count(p => !p.IsGhost && Same(p.MapName, mapName) &&
            AbsInt32Unchecked(unchecked(p.X - x)) < range && AbsInt32Unchecked(unchecked(p.Y - y)) < range);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _playersLock.Dispose();
        _heroesLock.Dispose();
        _monstersLock.Dispose();
        _itemsLock.Dispose();
        _mapCountsLock.Dispose();
        _dummyLogonsLock.Dispose();
    }

    private List<IPlayerObject> SnapshotPlayers()
    {
        _playersLock.EnterReadLock();
        try { return _players.ToList(); }
        finally { _playersLock.ExitReadLock(); }
    }

    private MonsterInfo? GetMonsterAt(int index, string name)
    {
        _monstersLock.EnterReadLock();
        try { return index >= 0 && index < _monsters.Count && Same(_monsters[index].Name, name) ? _monsters[index] : null; }
        finally { _monstersLock.ExitReadLock(); }
    }

    private static bool Same(string? left, string? right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static int Compare(string left, string right) =>
        StringComparer.OrdinalIgnoreCase.Compare(left, right);

    // M2Server builds with overflow checking disabled. Delphi Abs(Int32.MinValue)
    // therefore retains the negative bit pattern instead of raising an exception.
    private static int AbsInt32Unchecked(int value) => value == int.MinValue ? int.MinValue : Math.Abs(value);
}

/// <summary>
/// Adapter boundary for TUserEngine operations that construct world entities or require
/// Delphi-owned map/session/configuration state. Implementations must preserve source rules.
/// </summary>
public interface IUserEngineHost
{
    /// <summary>Forwards to DataEngine.CheckHumanInSaveList; Delphi compares queued save identities case-sensitively.</summary>
    bool CheckHumanInSaveList(string account, string characterName);
    IPlayerObject? CreateDummy(DummyLogon dummy);
    string GetHomeMap(IPlayerObject player, out int x, out int y);
}

public interface IPlayerObject
{
    string CharacterName { get; }
    string Account { get; }
    string MapName { get; }
    int X { get; }
    int Y { get; }
    bool IsGhost { get; }
    bool IsOffline { get; }
    bool IsDummy { get; }
    bool IsPasswordLocked { get; }
    bool IsObserverMode { get; }
    bool IsAdminMode { get; }
    string HomeMap { get; set; }
    int HomeX { get; set; }
    int HomeY { get; set; }
}

public interface IHeroObject
{
    string CharacterName { get; }
    string OwnerAccount { get; }
}

public sealed record MonsterInfo(string Name, byte Race, byte RaceImage, ushort Appearance);
public sealed record StandardItem(string Name, int Weight);
public sealed record UserItem(ushort Index, string Name, int[] Values);
public sealed record DummyLogon(string CharacterName, string MapName, int X, int Y);

/// <summary>
/// Mutable counterpart of Delphi TMapMonGenCount. Tick values are unsigned 32-bit
/// GetTickCount values; arithmetic crossing wraparound must be unchecked.
/// </summary>
public sealed record MapMonsterCount(string MapName, int MonsterCount, uint NoHumanTick, uint MakeMonsterTick)
{
    public int ClearCount { get; set; }
    public bool NoHuman { get; set; } = true;
    public int MonsterRate { get; set; } = 10;
    public uint RegenMonsterTime { get; set; } = 200;
}
