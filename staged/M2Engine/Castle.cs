using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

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

public interface ICastleStateRepository : ICastleRepository
{
    CastleLoadResult LoadCastleState(string castleKey, DateTime now);
    CastleSaveResult SaveCastleState(string castleKey, CastlePersistedState state);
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
    private readonly List<string> _additionalMapNames = new();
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
        IReadOnlyList<string> mapNames;
        if (_repository is ICastleStateRepository stateRepository)
        {
            CastleLoadResult load = stateRepository.LoadCastleState(Key, _runtime.Now);
            if (load.ConfigError is not null)
                _runtime.Log($"读取城堡配置失败: {load.ConfigError.Message}");
            if (load.AttackersError is not null)
                _runtime.Log($"读取攻城列表失败: {load.AttackersError.Message}");

            if (load.ConfigExists && load.ConfigRead)
            {
                if (load.ConfigError is null)
                {
                    ApplyPersistedState(load.State);
                    mapNames = CastleFileCodec.MergeMapNames(
                        _additionalMapNames, load.State.MapNames);
                }
                else
                {
                    ApplyLoadedSetupDates(load.State, load.CompletedSetupDates);
                    mapNames = _additionalMapNames.ToArray();
                }
            }
            else
            {
                mapNames = _additionalMapNames.ToArray();
            }

            if (load.AttackersLoaded)
            {
                _attackers.Clear();
                foreach (CastleAttackerRecord attacker in load.State.Attackers)
                {
                    ICastleGuild? guild = _runtime.FindGuild(attacker.GuildName);
                    if (guild is not null)
                        _attackers.Add(new CastleAttacker(guild, attacker.GuildName, attacker.AttackDate));
                }
            }
        }
        else
        {
            mapNames = _repository.LoadCastleMapNames(Key);
        }

        MasterGuild = _runtime.FindGuild(OwnGuildName);
        CastleMap = _runtime.FindMap(Rules.MapName);
        PalaceMap = _runtime.FindMap(Rules.PalaceMapName);
        SecretMap = _runtime.FindMap(Rules.SecretMapName);
        _additionalMapNames.Clear();
        foreach (string mapName in mapNames)
            if (!string.IsNullOrEmpty(mapName))
                _additionalMapNames.Add(mapName);
        _additionalMaps.Clear();
        foreach (string mapName in mapNames)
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
        {
            slot.Object.HitPoints = slot.HitPoints;
            if (slot.Open && slot.Object is ICastleDoor door && !door.IsOpen)
                door.Open();
        }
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

    public void Save()
    {
        if (_repository is ICastleStateRepository stateRepository)
        {
            CastleSaveResult result = stateRepository.SaveCastleState(Key, CapturePersistedState());
            if (result.ConfigError is not null)
                _runtime.Log($"保存城堡配置失败: {result.ConfigError.Message}");
            if (result.AttackersError is not null)
                _runtime.Log($"保存攻城列表失败: {result.AttackersError.Message}");
            return;
        }

        _repository.SaveCastle(Key, Rules, OwnGuildName, ChangeDate, WarDate, IncomeDate,
            TotalGold, TodayIncome, _additionalMapNames.ToArray(), _attackers.ToArray());
    }

    private void ApplyPersistedState(CastlePersistedState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        CastleFileCodec.CopyPersistedRules(state.Rules, Rules);
        OwnGuildName = state.OwnGuildName;
        ChangeDate = state.ChangeDate;
        WarDate = state.WarDate;
        IncomeDate = state.IncomeDate;
        TotalGold = state.TotalGold;
        TodayIncome = state.TodayIncome;
        ApplySlot(MainDoor, state.MainDoor);
        ApplySlot(LeftWall, state.LeftWall);
        ApplySlot(CenterWall, state.CenterWall);
        ApplySlot(RightWall, state.RightWall);
        for (int i = 0; i < Archers.Length && i < state.Archers.Length; i++)
            ApplySlot(Archers[i], state.Archers[i]);
        for (int i = 0; i < Guards.Length && i < state.Guards.Length; i++)
            ApplySlot(Guards[i], state.Guards[i]);
    }

    private void ApplyLoadedSetupDates(CastlePersistedState state, int completedSetupDates)
    {
        if (completedSetupDates >= 1) ChangeDate = state.ChangeDate;
        if (completedSetupDates >= 2) WarDate = state.WarDate;
        if (completedSetupDates >= 3) IncomeDate = state.IncomeDate;
    }

    private static void ApplySlot(CastleDefenseSlot target, CastleDefenseSlotState source)
    {
        target.X = source.X;
        target.Y = source.Y;
        target.Name = source.Name;
        target.Open = source.Open;
        target.HitPoints = source.HitPoints;
    }

    private CastlePersistedState CapturePersistedState()
    {
        CastlePersistedState state = CastlePersistedState.CreateDefault(_runtime.Now);
        CastleFileCodec.CopyPersistedRules(Rules, state.Rules);
        state.OwnGuildName = OwnGuildName;
        state.ChangeDate = ChangeDate;
        state.WarDate = WarDate;
        state.IncomeDate = IncomeDate;
        state.TotalGold = TotalGold;
        state.TodayIncome = TodayIncome;
        state.MapNames.Clear();
        foreach (string mapName in _additionalMapNames)
            state.MapNames.Add(mapName);
        state.Attackers.Clear();
        foreach (CastleAttacker attacker in _attackers)
            state.Attackers.Add(new CastleAttackerRecord(attacker.GuildName, attacker.AttackDate));

        CaptureSlot(MainDoor, state.MainDoor, preserveHitPoints: true);
        CaptureSlot(LeftWall, state.LeftWall, preserveHitPoints: true);
        CaptureSlot(CenterWall, state.CenterWall, preserveHitPoints: true);
        CaptureSlot(RightWall, state.RightWall, preserveHitPoints: true);
        for (int i = 0; i < Archers.Length && i < state.Archers.Length; i++)
            CaptureSlot(Archers[i], state.Archers[i], preserveHitPoints: false);
        for (int i = 0; i < Guards.Length && i < state.Guards.Length; i++)
            CaptureSlot(Guards[i], state.Guards[i], preserveHitPoints: false);
        return state;
    }

    private static void CaptureSlot(CastleDefenseSlot source, CastleDefenseSlotState target,
        bool preserveHitPoints)
    {
        target.X = source.X;
        target.Y = source.Y;
        target.Name = source.Name;
        target.Open = source.Open;
        target.HasLiveObject = source.Object is not null;
        target.HitPoints = source.Object?.HitPoints ?? (preserveHitPoints ? source.HitPoints : 0);
    }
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

public sealed class CastleDefenseSlotState
{
    public int X { get; set; }
    public int Y { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Open { get; set; }
    public int HitPoints { get; set; }
    public bool HasLiveObject { get; set; }
}

public sealed record CastleAttackerRecord(string GuildName, DateTime AttackDate);

public sealed class CastlePersistedState
{
    public CastleRules Rules { get; set; } = new();
    public string OwnGuildName { get; set; } = string.Empty;
    public DateTime ChangeDate { get; set; }
    public DateTime WarDate { get; set; }
    public DateTime IncomeDate { get; set; }
    public int TotalGold { get; set; }
    public int TodayIncome { get; set; }
    public IList<string> MapNames { get; } = new List<string>();
    public CastleDefenseSlotState MainDoor { get; set; } = CreateMainDoor();
    public CastleDefenseSlotState LeftWall { get; set; } = CreateWall(624, 278, "LeftWall");
    public CastleDefenseSlotState CenterWall { get; set; } = CreateWall(627, 278, "CenterWall");
    public CastleDefenseSlotState RightWall { get; set; } = CreateWall(634, 271, "RightWall");
    public CastleDefenseSlotState[] Archers { get; } = CreateDefenders(12, "弓箭手");
    public CastleDefenseSlotState[] Guards { get; } = CreateDefenders(4, "守卫");
    public IList<CastleAttackerRecord> Attackers { get; } = new List<CastleAttackerRecord>();

    public static CastlePersistedState CreateDefault(DateTime now)
    {
        var state = new CastlePersistedState();
        state.ChangeDate = now;
        state.WarDate = now;
        state.IncomeDate = now;
        return state;
    }

    private static CastleDefenseSlotState CreateMainDoor() =>
        new() { X = 672, Y = 330, Name = "MainDoor", Open = true, HitPoints = 2000 };

    private static CastleDefenseSlotState CreateWall(int x, int y, string name) =>
        new() { X = x, Y = y, Name = name, HitPoints = 2000 };

    private static CastleDefenseSlotState[] CreateDefenders(int count, string name)
    {
        var slots = new CastleDefenseSlotState[count];
        for (int i = 0; i < slots.Length; i++)
            slots[i] = new CastleDefenseSlotState { Name = name, HitPoints = 2000 };
        return slots;
    }
}

public sealed class CastleConfigParseResult
{
    public CastleConfigParseResult(CastlePersistedState state, string? error)
        : this(state, error, 0)
    {
    }

    internal CastleConfigParseResult(CastlePersistedState state, string? error,
        int completedSetupDates)
    {
        State = state ?? throw new ArgumentNullException(nameof(state));
        Error = error;
        CompletedSetupDates = completedSetupDates;
    }

    public CastlePersistedState State { get; }
    public string? Error { get; }
    public bool Succeeded => Error is null;
    internal int CompletedSetupDates { get; }
}

public sealed class CastleLoadResult
{
    public CastlePersistedState State { get; init; } = new();
    public bool ConfigExists { get; init; }
    public bool ConfigRead { get; init; }
    public bool AttackersExists { get; init; }
    public bool AttackersLoaded { get; init; }
    public Exception? ConfigError { get; init; }
    public Exception? AttackersError { get; init; }
    public bool Succeeded => ConfigError is null && AttackersError is null;
    internal int CompletedSetupDates { get; init; }
}

public sealed class CastleSaveResult
{
    public bool ConfigSaved { get; init; }
    public bool AttackersSaved { get; init; }
    public Exception? ConfigError { get; init; }
    public Exception? AttackersError { get; init; }
    public bool Succeeded => ConfigSaved && AttackersSaved;
}

public sealed class CastleFileOptions
{
    public Encoding Encoding { get; init; } = CastleFileEncoding.GetDefaultAnsiEncoding();
    public CultureInfo Culture { get; init; } = CultureInfo.CurrentCulture;
    public string DateFormat { get; init; } = "d";
    public string TimeFormat { get; init; } = "T";
    public Func<DateTime> Now { get; init; } = static () => DateTime.Now;
    public string NewLine { get; init; } = "\r\n";
    public bool DetectUtf8WithoutBom { get; init; } = true;
}

public static class CastleFileEncoding
{
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];
    private static readonly byte[] Utf16LeBom = [0xFF, 0xFE];
    private static readonly byte[] Utf16BeBom = [0xFE, 0xFF];
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    public static Encoding GetDefaultAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        if (codePage <= 0 || codePage == Encoding.UTF8.CodePage)
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        try
        {
            return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback,
                DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException)
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }
    }

    internal static string Decode(byte[] bytes, CastleFileOptions options)
    {
        if (HasPrefix(bytes, Utf8Bom))
            return StrictUtf8.GetString(bytes, Utf8Bom.Length, bytes.Length - Utf8Bom.Length);
        if (HasPrefix(bytes, Utf16LeBom))
            return DecodeUtf16(bytes, Utf16LeBom.Length, bytes.Length - Utf16LeBom.Length, bigEndian: false);
        if (HasPrefix(bytes, Utf16BeBom))
            return DecodeUtf16(bytes, Utf16BeBom.Length, bytes.Length - Utf16BeBom.Length, bigEndian: true);
        if (options.DetectUtf8WithoutBom && IsDelphiUtf8(bytes))
            return StrictUtf8.GetString(bytes);
        return options.Encoding.GetString(bytes);
    }

    internal static byte[] Encode(string text, CastleFileOptions options)
    {
        byte[] preamble = options.Encoding.GetPreamble();
        byte[] body = options.Encoding.GetBytes(text);
        if (preamble.Length == 0)
            return body;
        var result = new byte[preamble.Length + body.Length];
        preamble.CopyTo(result, 0);
        body.CopyTo(result, preamble.Length);
        return result;
    }

    private static string DecodeUtf16(byte[] bytes, int offset, int count, bool bigEndian)
    {
        if (count == 0) return string.Empty;
        int charCount = count / 2;
        if (charCount == 0)
            throw new DecoderFallbackException("The UTF-16 payload has no complete code unit.");

        char[] chars = new char[charCount];
        for (int i = 0; i < charCount; i++)
        {
            int index = offset + (i * 2);
            chars[i] = bigEndian
                ? (char)((bytes[index] << 8) | bytes[index + 1])
                : (char)(bytes[index] | (bytes[index + 1] << 8));
        }
        return new string(chars);
    }

    private static bool HasPrefix(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> prefix) =>
        prefix.Length <= bytes.Length && bytes[..prefix.Length].SequenceEqual(prefix);

    // Mirrors the project StringListHelper: skip leading ASCII, reject all-ASCII
    // as UTF-8, and accept valid legacy 5/6-byte lead forms.
    private static bool IsDelphiUtf8(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return false;
        int index = 0;
        while (index < bytes.Length && bytes[index] <= 0x7f) index++;
        if (index == bytes.Length) return false;

        while (index < bytes.Length)
        {
            byte lead = bytes[index];
            int length = lead switch
            {
                <= 0x7f => 1,
                >= 0xc0 and <= 0xdf => 2,
                >= 0xe0 and <= 0xef => 3,
                >= 0xf0 and <= 0xf7 => 4,
                >= 0xf8 and <= 0xfb => 5,
                >= 0xfc and <= 0xfd => 6,
                _ => 0
            };
            if (length == 0 || index + length > bytes.Length) return false;
            for (int i = 1; i < length; i++)
                if (bytes[index + i] is < 0x80 or > 0xbf) return false;
            index += length;
        }
        return true;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

public static class CastleFileCodec
{
    public static CastleConfigParseResult ParseSabukW(string text, DateTime now,
        CastleFileOptions? options = null, CastlePersistedState? defaults = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        CastleFileOptions effective = options ?? new CastleFileOptions();
        ValidateOptions(effective);

        CastlePersistedState state = defaults is null
            ? CastlePersistedState.CreateDefault(now)
            : CloneState(defaults);
        var document = new IniDocument(text);
        string? fatalError = null;

        if (!TryReadSetupDate(document, "ChangeDate", now, effective, out DateTime changeDate, ref fatalError))
            return new CastleConfigParseResult(state, fatalError, 0);
        state.ChangeDate = changeDate;
        if (!TryReadSetupDate(document, "WarDate", now, effective, out DateTime warDate, ref fatalError))
            return new CastleConfigParseResult(state, fatalError, 1);
        state.WarDate = warDate;
        if (!TryReadSetupDate(document, "IncomeToday", now, effective, out DateTime incomeDate, ref fatalError))
            return new CastleConfigParseResult(state, fatalError, 2);
        state.IncomeDate = incomeDate;

        state.Rules.Name = document.Get("Setup", "CastleName", state.Rules.Name);
        state.OwnGuildName = document.Get("Setup", "OwnGuild", string.Empty);
        state.TotalGold = ReadInteger(document, "Setup", "TotalGold", 0);
        state.TodayIncome = ReadInteger(document, "Setup", "TodayIncome", 0);

        string mapList = document.Get("Defense", "CastleMapList", string.Empty);
        state.MapNames.Clear();
        foreach (string mapName in ParseMapNames(mapList))
            state.MapNames.Add(mapName);

        state.Rules.MapName = document.Get("Defense", "CastleMap", state.Rules.MapName);
        state.Rules.HomeMapName = document.Get("Defense", "CastleHomeMap", state.Rules.HomeMapName);
        state.Rules.HomeX = ReadInteger(document, "Defense", "CastleHomeX", state.Rules.HomeX);
        state.Rules.HomeY = ReadInteger(document, "Defense", "CastleHomeY", state.Rules.HomeY);
        state.Rules.WarRangeX = ReadInteger(document, "Defense", "CastleWarRangeX", state.Rules.WarRangeX);
        state.Rules.WarRangeY = ReadInteger(document, "Defense", "CastleWarRangeY", state.Rules.WarRangeY);
        state.Rules.PalaceMapName = document.Get("Defense", "CastlePlaceMap", state.Rules.PalaceMapName);
        state.Rules.SecretMapName = document.Get("Defense", "CastleSecretMap", state.Rules.SecretMapName);
        state.Rules.PalaceDoorX = ReadInteger(document, "Defense", "CastlePalaceDoorX", 631);
        state.Rules.PalaceDoorY = ReadInteger(document, "Defense", "CastlePalaceDoorY", 274);

        ReadMainDoor(document, state.MainDoor);
        ReadWall(document, state.LeftWall, "LeftWall", 624, 278);
        ReadWall(document, state.CenterWall, "CenterWall", 627, 278);
        ReadWall(document, state.RightWall, "RightWall", 634, 271);
        for (int i = 0; i < state.Archers.Length; i++)
            ReadDefender(document, state.Archers[i], "Archer", i + 1, "弓箭手");
        for (int i = 0; i < state.Guards.Length; i++)
            ReadDefender(document, state.Guards[i], "Guard", i + 1, "守卫");
        return new CastleConfigParseResult(state, null, 3);
    }

    public static string UpdateSabukW(string? existingText, CastlePersistedState state,
        CastleFileOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(state.Rules);
        CastleFileOptions effective = options ?? new CastleFileOptions();
        ValidateOptions(effective);

        var document = new IniDocument(existingText ?? string.Empty);
        CastleRules rules = state.Rules;
        if (!string.IsNullOrEmpty(rules.Name))
            document.Set("Setup", "CastleName", rules.Name);
        if (!string.IsNullOrEmpty(state.OwnGuildName))
            document.Set("Setup", "OwnGuild", state.OwnGuildName);
        document.Set("Setup", "ChangeDate", FormatDateTime(state.ChangeDate, effective));
        document.Set("Setup", "WarDate", FormatDateTime(state.WarDate, effective));
        document.Set("Setup", "IncomeToday", FormatDateTime(state.IncomeDate, effective));
        if (state.TotalGold != 0)
            document.Set("Setup", "TotalGold", FormatInteger(state.TotalGold));
        if (state.TodayIncome != 0)
            document.Set("Setup", "TodayIncome", FormatInteger(state.TodayIncome));

        if (state.MapNames.Count > 0)
        {
            var mapList = new StringBuilder();
            foreach (string mapName in state.MapNames)
                mapList.Append(mapName).Append(',');
            if (mapList.Length > 0)
                document.Set("Defense", "CastleMapList", mapList.ToString());
        }
        if (!string.IsNullOrEmpty(rules.MapName))
            document.Set("Defense", "CastleMap", rules.MapName);
        if (!string.IsNullOrEmpty(rules.HomeMapName))
            document.Set("Defense", "CastleHomeMap", rules.HomeMapName);
        if (rules.HomeX != 0)
            document.Set("Defense", "CastleHomeX", FormatInteger(rules.HomeX));
        if (rules.HomeY != 0)
            document.Set("Defense", "CastleHomeY", FormatInteger(rules.HomeY));
        if (rules.WarRangeX != 0)
            document.Set("Defense", "CastleWarRangeX", FormatInteger(rules.WarRangeX));
        if (rules.WarRangeY != 0)
            document.Set("Defense", "CastleWarRangeY", FormatInteger(rules.WarRangeY));
        if (!string.IsNullOrEmpty(rules.PalaceMapName))
            document.Set("Defense", "CastlePlaceMap", rules.PalaceMapName);
        if (!string.IsNullOrEmpty(rules.SecretMapName))
            document.Set("Defense", "CastleSecretMap", rules.SecretMapName);
        if (rules.PalaceDoorX != 0)
            document.Set("Defense", "CastlePalaceDoorX", FormatInteger(rules.PalaceDoorX));
        if (rules.PalaceDoorY != 0)
            document.Set("Defense", "CastlePalaceDoorY", FormatInteger(rules.PalaceDoorY));

        WriteMainDoor(document, state.MainDoor);
        WriteWall(document, state.LeftWall, "LeftWall");
        WriteWall(document, state.CenterWall, "CenterWall");
        WriteWall(document, state.RightWall, "RightWall");
        for (int i = 0; i < state.Archers.Length; i++)
            WriteDefender(document, state.Archers[i], "Archer", i + 1);
        for (int i = 0; i < state.Guards.Length; i++)
            WriteDefender(document, state.Guards[i], "Guard", i + 1);
        return document.Render(effective.NewLine);
    }

    public static IReadOnlyList<CastleAttackerRecord> ParseAttackers(string text, DateTime now,
        CastleFileOptions? options = null, Func<string, bool>? guildExists = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        CastleFileOptions effective = options ?? new CastleFileOptions();
        ValidateOptions(effective);

        var result = new List<CastleAttackerRecord>();
        foreach (string line in SplitLines(text))
        {
            string remainder = GetValidStr3(line, out string guildName, ' ', '\t');
            if (guildName.Length == 0 || IsOnlySpacesOrTabs(guildName)) continue;
            if (guildExists is not null && !guildExists(guildName)) continue;

            string dateText = CaptureDoubleQuoted(remainder);
            DateTime attackDate = TryParseDate(dateText, effective, out DateTime parsedDate)
                ? parsedDate.Date
                : now;
            result.Add(new CastleAttackerRecord(guildName, attackDate));
        }
        return result;
    }

    public static string FormatAttackers(IEnumerable<CastleAttackerRecord> attackers,
        CastleFileOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(attackers);
        CastleFileOptions effective = options ?? new CastleFileOptions();
        ValidateOptions(effective);

        var lines = new List<string>();
        foreach (CastleAttackerRecord attacker in attackers)
        {
            ArgumentNullException.ThrowIfNull(attacker);
            string guildName = attacker.GuildName ?? string.Empty;
            lines.Add(guildName + "       \"" + FormatDate(attacker.AttackDate, effective) + "\"");
        }
        return JoinLines(lines, effective.NewLine);
    }

    internal static void CopyPersistedRules(CastleRules source, CastleRules target)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        target.Name = source.Name;
        target.MapName = source.MapName;
        target.PalaceMapName = source.PalaceMapName;
        target.SecretMapName = source.SecretMapName;
        target.HomeMapName = source.HomeMapName;
        target.HomeX = source.HomeX;
        target.HomeY = source.HomeY;
        target.WarRangeX = source.WarRangeX;
        target.WarRangeY = source.WarRangeY;
        target.PalaceDoorX = source.PalaceDoorX;
        target.PalaceDoorY = source.PalaceDoorY;
    }

    internal static void ValidateOptions(CastleFileOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.Encoding);
        ArgumentNullException.ThrowIfNull(options.Culture);
        ArgumentNullException.ThrowIfNull(options.Now);
        if (string.IsNullOrEmpty(options.DateFormat))
            throw new ArgumentException("DateFormat is required.", nameof(options));
        if (string.IsNullOrEmpty(options.TimeFormat))
            throw new ArgumentException("TimeFormat is required.", nameof(options));
        if (options.NewLine is not ("\r\n" or "\n" or "\r"))
            throw new ArgumentException("NewLine must be CRLF, LF, or CR.", nameof(options));
    }

    private static bool TryReadSetupDate(IniDocument document, string key, DateTime now,
        CastleFileOptions options, out DateTime value, ref string? fatalError)
    {
        string raw = document.Get("Setup", key, string.Empty);
        if (raw.IndexOf('-') >= 0)
        {
            value = TryParseDateTime(raw, options, out DateTime parsed) ? parsed : now;
            return true;
        }

        string normalized = raw.Replace('/', '-');
        if (TryParseDateTime(normalized, options, out DateTime parsedNormalized))
        {
            value = parsedNormalized;
            return true;
        }

        value = default;
        fatalError = $"SabukW.txt [Setup] {key}: StrToDateTime failed for '{raw}'";
        return false;
    }

    private static List<string> ParseMapNames(string mapList)
    {
        var result = new List<string>();
        string remaining = mapList;
        while (remaining.Length > 0)
        {
            remaining = GetValidStr3(remaining, out string mapName, ',');
            if (mapName.Length == 0) break;
            result.Add(mapName);
        }

        DeduplicateMapNames(result);
        return result;
    }

    internal static List<string> MergeMapNames(IEnumerable<string> existing,
        IEnumerable<string> loaded)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(loaded);
        var result = new List<string>();
        foreach (string mapName in existing)
            if (!string.IsNullOrEmpty(mapName))
                result.Add(mapName);
        foreach (string mapName in loaded)
            if (!string.IsNullOrEmpty(mapName))
                result.Add(mapName);
        DeduplicateMapNames(result);
        return result;
    }

    private static void DeduplicateMapNames(List<string> result)
    {
        for (int i = result.Count - 1; i >= 0; i--)
        {
            for (int j = i - 1; j >= 0; j--)
            {
                if (AsciiEqualsIgnoreCase(result[i], result[j]))
                    result[j] = string.Empty;
            }
        }
        result.RemoveAll(static name => name.Length == 0);
    }

    private static int ReadInteger(IniDocument document, string section, string key, int defaultValue)
    {
        string raw = document.Get(section, key, string.Empty);
        return TryParseDelphiInteger(raw, out int value) ? value : defaultValue;
    }

    private static bool ReadBool(IniDocument document, string section, string key, bool defaultValue) =>
        ReadInteger(document, section, key, defaultValue ? 1 : 0) != 0;

    private static void ReadMainDoor(IniDocument document, CastleDefenseSlotState slot)
    {
        slot.X = ReadInteger(document, "Defense", "MainDoorX", 672);
        slot.Y = ReadInteger(document, "Defense", "MainDoorY", 330);
        slot.Name = document.Get("Defense", "MainDoorName", "MainDoor");
        slot.Open = ReadBool(document, "Defense", "MainDoorOpen", true);
        slot.HitPoints = ReadInteger(document, "Defense", "MainDoorHP", 2000);
        if (slot.HitPoints <= 0) slot.HitPoints = 2000;
        slot.HasLiveObject = false;
    }

    private static void ReadWall(IniDocument document, CastleDefenseSlotState slot, string name,
        int defaultX, int defaultY)
    {
        slot.X = ReadInteger(document, "Defense", name + "X", defaultX);
        slot.Y = ReadInteger(document, "Defense", name + "Y", defaultY);
        slot.Name = document.Get("Defense", name + "Name", name);
        slot.HitPoints = ReadInteger(document, "Defense", name + "HP", 2000);
        if (slot.HitPoints <= 0) slot.HitPoints = 2000;
        slot.HasLiveObject = false;
    }

    private static void ReadDefender(IniDocument document, CastleDefenseSlotState slot, string prefix,
        int index, string defaultName)
    {
        string keyPrefix = prefix + "_" + FormatInteger(index) + "_";
        slot.X = ReadInteger(document, "Defense", keyPrefix + "X", 0);
        slot.Y = ReadInteger(document, "Defense", keyPrefix + "Y", 0);
        slot.Name = document.Get("Defense", keyPrefix + "Name", defaultName);
        slot.HitPoints = ReadInteger(document, "Defense", keyPrefix + "HP", 2000);
        slot.HasLiveObject = false;
    }

    private static void WriteMainDoor(IniDocument document, CastleDefenseSlotState slot)
    {
        if (slot.X != 0) document.Set("Defense", "MainDoorX", FormatInteger(slot.X));
        if (slot.Y != 0) document.Set("Defense", "MainDoorY", FormatInteger(slot.Y));
        if (!string.IsNullOrEmpty(slot.Name)) document.Set("Defense", "MainDoorName", slot.Name);
        if (slot.HasLiveObject)
        {
            document.Set("Defense", "MainDoorOpen", slot.Open ? "1" : "0");
            document.Set("Defense", "MainDoorHP", FormatInteger(slot.HitPoints));
        }
    }

    private static void WriteWall(IniDocument document, CastleDefenseSlotState slot, string name)
    {
        if (slot.X != 0) document.Set("Defense", name + "X", FormatInteger(slot.X));
        if (slot.Y != 0) document.Set("Defense", name + "Y", FormatInteger(slot.Y));
        if (!string.IsNullOrEmpty(slot.Name)) document.Set("Defense", name + "Name", slot.Name);
        if (slot.HasLiveObject)
            document.Set("Defense", name + "HP", FormatInteger(slot.HitPoints));
    }

    private static void WriteDefender(IniDocument document, CastleDefenseSlotState slot, string prefix,
        int index)
    {
        string keyPrefix = prefix + "_" + FormatInteger(index) + "_";
        if (slot.X != 0) document.Set("Defense", keyPrefix + "X", FormatInteger(slot.X));
        if (slot.Y != 0) document.Set("Defense", keyPrefix + "Y", FormatInteger(slot.Y));
        if (!string.IsNullOrEmpty(slot.Name)) document.Set("Defense", keyPrefix + "Name", slot.Name);
        document.Set("Defense", keyPrefix + "HP",
            FormatInteger(slot.HasLiveObject ? slot.HitPoints : 0));
    }

    private static string FormatInteger(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string FormatDate(DateTime value, CastleFileOptions options) =>
        value.ToString(options.DateFormat, options.Culture);

    private static string FormatDateTime(DateTime value, CastleFileOptions options)
    {
        string date = FormatDate(value, options);
        bool hasTime = value.Hour != 0 || value.Minute != 0 || value.Second != 0 || value.Millisecond != 0;
        return hasTime ? date + " " + FormatTime(value, options) : date;
    }

    private static string FormatTime(DateTime value, CastleFileOptions options)
    {
        string pattern = options.TimeFormat switch
        {
            "T" => options.Culture.DateTimeFormat.LongTimePattern,
            "t" => options.Culture.DateTimeFormat.ShortTimePattern,
            _ => options.TimeFormat
        };
        return value.ToString(pattern, options.Culture);
    }

    private static bool TryParseDateTime(string text, CastleFileOptions options, out DateTime value)
    {
        string trimmed = TrimDelphi(text);
        if (trimmed.Length == 0)
        {
            value = default;
            return false;
        }

        List<string> dates = GetDateParsePatterns(options);
        List<string> times = GetTimeParsePatterns(options);
        var patterns = new List<string>(dates);
        foreach (string date in dates)
        {
            foreach (string time in times)
                patterns.Add(date + " " + time);
        }

        if (DateTime.TryParseExact(trimmed, patterns.ToArray(), options.Culture,
                DateTimeStyles.AllowWhiteSpaces, out value))
            return true;
        if (DateTime.TryParse(trimmed, options.Culture, DateTimeStyles.AllowWhiteSpaces, out value))
            return true;
        value = default;
        return false;
    }

    private static bool TryParseDate(string text, CastleFileOptions options, out DateTime value)
    {
        string trimmed = TrimDelphi(text);
        if (trimmed.Length == 0)
        {
            value = default;
            return false;
        }

        if (DateTime.TryParseExact(trimmed, GetDateParsePatterns(options).ToArray(), options.Culture,
                DateTimeStyles.AllowWhiteSpaces, out value))
        {
            value = value.Date;
            return true;
        }

        if (trimmed.IndexOf(':') < 0 &&
            DateTime.TryParse(trimmed, options.Culture, DateTimeStyles.AllowWhiteSpaces, out value) &&
            value.TimeOfDay == TimeSpan.Zero)
        {
            value = value.Date;
            return true;
        }
        value = default;
        return false;
    }

    private static List<string> GetDateParsePatterns(CastleFileOptions options)
    {
        var patterns = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void AddPattern(string? pattern)
        {
            if (string.IsNullOrEmpty(pattern) || !seen.Add(pattern)) return;
            patterns.Add(pattern);
        }

        void AddSeparatorVariants(string? pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return;
            AddPattern(pattern);
            AddPattern(pattern.Replace('/', '-'));
            AddPattern(pattern.Replace('-', '/'));
        }

        string cultureDate = options.Culture.DateTimeFormat.ShortDatePattern;
        if (options.DateFormat == "d")
        {
            AddSeparatorVariants(cultureDate);
        }
        else
        {
            AddSeparatorVariants(options.DateFormat);
            if (!AsciiEqualsIgnoreCase(options.DateFormat, cultureDate))
                AddSeparatorVariants(cultureDate);
        }
        AddSeparatorVariants("yyyy-M-d");
        return patterns;
    }

    private static List<string> GetTimeParsePatterns(CastleFileOptions options)
    {
        var patterns = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void AddPattern(string? pattern)
        {
            if (!string.IsNullOrEmpty(pattern) && seen.Add(pattern)) patterns.Add(pattern);
        }

        string longTime = options.Culture.DateTimeFormat.LongTimePattern;
        string shortTime = options.Culture.DateTimeFormat.ShortTimePattern;
        if (options.TimeFormat == "T")
        {
            AddPattern(longTime);
            AddPattern(shortTime);
        }
        else if (options.TimeFormat == "t")
        {
            AddPattern(shortTime);
            AddPattern(longTime);
        }
        else
        {
            AddPattern(options.TimeFormat);
        }
        AddPattern("HH:mm:ss");
        AddPattern("H:mm:ss");
        AddPattern("HH:mm");
        AddPattern("H:mm");
        return patterns;
    }

    private static CastlePersistedState CloneState(CastlePersistedState source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(source.Rules);
        CastlePersistedState clone = CastlePersistedState.CreateDefault(source.ChangeDate);
        clone.WarDate = source.WarDate;
        clone.IncomeDate = source.IncomeDate;
        CopyPersistedRules(source.Rules, clone.Rules);
        clone.OwnGuildName = source.OwnGuildName;
        clone.TotalGold = source.TotalGold;
        clone.TodayIncome = source.TodayIncome;
        clone.MapNames.Clear();
        foreach (string mapName in source.MapNames)
            clone.MapNames.Add(mapName);
        clone.Attackers.Clear();
        foreach (CastleAttackerRecord attacker in source.Attackers)
            clone.Attackers.Add(new CastleAttackerRecord(attacker.GuildName, attacker.AttackDate));
        clone.MainDoor = CloneSlot(source.MainDoor);
        clone.LeftWall = CloneSlot(source.LeftWall);
        clone.CenterWall = CloneSlot(source.CenterWall);
        clone.RightWall = CloneSlot(source.RightWall);
        for (int i = 0; i < source.Archers.Length && i < clone.Archers.Length; i++)
            CopySlot(source.Archers[i], clone.Archers[i]);
        for (int i = 0; i < source.Guards.Length && i < clone.Guards.Length; i++)
            CopySlot(source.Guards[i], clone.Guards[i]);
        return clone;
    }

    private static CastleDefenseSlotState CloneSlot(CastleDefenseSlotState source)
    {
        var clone = new CastleDefenseSlotState();
        CopySlot(source, clone);
        return clone;
    }

    private static void CopySlot(CastleDefenseSlotState source, CastleDefenseSlotState target)
    {
        target.X = source.X;
        target.Y = source.Y;
        target.Name = source.Name;
        target.Open = source.Open;
        target.HitPoints = source.HitPoints;
        target.HasLiveObject = source.HasLiveObject;
    }

    private static string TrimDelphi(string value)
    {
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020') start++;
        while (end >= start && value[end] <= '\u0020') end--;
        return start > end ? string.Empty : value.Substring(start, end - start + 1);
    }

    private static bool AsciiEqualsIgnoreCase(string left, string right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
        {
            char a = left[i];
            char b = right[i];
            if (a is >= 'A' and <= 'Z') a = (char)(a + ('a' - 'A'));
            if (b is >= 'A' and <= 'Z') b = (char)(b + ('a' - 'A'));
            if (a != b) return false;
        }
        return true;
    }

    private static string GetValidStr3(string value, out string dest, params char[] dividers)
    {
        dest = value;
        if (value.Length == 0 || dividers.Length == 0) return string.Empty;

        bool isStart = false;
        int startIndex = 0;
        for (int i = 0; i < value.Length; i++)
        {
            bool isDivider = false;
            for (int j = 0; j < dividers.Length; j++)
            {
                if (value[i] == dividers[j])
                {
                    isDivider = true;
                    break;
                }
            }

            if (isDivider)
            {
                if (isStart)
                {
                    dest = value.Substring(startIndex, i - startIndex);
                    return i + 1 < value.Length ? value[(i + 1)..] : string.Empty;
                }
            }
            else if (!isStart)
            {
                isStart = true;
                startIndex = i;
            }
        }

        if (startIndex > 0)
            dest = value[startIndex..];
        return string.Empty;
    }

    private static string CaptureDoubleQuoted(string source)
    {
        int start = source.IndexOf('"');
        if (start < 0) return string.Empty;
        int end = source.IndexOf('"', start + 1);
        return end < 0 ? string.Empty : source.Substring(start + 1, end - start - 1);
    }

    private static bool IsOnlySpacesOrTabs(string value)
    {
        foreach (char ch in value)
            if (ch is not (' ' or '\t')) return false;
        return true;
    }

    private static bool TryParseDelphiInteger(string text, out int value)
    {
        value = 0;
        if (string.IsNullOrEmpty(text)) return false;

        int index = 0;
        while (index < text.Length && text[index] == ' ') index++;
        if (index >= text.Length) return false;

        bool negative = false;
        if (text[index] is '+' or '-')
        {
            negative = text[index] == '-';
            index++;
        }
        if (index >= text.Length) return false;

        bool isHex = false;
        if (text[index] is '$' or 'x' or 'X')
        {
            isHex = true;
            index++;
        }
        else if (text[index] == '0' && index + 1 < text.Length &&
                 text[index + 1] is 'x' or 'X')
        {
            isHex = true;
            index += 2;
        }

        if (isHex)
        {
            int start = index;
            uint accumulated = 0;
            while (index < text.Length)
            {
                int digit = HexDigit(text[index]);
                if (digit < 0) break;
                if (accumulated > 0x0FFFFFFFu) return false;
                accumulated = (accumulated << 4) | (uint)digit;
                index++;
            }
            if (index == start || (index < text.Length && text[index] != '\0')) return false;
            int signed = unchecked((int)accumulated);
            value = negative ? unchecked(-signed) : signed;
            return true;
        }

        int digitStart = index;
        long decimalValue = 0;
        while (index < text.Length && text[index] is >= '0' and <= '9')
        {
            decimalValue = decimalValue * 10 + (text[index] - '0');
            if (decimalValue > (long)int.MaxValue + 1) return false;
            index++;
        }
        if (index == digitStart || (index < text.Length && text[index] != '\0')) return false;
        long signedDecimal = negative ? -decimalValue : decimalValue;
        if (signedDecimal < int.MinValue || signedDecimal > int.MaxValue) return false;
        value = (int)signedDecimal;
        return true;
    }

    private static int HexDigit(char ch) => ch switch
    {
        >= '0' and <= '9' => ch - '0',
        >= 'A' and <= 'F' => ch - 'A' + 10,
        >= 'a' and <= 'f' => ch - 'a' + 10,
        _ => -1
    };

    private static List<string> SplitLines(string text)
    {
        var lines = new List<string>();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch is not ('\r' or '\n')) continue;
            lines.Add(text[start..i]);
            if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            start = i + 1;
        }
        if (start < text.Length) lines.Add(text[start..]);
        return lines;
    }

    private static string JoinLines(IReadOnlyList<string> lines, string newLine) =>
        lines.Count == 0 ? string.Empty : string.Join(newLine, lines) + newLine;

    private static bool TryGetSectionName(string line, out string name)
    {
        string trimmed = TrimDelphi(line);
        if (trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[^1] == ']')
        {
            name = TrimDelphi(trimmed[1..^1]);
            return true;
        }
        name = string.Empty;
        return false;
    }

    private static bool TryParseKeyValue(string line, out string key, out string value)
    {
        string trimmed = TrimDelphi(line);
        if (trimmed.Length == 0 || trimmed[0] == ';' ||
            (trimmed[0] == '[' && trimmed[^1] == ']'))
        {
            key = string.Empty;
            value = string.Empty;
            return false;
        }

        int equals = trimmed.IndexOf('=');
        if (equals <= 0)
        {
            key = string.Empty;
            value = string.Empty;
            return false;
        }
        key = TrimDelphi(trimmed[..equals]);
        value = TrimDelphi(trimmed[(equals + 1)..]);
        return key.Length > 0;
    }

    private sealed class IniDocument
    {
        private readonly List<string> _lines;

        public IniDocument(string text) => _lines = SplitLines(text);

        public string Get(string section, string key, string defaultValue)
        {
            bool inMatchingSection = false;
            foreach (string line in _lines)
            {
                if (TryGetSectionName(line, out string sectionName))
                {
                    if (inMatchingSection) break;
                    if (AsciiEqualsIgnoreCase(sectionName, section))
                        inMatchingSection = true;
                    continue;
                }
                if (!inMatchingSection) continue;
                if (TryParseKeyValue(line, out string lineKey, out string lineValue) &&
                    AsciiEqualsIgnoreCase(lineKey, key))
                    return lineValue;
            }
            return defaultValue;
        }

        public void Set(string section, string key, string value)
        {
            int sectionStart = -1;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (TryGetSectionName(_lines[i], out string name) &&
                    AsciiEqualsIgnoreCase(name, section))
                {
                    sectionStart = i;
                    break;
                }
            }

            if (sectionStart < 0)
            {
                _lines.Add("[" + section + "]");
                _lines.Add(key + "=" + value);
                return;
            }

            int sectionEnd = _lines.Count;
            for (int i = sectionStart + 1; i < _lines.Count; i++)
            {
                if (TryGetSectionName(_lines[i], out _))
                {
                    sectionEnd = i;
                    break;
                }
            }

            for (int i = sectionStart + 1; i < sectionEnd; i++)
            {
                if (TryParseKeyValue(_lines[i], out string existingKey, out _) &&
                    AsciiEqualsIgnoreCase(existingKey, key))
                {
                    _lines[i] = key + "=" + value;
                    return;
                }
            }

            int insertAt = sectionEnd;
            while (insertAt > sectionStart + 1 && TrimDelphi(_lines[insertAt - 1]).Length == 0)
                insertAt--;
            _lines.Insert(insertAt, key + "=" + value);
        }

        public string Render(string newLine) => JoinLines(_lines, newLine);
    }
}

/// <summary>
/// File-backed implementation of the Delphi SabukW.txt and AttackSabukWall.txt boundary.
/// Reads return partial/default state plus errors instead of throwing, matching the
/// catch-and-log behavior of TUserCastle.LoadConfig and LoadAttackSabukWall. Each file
/// is replaced atomically through a same-directory temporary file; the two files are
/// still saved independently in the same order as TUserCastle.Save.
/// </summary>
public sealed class CastleFileRepository : ICastleStateRepository
{
    public const string ConfigFileName = "SabukW.txt";
    public const string AttackerFileName = "AttackSabukWall.txt";

    private readonly string _rootDirectory;
    private readonly CastleFileOptions _options;

    public CastleFileRepository(string rootDirectory, CastleFileOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        _rootDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootDirectory));
        _options = options ?? new CastleFileOptions();
        CastleFileCodec.ValidateOptions(_options);
    }

    public string RootDirectory => _rootDirectory;
    public CastleFileOptions Options => _options;

    public string GetCastleDirectory(string castleKey)
    {
        if (string.IsNullOrWhiteSpace(castleKey))
            throw new ArgumentException("Castle key is required.", nameof(castleKey));
        if (Path.IsPathRooted(castleKey))
            throw new ArgumentException("Castle key must be relative to the repository root.", nameof(castleKey));

        string fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(_rootDirectory, castleKey)));
        string prefix = Path.EndsInDirectorySeparator(_rootDirectory)
            ? _rootDirectory
            : _rootDirectory + Path.DirectorySeparatorChar;
        StringComparison comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (fullPath.Length <= prefix.Length || !fullPath.StartsWith(prefix, comparison))
            throw new ArgumentException("Castle key must resolve inside the repository root.", nameof(castleKey));
        return fullPath;
    }

    public string GetConfigPath(string castleKey) =>
        Path.Combine(GetCastleDirectory(castleKey), ConfigFileName);

    public string GetAttackerPath(string castleKey) =>
        Path.Combine(GetCastleDirectory(castleKey), AttackerFileName);

    public CastleLoadResult LoadCastleState(string castleKey, DateTime now)
    {
        string configPath = GetConfigPath(castleKey);
        string attackerPath = GetAttackerPath(castleKey);
        CastlePersistedState state = CastlePersistedState.CreateDefault(now);
        bool configExists = File.Exists(configPath);
        bool configRead = false;
        bool attackersExists = File.Exists(attackerPath);
        bool attackersLoaded = false;
        Exception? configError = null;
        Exception? attackersError = null;
        int completedSetupDates = 0;

        if (configExists)
        {
            try
            {
                string text = CastleFileEncoding.Decode(ReadAllBytesShared(configPath), _options);
                configRead = true;
                CastleConfigParseResult parsed = CastleFileCodec.ParseSabukW(text, now, _options, state);
                state = parsed.State;
                completedSetupDates = parsed.CompletedSetupDates;
                if (parsed.Error is not null)
                    configError = new FormatException(parsed.Error);
            }
            catch (Exception exception)
            {
                configRead = false;
                configError = exception;
            }
        }

        if (attackersExists)
        {
            try
            {
                string text = CastleFileEncoding.Decode(ReadAllBytesShared(attackerPath), _options);
                IReadOnlyList<CastleAttackerRecord> attackers =
                    CastleFileCodec.ParseAttackers(text, now, _options);
                state.Attackers.Clear();
                foreach (CastleAttackerRecord attacker in attackers)
                    state.Attackers.Add(attacker);
                attackersLoaded = true;
            }
            catch (Exception exception)
            {
                attackersLoaded = false;
                attackersError = exception;
            }
        }

        return new CastleLoadResult
        {
            State = state,
            ConfigExists = configExists,
            ConfigRead = configRead,
            AttackersExists = attackersExists,
            AttackersLoaded = attackersLoaded,
            ConfigError = configError,
            AttackersError = attackersError,
            CompletedSetupDates = completedSetupDates
        };
    }

    public CastleSaveResult SaveCastleState(string castleKey, CastlePersistedState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        string configPath = GetConfigPath(castleKey);
        string attackerPath = GetAttackerPath(castleKey);
        bool configSaved = false;
        bool attackersSaved = false;
        Exception? configError = null;
        Exception? attackersError = null;

        try
        {
            string? existingText = File.Exists(configPath)
                ? CastleFileEncoding.Decode(ReadAllBytesShared(configPath), _options)
                : null;
            string updatedText = CastleFileCodec.UpdateSabukW(existingText, state, _options);
            WriteAllBytesAtomic(configPath, CastleFileEncoding.Encode(updatedText, _options));
            configSaved = true;
        }
        catch (Exception exception)
        {
            configError = exception;
        }

        try
        {
            string attackerText = CastleFileCodec.FormatAttackers(state.Attackers, _options);
            WriteAllBytesAtomic(attackerPath, CastleFileEncoding.Encode(attackerText, _options));
            attackersSaved = true;
        }
        catch (Exception exception)
        {
            attackersError = exception;
        }

        return new CastleSaveResult
        {
            ConfigSaved = configSaved,
            AttackersSaved = attackersSaved,
            ConfigError = configError,
            AttackersError = attackersError
        };
    }

    public IReadOnlyList<string> LoadCastleMapNames(string castleKey) =>
        LoadCastleState(castleKey, _options.Now()).State.MapNames.ToArray();

    public void SaveCastle(string castleKey, CastleRules rules, string ownGuildName,
        DateTime changeDate, DateTime warDate, DateTime incomeDate,
        int totalGold, int todayIncome, IReadOnlyList<string> mapNames,
        IReadOnlyList<CastleAttacker> attackers)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(ownGuildName);
        ArgumentNullException.ThrowIfNull(mapNames);
        ArgumentNullException.ThrowIfNull(attackers);

        CastlePersistedState state = CastlePersistedState.CreateDefault(changeDate);
        CastleFileCodec.CopyPersistedRules(rules, state.Rules);
        state.OwnGuildName = ownGuildName;
        state.WarDate = warDate;
        state.IncomeDate = incomeDate;
        state.TotalGold = totalGold;
        state.TodayIncome = todayIncome;
        foreach (string mapName in mapNames)
            state.MapNames.Add(mapName);
        foreach (CastleAttacker attacker in attackers)
        {
            ArgumentNullException.ThrowIfNull(attacker);
            state.Attackers.Add(new CastleAttackerRecord(attacker.GuildName, attacker.AttackDate));
        }
        _ = SaveCastleState(castleKey, state);
    }

    private static byte[] ReadAllBytesShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > int.MaxValue)
            throw new IOException("Castle configuration exceeds the supported file size.");
        using var buffer = new MemoryStream(checked((int)stream.Length));
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static void WriteAllBytesAtomic(string path, byte[] bytes)
    {
        string directory = Path.GetDirectoryName(path)
            ?? throw new IOException("Castle configuration path has no parent directory.");
        Directory.CreateDirectory(directory);
        string tempPath = Path.Combine(directory,
            "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write,
                       FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }
            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch (IOException)
            {
                // Preserve the original write failure; a stale .tmp is not target corruption.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}

/*
 * Integration coverage notes:
 * - ICastleStateRepository is the optional full-state boundary; CastleFileRepository provides
 *   SabukW.txt and AttackSabukWall.txt decoding, incremental updates, attacker formatting and
 *   atomic per-file replacement using CastleFileCodec and CastleFileEncoding. Legacy repositories
 *   that only implement ICastleRepository keep their original map-name load and Save callback.
 * - Dates use the documented hyphen-tolerant ReadDateTime branch, slash-to-hyphen strict branch,
 *   and CultureInfo-backed formatting. Integer, map-list, slot-HP, empty-file, malformed-line,
 *   BOM/UTF-8/UTF-16/ACP, CR/LF/CRLF and attacker-list behavior are exercised by the standalone
 *   Release validator under validation/wave39/008.
 * - SabukW.txt and AttackSabukWall.txt are each atomically replaced, but a save of both files is
 *   not a cross-file transaction, matching the two independent save methods in the Delphi unit.
 * - Server-map selection, exact monster-class validation and defender respawn bootstrapping
 *   remain runtime adapters. The original Windows profile API encoding/quoting quirks are not
 *   invoked; CastleFileOptions selects the encoding and culture used for reading and writing.
 * - The original GotoLable hooks for every guild member, hero/PK display side effects,
 *   and game-log records for deposits/withdrawals require the server actor adapters.
 * - The source StopWallconquestWar contains a likely defect: it asks for a player count
 *   but never fills the local list before iterating. This port uses the intended player query.
 * - TCastleManager's legacy file list loading and UI gold/name list formatting are not included.
 */
