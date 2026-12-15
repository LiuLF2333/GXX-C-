using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var online = new TestHost { Player = new TestPlayer { GameGold = uint.MaxValue - 2 }, HumanMaxGold = 1000 };
SqliteAuctionSettlementPolicy.Credit(online, "hero", 42, 0, 20, "expired");
Check(online.Player!.GameGold == uint.MaxValue, "game gold caps at LongWord maximum");
Check(online.Events.SequenceEqual(["find:hero", "set-gamegold:4294967295", "notify-gamegold", "log:GameGold:42:20:expired"]),
    "online game gold assignment, notification, then log order");

online.Player.GamePoint = 7;
online.Events.Clear();
SqliteAuctionSettlementPolicy.Credit(online, "hero", 43, 1, -10, "refund");
Check(online.Player.GamePoint == unchecked((uint)-3), "negative LongWord assignment wraps without lower clamp");
Check(online.Events.SequenceEqual(["find:hero", "set-gamepoint:4294967293", "notify-gamegold", "log:GamePoint:43:-10:refund"]),
    "game point uses GameGoldChanged and game-log gate");

online.Player.Gold = 900;
online.Events.Clear();
SqliteAuctionSettlementPolicy.Credit(online, "hero", 44, 2, 250, "sale");
Check(online.Player.Gold == 1000, "gold caps at configured human maximum");
Check(online.Events.SequenceEqual(["find:hero", "set-gold:1000", "notify-gold", "log:Gold:44:250:sale"]),
    "gold notification and log order");

online.Events.Clear();
online.LogGoldEnabled = false;
SqliteAuctionSettlementPolicy.Credit(online, "hero", 45, 2, 1, "silent");
Check(online.Events.SequenceEqual(["find:hero", "set-gold:1000", "notify-gold"]), "disabled gold audit suppresses only log");

var offline = new TestHost { HumanMaxGold = 100, LogGameGoldEnabled = true, LogGoldEnabled = true };
SqliteAuctionSettlementPolicy.Credit(offline, "offline", 77, 3, 12, "diamond");
Check(offline.Events.SequenceEqual(["find:offline", "offline:offline:GameDiamond:12", "log:GameDiamond:77:12:diamond"]),
    "offline currency routes through DataEngine equivalent before log");

offline.Events.Clear();
SqliteAuctionSettlementPolicy.Credit(offline, "offline", 78, 99, 12, "invalid");
Check(offline.Events.SequenceEqual(["find:offline"]), "invalid offline currency exits before logging");

online.Events.Clear();
online.LogGameGoldEnabled = false;
SqliteAuctionSettlementPolicy.Credit(online, "hero", 79, 4, 5, "gird");
Check(online.Player.GameGird == 5 && online.Events.SequenceEqual(["find:hero", "set-gird:5", "notify-newpoint"]),
    "gird uses NewGamePointChanged and shared game-log gate");

Console.WriteLine("SqliteAuctionSettlementPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class TestHost : IAuctionSettlementHost
{
    private TestPlayer? player;
    public TestPlayer? Player { get => player; init { player = value; if (value is not null) value.EventSink = Events; } }
    public uint HumanMaxGold { get; init; }
    public bool LogGameGoldEnabled { get; set; } = true;
    public bool LogGoldEnabled { get; set; } = true;
    public List<string> Events { get; } = [];
    public IAuctionSettlementPlayer? FindOnlinePlayer(string playerName) { Events.Add($"find:{playerName}"); return Player; }
    public void CreditOffline(string playerName, AuctionSettlementCurrency currency, int amount) => Events.Add($"offline:{playerName}:{currency}:{amount}");
    public void AddGameLog(AuctionSettlementLogType type, int makeIndex, string playerName, int amount, string logAdd) => Events.Add($"log:{type}:{makeIndex}:{amount}:{logAdd}");
}

sealed class TestPlayer : IAuctionSettlementPlayer
{
    private uint gameGold, gamePoint, gold, gameDiamond, gameGird;
    public List<string> EventSink { get; set; } = [];
    public uint GameGold { get => gameGold; set { gameGold = value; EventSink.Add($"set-gamegold:{value}"); } }
    public uint GamePoint { get => gamePoint; set { gamePoint = value; EventSink.Add($"set-gamepoint:{value}"); } }
    public uint Gold { get => gold; set { gold = value; EventSink.Add($"set-gold:{value}"); } }
    public uint GameDiamond { get => gameDiamond; set { gameDiamond = value; EventSink.Add($"set-diamond:{value}"); } }
    public uint GameGird { get => gameGird; set { gameGird = value; EventSink.Add($"set-gird:{value}"); } }
    public void GameGoldChanged() { EventSink.Add("notify-gamegold"); }
    public void GoldChanged() { EventSink.Add("notify-gold"); }
    public void NewGamePointChanged() { EventSink.Add("notify-newpoint"); }
}
