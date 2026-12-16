namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed port of the independent Sabuk castle rules from Castle.pas.
/// The Delphi maps, guild/player objects, INI storage, monster factory and
/// broadcast/script systems are represented by the interfaces below.
/// </summary>
public sealed class CastleDefenseSlot
{
    public int X { get; set; }
    public int Y { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Open { get; set; }
    public int HitPoints { get; set; }
    public ICastleDefenseObject? Object { get; set; }
}

public sealed record CastleAttacker(ICastleGuild Guild, string GuildName, DateTime AttackDate);

public sealed class CastleRules
{
    public string Name { get; set; } = "沙巴克";
    public string MapName { get; set; } = "3";
    public string PalaceMapName { get; set; } = "0150";
    public string SecretMapName { get; set; } = "D701";
    public string HomeMapName { get; set; } = "3";
    public int HomeX { get; set; } = 644;
    public int HomeY { get; set; } = 290;
    public int WarRangeX { get; set; } = 100;
    public int WarRangeY { get; set; } = 100;
    public int PalaceDoorX { get; set; } = 631;
    public int PalaceDoorY { get; set; } = 274;
    public int TaxRatePercent { get; set; } = 5;
    public int DailyGoldLimit { get; set; } = 2_000_000;
    public int GoldLimit { get; set; } = 10_000_000;
    public int StartWarHour { get; set; } = 20;
    public int StartWarDays { get; set; } = 4;
    public uint WarDurationMilliseconds { get; set; } = 3 * 60 * 60 * 1000;
    public uint EndWarningMilliseconds { get; set; } = 10 * 60 * 1000;
    public uint CaptureDelayMilliseconds { get; set; } = 10 * 60 * 1000;
}

public interface ICastleGuild
{
    string Name { get; }
    bool IsAllyGuild(ICastleGuild? other);
}

public interface ICastlePlayer
{
    ICastleGuild? Guild { get; }
    bool IsAdminMode { get; }
    bool IsDead { get; }
    int GuildRankNumber { get; }
    long Gold { get; set; }
    long GoldMaximum { get; }
    string HomeMapName { get; }
    void AddGold(long amount);
    void NotifyGoldChanged();
    void ChangePkStatus(bool enabled);
    void MarkNameColorChanged();
    void MoveToRandomHome(string mapName);
}

public interface ICastleMap
{
    string Name { get; }
}

public interface ICastleDefenseObject
{
    bool IsGhost { get; }
    bool IsDead { get; set; }
    int X { get; }
    int Y { get; }
    int HitPoints { get; set; }
    int MaximumHitPoints { get; }
    uint LastStruckTick { get; }
    bool StoneMode { get; set; }
    void RefreshStatus();
}

public interface ICastleDoor : ICastleDefenseObject
{
    bool IsOpen { get; }
    void Open();
    void Close();
}

public interface ICastleRepository
{
    IReadOnlyList<string> LoadCastleMapNames(string castleKey);
    void SaveCastle(string castleKey, CastleRules rules, string ownGuildName,
        DateTime changeDate, DateTime warDate, DateTime incomeDate,
        int totalGold, int todayIncome, IReadOnlyList<string> mapNames,
        IReadOnlyList<CastleAttacker> attackers);
}

public interface ICastleRuntime
{
    DateTime Now { get; }
    uint TickCount { get; }
    int LocalServerIndex { get; }
    int GetMapServerIndex(string mapName);
    ICastleMap? FindMap(string mapName);
    ICastleGuild? FindGuild(string name);
    IReadOnlyList<ICastlePlayer> GetPlayersInMap(ICastleMap? map, int x, int y, int radius);
    ICastleDefenseObject? SpawnDefenseObject(string mapName, CastleDefenseSlot slot);
    void Broadcast(string message);
    void Log(string message);
    void RefreshName(ICastlePlayer player);
    void RefreshHeroName(ICastlePlayer player);
    void ExecuteGuildScript(ICastleGuild guild, string label);
}

/// <summary>Castle war state and rules. Tick comparisons intentionally use unchecked uint subtraction.</summary>
public sealed class UserCastle
{
    public const int MaximumArchers = 12;
    public const int MaximumGuards = 4;

    private readonly ICastleRuntime _runtime;
    private readonly ICastleRepository _repository;
    private readonly List<CastleAttacker> _attackers = new();
    private readonly List<ICastleGuild> _warGuilds = new();
    private readonly List<ICastleMap> _additionalMaps = new();
    private uint _startWarTick;
    private uint _saveTick;

    public UserCastle(string key, CastleRules rules, ICastleRuntime runtime, ICastleRepository repository)
    {
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Rules = rules ?? throw new ArgumentNullException(nameof(rules));
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        MainDoor = new CastleDefenseSlot { X = 672, Y = 330, Name = "MainDoor", Open = true, HitPoints = 2000 };
        LeftWall = new CastleDefenseSlot { X = 624, Y = 278, Name = "LeftWall", HitPoints = 2000 };
        CenterWall = new CastleDefenseSlot { X = 627, Y = 278, Name = "CenterWall", HitPoints = 2000 };
        RightWall = new CastleDefenseSlot { X = 634, Y = 271, Name = "RightWall", HitPoints = 2000 };
        Archers = Enumerable.Range(0, MaximumArchers).Select(_ => new CastleDefenseSlot { Name = "弓箭手", HitPoints = 2000 }).ToArray();
        Guards = Enumerable.Range(0, MaximumGuards).Select(_ => new CastleDefenseSlot { Name = "守卫", HitPoints = 2000 }).ToArray();
        ChangeDate = WarDate = IncomeDate = runtime.Now;
    }

    public string Key { get; }
    public CastleRules Rules { get; }
    public ICastleGuild? MasterGuild { get; private set; }
    public string OwnGuildName { get; private set; } = string.Empty;
    public ICastleMap? CastleMap { get; private set; }
    public ICastleMap? PalaceMap { get; private set; }
    public ICastleMap? SecretMap { get; private set; }
    public CastleDefenseSlot MainDoor { get; }
    public CastleDefenseSlot LeftWall { get; }
    public CastleDefenseSlot CenterWall { get; }
    public CastleDefenseSlot RightWall { get; }
    public CastleDefenseSlot[] Archers { get; }
    public CastleDefenseSlot[] Guards { get; }
    public DateTime ChangeDate { get; private set; }
    public DateTime WarDate { get; private set; }
    public DateTime IncomeDate { get; private set; }
    public int TotalGold { get; private set; }
    public int TodayIncome { get; private set; }
    public bool StartWarRequested { get; private set; }
    public bool UnderWar { get; private set; }
    public bool EndWarningShown { get; private set; }
    public IReadOnlyList<CastleAttacker> Attackers => _attackers;
    public IReadOnlyList<ICastleGuild> WarGuilds => _warGuilds;

    public void SetOwner(ICastleGuild? guild)
    {
        MasterGuild = guild;
        OwnGuildName = guild?.Name ?? string.Empty;
        ChangeDate = _runtime.Now;
        Save();
    }

    public void Initialize()
    {
        MasterGuild = _runtime.FindGuild(OwnGuildName);
        CastleMap = _runtime.FindMap(Rules.MapName);
        PalaceMap = _runtime.FindMap(Rules.PalaceMapName);
        SecretMap = _runtime.FindMap(Rules.SecretMapName);
        _additionalMaps.Clear();
        foreach (string mapName in _repository.LoadCastleMapNames(Key))
        {
            ICastleMap? map = _runtime.FindMap(mapName);
            if (map is not null && !_additionalMaps.Any(existing => ReferenceEquals(existing, map)))
                _additionalMaps.Add(map);
        }

        if (_runtime.GetMapServerIndex(Rules.MapName) != _runtime.LocalServerIndex)
            return;
        if (CastleMap is null)
        {
            _runtime.Log($"城堡所在地图不存在: {Rules.MapName}");
            return;
        }

        Spawn(MainDoor, CastleMap);
        Spawn(LeftWall, CastleMap);
        Spawn(CenterWall, CastleMap);
        Spawn(RightWall, CastleMap);
        foreach (CastleDefenseSlot archer in Archers)
            if (archer.HitPoints > 0) Spawn(archer, CastleMap);
        foreach (CastleDefenseSlot guard in Guards)
            if (guard.HitPoints > 0) Spawn(guard, CastleMap);
    }

    private void Spawn(CastleDefenseSlot slot, ICastleMap map)
    {
        slot.Object = _runtime.SpawnDefenseObject(map.Name, slot);
        if (slot.Object is null)
            _runtime.Log($"城堡防御单位生成失败: {slot.Name}");
        else
            slot.Object.HitPoints = slot.HitPoints;
    }

    public bool IsInWarArea(ICastleMap? map, int x, int y)
    {
        if (map is null) return false;
        if (ReferenceEquals(map, CastleMap) && Math.Abs(Rules.HomeX - x) < Rules.WarRangeX && Math.Abs(Rules.HomeY - y) < Rules.WarRangeY)
            return true;
        return ReferenceEquals(map, PalaceMap) || ReferenceEquals(map, SecretMap) || _additionalMaps.Any(m => ReferenceEquals(m, map));
    }

    public bool IsMember(ICastlePlayer? player) => player?.Guild is not null && IsMasterGuild(player.Guild);
    public bool IsMasterGuild(ICastleGuild? guild) => MasterGuild is not null && ReferenceEquals(MasterGuild, guild);
    public bool IsAttackGuild(ICastleGuild? guild) => guild is not null && _warGuilds.Any(g => !ReferenceEquals(g, MasterGuild) && ReferenceEquals(g, guild));
    public bool IsAttackAllyGuild(ICastleGuild? guild) => guild is not null && _warGuilds.Any(g => !ReferenceEquals(g, MasterGuild) && g.IsAllyGuild(guild));
    public bool IsDefenseGuild(ICastleGuild? guild) => UnderWar && ReferenceEquals(guild, MasterGuild);
    public bool IsDefenseAllyGuild(ICastleGuild? guild) => UnderWar && MasterGuild?.IsAllyGuild(guild) == true;
    public bool CanGetCastle(ICastleGuild guild)
    {
        if (unchecked(_runtime.TickCount - _startWarTick) <= Rules.CaptureDelayMilliseconds)
            return false;
        foreach (ICastlePlayer player in _runtime.GetPlayersInMap(PalaceMap, 0, 0, 1000))
            if (!player.IsAdminMode && !player.IsDead && !ReferenceEquals(player.Guild, guild))
                return false;
        return true;
    }

    public bool Capture(ICastleGuild guild)
    {
        ArgumentNullException.ThrowIfNull(guild);
        if (UnderWar && !CanGetCastle(guild)) return false;
        ICastleGuild? previous = MasterGuild;
        if (previous is not null && !ReferenceEquals(previous, guild))
            _runtime.ExecuteGuildScript(previous, "@LostCastle");
        MasterGuild = guild;
        OwnGuildName = guild.Name;
        ChangeDate = _runtime.Now;
        Save();
        _runtime.Broadcast($"{Rules.Name}: {OwnGuildName}");
        _runtime.ExecuteGuildScript(guild, "@GetCastle");
        return true;
    }

    public void Run()
    {
        if (_runtime.GetMapServerIndex(Rules.MapName) != _runtime.LocalServerIndex) return;
        DateTime now = _runtime.Now;
        if (IncomeDate.Date != now.Date)
        {
            TodayIncome = 0;
            IncomeDate = now;
            StartWarRequested = false;
        }
        if (!StartWarRequested && !UnderWar && now.Hour == Rules.StartWarHour)
            StartScheduledWar(now.Date);

        ClearGhostSlots(Guards);
        ClearGhostSlots(Archers);
        if (UnderWar)
        {
            SetWallsStoneMode(false);
            uint elapsed = unchecked(_runtime.TickCount - _startWarTick);
            uint warningAt = Rules.WarDurationMilliseconds > Rules.EndWarningMilliseconds
                ? Rules.WarDurationMilliseconds - Rules.EndWarningMilliseconds : 0;
            if (!EndWarningShown && elapsed > warningAt)
            {
                EndWarningShown = true;
                _runtime.Broadcast($"{Rules.Name} 战争即将结束，剩余 {Rules.EndWarningMilliseconds / 60000} 分钟");
            }
            if (elapsed > Rules.WarDurationMilliseconds)
                StopWallConquestWar();
        }
        else
        {
            SetWallsStoneMode(true);
        }
    }

    public bool StartWar()
    {
        if (StartWarRequested || UnderWar) return false;
        StartScheduledWar(_runtime.Now.Date);
        return UnderWar;
    }

    private void StartScheduledWar(DateTime date)
    {
        StartWarRequested = true;
        if (IncomeDate.Date != date)
        {
            TodayIncome = 0;
            IncomeDate = _runtime.Now;
        }
        _warGuilds.Clear();
        for (int i = _attackers.Count - 1; i >= 0; i--)
        {
            CastleAttacker attacker = _attackers[i];
            if (attacker.AttackDate.Date != date) continue;
            UnderWar = true;
            EndWarningShown = false;
            WarDate = _runtime.Now;
            _startWarTick = _runtime.TickCount;
            _warGuilds.Add(attacker.Guild);
            _attackers.RemoveAt(i);
        }
        if (!UnderWar) return;
        if (MasterGuild is not null) _warGuilds.Add(MasterGuild);
        RefreshCastleAreaNames();
        Save();
        _runtime.Broadcast($"{Rules.Name} 攻城战开始");
        MainDoorControl(close: true);
    }

    public void StopWar()
    {
        if (!UnderWar) return;
        SetWallsStoneMode(false);
        if (!EndWarningShown)
        {
            uint elapsed = unchecked(_runtime.TickCount - _startWarTick);
            uint warningAt = Rules.WarDurationMilliseconds > Rules.EndWarningMilliseconds
                ? Rules.WarDurationMilliseconds - Rules.EndWarningMilliseconds : 0;
            if (elapsed < warningAt) _startWarTick = unchecked(_runtime.TickCount - warningAt);
            EndWarningShown = true;
            _runtime.Broadcast($"{Rules.Name} 战争即将在 {Rules.EndWarningMilliseconds / 60000} 分钟后结束");
        }
    }

    public void StopWallConquestWar()
    {
        UnderWar = false;
        _warGuilds.Clear();
        foreach (ICastlePlayer player in _runtime.GetPlayersInMap(CastleMap, Rules.HomeX, Rules.HomeY, 100))
        {
            player.ChangePkStatus(false);
            player.MarkNameColorChanged();
            _runtime.RefreshHeroName(player);
            if (!ReferenceEquals(player.Guild, MasterGuild))
                player.MoveToRandomHome(player.HomeMapName);
        }
        _runtime.Broadcast($"{Rules.Name} 攻城战结束");
    }

    private void RefreshCastleAreaNames()
    {
        foreach (ICastlePlayer player in _runtime.GetPlayersInMap(PalaceMap, Rules.HomeX, Rules.HomeY, 100))
        {
            _runtime.RefreshName(player);
            _runtime.RefreshHeroName(player);
        }
    }

    private static void ClearGhostSlots(IEnumerable<CastleDefenseSlot> slots)
    {
        foreach (CastleDefenseSlot slot in slots)
            if (slot.Object?.IsGhost == true) slot.Object = null;
    }

    private void SetWallsStoneMode(bool enabled)
    {
        foreach (CastleDefenseSlot slot in new[] { LeftWall, CenterWall, RightWall })
            if (slot.Object is not null) slot.Object.StoneMode = enabled;
    }

    public int GetHomeX() => Rules.HomeX - 4 + Random.Shared.Next(9);
    public int GetHomeY() => Rules.HomeY - 4 + Random.Shared.Next(9);
    public string GetMapName() => Rules.MapName;
    public int InPalaceGuildCount() => _warGuilds.Count;

    public bool IsInPalace(int x, int y, ICastlePlayer? player)
    {
        if (player is not null && IsMember(player)) return true;
        foreach (CastleDefenseSlot wall in new[] { LeftWall, CenterWall, RightWall })
            if (wall.Object is { IsDead: true } obj && obj.X == x && obj.Y == y) return true;
        return false;
    }

    public bool AddAttacker(ICastleGuild guild, DateTime date)
    {
        ArgumentNullException.ThrowIfNull(guild);
        if (_attackers.Any(a => ReferenceEquals(a.Guild, guild))) return false;
        _attackers.Add(new CastleAttacker(guild, guild.Name, date));
        Save();
        return true;
    }

    public bool AddAttacker(ICastleGuild guild, int day) => AddAttacker(guild, AddDateTimeOfDay(_runtime.Now, day));
    public bool AddAttacker(ICastleGuild guild) => AddAttacker(guild, Rules.StartWarDays);

    // Mirrors M2Share.AddDateTimeOfDay, including its one-based positive offset,
    // unchanged non-positive input, and non-leap month table.
    private static DateTime AddDateTimeOfDay(DateTime dateTime, int day)
    {
        if (day <= 0) return dateTime;
        day--;
        int year = dateTime.Year;
        int month = dateTime.Month;
        int dayOfMonth = dateTime.Day;
        ReadOnlySpan<int> monthDays = [0, 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
        while (true)
        {
            int daysInMonth = monthDays[month];
            if (daysInMonth >= dayOfMonth + day) break;
            day = dayOfMonth + day - daysInMonth - 1;
            dayOfMonth = 1;
            if (month < 12)
            {
                month++;
                continue;
            }
            month = 1;
            if (year == 99)
            {
                year = 2000;
                continue;
            }
            year++;
        }
        dayOfMonth += day;
        return new DateTime(year, month, dayOfMonth, 0, 0, 0, dateTime.Kind);
    }

    public string GetWarDate() => _attackers.Count == 0 ? string.Empty : FormatAttackDate(_attackers[0].AttackDate);

    public string GetAttackWarList()
    {
        var result = new System.Text.StringBuilder();
        DateTime? current = null;
        int currentLength = 0;
        foreach (CastleAttacker attacker in _attackers)
        {
            if (current?.Date != attacker.AttackDate.Date)
            {
                if (result.Length > 0) result.Append('\\');
                current = attacker.AttackDate.Date;
                result.Append(FormatAttackDate(current.Value)).Append('\\');
                currentLength = 0;
            }
            string name = $"\"{attacker.GuildName}\"";
            if (currentLength > 40) { result.Append('\\'); currentLength = 0; }
            result.Append(name);
            currentLength += name.Length;
        }
        return result.ToString();
    }

    private static string FormatAttackDate(DateTime date) =>
        FormattableString.Invariant($"{date.Year}年{date.Month}月{date.Day}日");

    public void AddTaxGold(int gold)
    {
        int income = (int)Math.Round(gold * (Rules.TaxRatePercent / 100.0), MidpointRounding.ToEven);
        if (TodayIncome + income <= Rules.DailyGoldLimit)
            TodayIncome += income;
        else if (TodayIncome >= Rules.DailyGoldLimit)
            income = 0;
        else
        {
            income = Rules.DailyGoldLimit - TodayIncome;
            TodayIncome = Rules.DailyGoldLimit;
        }
        if (income > 0) TotalGold = (int)Math.Min((long)Rules.GoldLimit, (long)TotalGold + income);
        if (unchecked(_runtime.TickCount - _saveTick) > 10 * 60 * 1000) _saveTick = _runtime.TickCount;
    }

    // Delphi return codes: 1 success, -1 unauthorized, -2 insufficient castle/player gold,
    // -3 recipient/castle capacity exceeded, -4 invalid amount.
    public int WithdrawGold(ICastlePlayer player, int amount)
    {
        if (amount <= 0) return -4;
        if (!IsMasterGuild(player.Guild) || player.GuildRankNumber != 1) return -1;
        if (amount > TotalGold) return -2;
        if (player.Gold + amount > player.GoldMaximum) return -3;
        TotalGold -= amount;
        player.AddGold(amount);
        player.NotifyGoldChanged();
        return 1;
    }

    public int DepositGold(ICastlePlayer player, int amount)
    {
        if (amount <= 0) return -4;
        if (!IsMasterGuild(player.Guild) || player.GuildRankNumber != 1) return -1;
        if (amount > player.Gold) return -2;
        if ((long)TotalGold + amount > Rules.GoldLimit) return -3;
        player.Gold -= amount;
        TotalGold += amount;
        player.NotifyGoldChanged();
        return 1;
    }

    public void MainDoorControl(bool close)
    {
        if (MainDoor.Object is not ICastleDoor door || door.IsGhost) return;
        if (close && door.IsOpen) door.Close();
        else if (!close && !door.IsOpen) door.Open();
    }

    public bool RepairDoor() => Repair(MainDoor, refreshAlways: true);
    public bool RepairWall(int wallIndex) => wallIndex switch
    {
        1 => Repair(LeftWall, refreshAlways: true),
        2 => Repair(CenterWall, refreshAlways: true),
        3 => Repair(RightWall, refreshAlways: true),
        _ => false
    };

    private bool Repair(CastleDefenseSlot slot, bool refreshAlways)
    {
        ICastleDefenseObject? target = slot.Object;
        if (target is null || UnderWar || target.HitPoints >= target.MaximumHitPoints ||
            unchecked(_runtime.TickCount - target.LastStruckTick) <= 60_000)
            return false;
        target.HitPoints = target.MaximumHitPoints;
        if (target.IsDead)
        {
            target.IsDead = false;
            if (target is ICastleDoor door) door.Close();
        }
        if (refreshAlways || target is ICastleDoor) target.RefreshStatus();
        return true;
    }

    public void Save() => _repository.SaveCastle(Key, Rules, OwnGuildName, ChangeDate, WarDate, IncomeDate,
        TotalGold, TodayIncome, _additionalMaps.Select(m => m.Name).ToArray(), _attackers.ToArray());
}

/// <summary>Thread-safe collection and lookup helpers used by the original TCastleManager.</summary>
public sealed class CastleManager
{
    private readonly object _sync = new();
    private readonly List<UserCastle> _castles = new();

    public void Add(UserCastle castle)
    {
        ArgumentNullException.ThrowIfNull(castle);
        lock (_sync) _castles.Add(castle);
    }

    public UserCastle? Find(string name)
    {
        lock (_sync) return _castles.FirstOrDefault(c => string.Equals(c.Rules.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public UserCastle? GetCastle(int index)
    {
        lock (_sync) return index >= 0 && index < _castles.Count ? _castles[index] : null;
    }

    public IReadOnlyList<UserCastle> Snapshot()
    {
        lock (_sync) return _castles.ToArray();
    }

    public UserCastle? FindByGuild(ICastleGuild? guild)
    {
        if (guild is null) return null;
        lock (_sync) return _castles.FirstOrDefault(c => c.IsMasterGuild(guild));
    }

    public UserCastle? FindWarArea(ICastleMap? map, int x, int y)
    {
        lock (_sync) return _castles.FirstOrDefault(c => c.IsInWarArea(map, x, y));
    }

    public UserCastle? FindCastleEnvironment(ICastleMap? map)
    {
        if (map is null) return null;
        lock (_sync) return _castles.FirstOrDefault(c => ReferenceEquals(c.CastleMap, map));
    }

    public void RunAll()
    {
        foreach (UserCastle castle in Snapshot()) castle.Run();
    }

    public void SaveAll()
    {
        foreach (UserCastle castle in Snapshot()) castle.Save();
    }
}

/*
 * Integration coverage notes:
 * - Initialization persistence is only partially ported: Initialize can load additional map
 *   names, and Save writes the current state, but ICastleRepository has no operation for loading
 *   the Delphi Setup/Defense values, attackers, or persisted defender HP/positions. The host must
 *   supply those values before Initialize; this unit does not claim restart persistence parity.
 * - The original Delphi LoadConfig/SaveConfigFile INI parser, AttackSabukWall.txt parser,
 *   server-map selection, exact monster-class validation and defender respawn bootstrapping
 *   require host-specific repository/runtime adapters and are not duplicated here.
 * - The original GotoLable hooks for every guild member, hero/PK display side effects,
 *   and game-log records for deposits/withdrawals require the server actor adapters.
 * - The source StopWallconquestWar contains a likely defect: it asks for a player count
 *   but never fills the local list before iterating. This port uses the intended player query.
 * - TCastleManager's legacy file list loading and UI gold/name list formatting are not included.
 */
