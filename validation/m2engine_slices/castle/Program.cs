using GameOfGeeM2.CSharp.M2Engine;

var runtime = new FakeRuntime();
var repository = new FakeRepository();
var castle = new UserCastle("0", new CastleRules(), runtime, repository);
castle.AddAttacker(new FakeGuild("attacker"), runtime.Now.Date);
Check(castle.StartWar(), "today's queued attacker starts a war");
Check(runtime.Events.SequenceEqual(["player-name", "hero-name"]),
    "war start refreshes both player and hero display names in source order");
runtime.Events.Clear();
castle.StopWallConquestWar();
Check(runtime.Events.SequenceEqual(["hero-name"]),
    "war stop refreshes each hero after the player name-color change");

runtime.TickCount = 61_001;
var livingWall = new FakeDefenseObject(hitPoints: 40, isDead: false, lastStruckTick: 0);
castle.LeftWall.Object = livingWall;
Check(castle.RepairWall(1), "living wall can be repaired after the cooldown");
Check(livingWall.HitPoints == livingWall.MaximumHitPoints && livingWall.RefreshCount == 1,
    "living wall status refreshes after restoring hit points");

var deadWall = new FakeDefenseObject(hitPoints: 0, isDead: true, lastStruckTick: 0);
castle.RightWall.Object = deadWall;
Check(castle.RepairWall(3), "dead wall can be repaired after the cooldown");
Check(!deadWall.IsDead && deadWall.HitPoints == deadWall.MaximumHitPoints && deadWall.RefreshCount == 1,
    "dead wall status refreshes after restoring hit points and clearing death");
Console.WriteLine("Castle lifecycle checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class FakeGuild(string name) : ICastleGuild
{
    public string Name { get; } = name;
    public bool IsAllyGuild(ICastleGuild? other) => false;
}

sealed class FakeMap(string name) : ICastleMap
{
    public string Name { get; } = name;
}

sealed class FakePlayer : ICastlePlayer
{
    public ICastleGuild? Guild => null;
    public bool IsAdminMode => false;
    public bool IsDead => false;
    public int GuildRankNumber => 1;
    public long Gold { get; set; }
    public long GoldMaximum => long.MaxValue;
    public string HomeMapName => "home";
    public void AddGold(long amount) => Gold += amount;
    public void NotifyGoldChanged() { }
    public void ChangePkStatus(bool enabled) { }
    public void MarkNameColorChanged() { }
    public void MoveToRandomHome(string mapName) { }
}

sealed class FakeDefenseObject(int hitPoints, bool isDead, uint lastStruckTick) : ICastleDefenseObject
{
    public bool IsGhost => false;
    public bool IsDead { get; set; } = isDead;
    public int X => 0;
    public int Y => 0;
    public int HitPoints { get; set; } = hitPoints;
    public int MaximumHitPoints => 100;
    public uint LastStruckTick { get; } = lastStruckTick;
    public bool StoneMode { get; set; }
    public int RefreshCount { get; private set; }
    public void RefreshStatus() => RefreshCount++;
}

sealed class FakeRepository : ICastleRepository
{
    public IReadOnlyList<string> LoadCastleMapNames(string castleKey) => Array.Empty<string>();
    public void SaveCastle(string castleKey, CastleRules rules, string ownGuildName,
        DateTime changeDate, DateTime warDate, DateTime incomeDate, int totalGold, int todayIncome,
        IReadOnlyList<string> mapNames, IReadOnlyList<CastleAttacker> attackers) { }
}

sealed class FakeRuntime : ICastleRuntime
{
    private readonly Dictionary<string, FakeMap> _maps = new(StringComparer.Ordinal)
    {
        ["3"] = new("3"), ["0150"] = new("0150"), ["D701"] = new("D701")
    };
    public DateTime Now { get; } = new(2026, 12, 14, 12, 0, 0);
    public uint TickCount { get; set; } = 100;
    public int LocalServerIndex => 0;
    public List<string> Events { get; } = new();
    public int GetMapServerIndex(string mapName) => 0;
    public ICastleMap? FindMap(string mapName) => _maps.GetValueOrDefault(mapName);
    public ICastleGuild? FindGuild(string name) => null;
    public IReadOnlyList<ICastlePlayer> GetPlayersInMap(ICastleMap? map, int x, int y, int radius) => [new FakePlayer()];
    public ICastleDefenseObject? SpawnDefenseObject(string mapName, CastleDefenseSlot slot) => null;
    public void Broadcast(string message) { }
    public void Log(string message) { }
    public void RefreshName(ICastlePlayer player) => Events.Add("player-name");
    public void RefreshHeroName(ICastlePlayer player) => Events.Add("hero-name");
    public void ExecuteGuildScript(ICastleGuild guild, string label) { }
}
