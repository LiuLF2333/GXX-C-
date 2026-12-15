namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public enum AuctionSettlementCurrency
{
    GameGold = 0,
    GamePoint = 1,
    Gold = 2,
    GameDiamond = 3,
    GameGird = 4
}

public enum AuctionSettlementLogType
{
    GameGold,
    GamePoint,
    Gold,
    GameDiamond,
    GameGird
}

public interface IAuctionSettlementPlayer
{
    uint GameGold { get; set; }
    uint GamePoint { get; set; }
    uint Gold { get; set; }
    uint GameDiamond { get; set; }
    uint GameGird { get; set; }

    void GameGoldChanged();
    void GoldChanged();
    void NewGamePointChanged();
}

public interface IAuctionSettlementHost
{
    IAuctionSettlementPlayer? FindOnlinePlayer(string playerName);
    uint HumanMaxGold { get; }
    bool LogGameGoldEnabled { get; }
    bool LogGoldEnabled { get; }

    void CreditOffline(string playerName, AuctionSettlementCurrency currency, int amount);
    void AddGameLog(AuctionSettlementLogType type, int makeIndex, string playerName, int amount, string logAdd);
}

/// <summary>
/// Ports the nested IncPlayerGameMoney routine used by SqliteAuctionDB.DoRun.
/// The original updates an online player when present, otherwise deposits through
/// DataEngine, then emits the currency-specific audit log.
/// </summary>
public static class SqliteAuctionSettlementPolicy
{
    public static void Credit(
        IAuctionSettlementHost host,
        string playerName,
        int makeIndex,
        int currencyType,
        int prices,
        string logAdd)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(playerName);
        ArgumentNullException.ThrowIfNull(logAdd);

        IAuctionSettlementPlayer? player = host.FindOnlinePlayer(playerName);
        if (player is not null)
        {
            switch ((AuctionSettlementCurrency)currencyType)
            {
                case AuctionSettlementCurrency.GameGold:
                    player.GameGold = AddAndCap(player.GameGold, prices, uint.MaxValue);
                    player.GameGoldChanged();
                    break;
                case AuctionSettlementCurrency.GamePoint:
                    player.GamePoint = AddAndCap(player.GamePoint, prices, uint.MaxValue);
                    player.GameGoldChanged();
                    break;
                case AuctionSettlementCurrency.Gold:
                    player.Gold = AddAndCap(player.Gold, prices, host.HumanMaxGold);
                    player.GoldChanged();
                    break;
                case AuctionSettlementCurrency.GameDiamond:
                    player.GameDiamond = AddAndCap(player.GameDiamond, prices, uint.MaxValue);
                    player.NewGamePointChanged();
                    break;
                case AuctionSettlementCurrency.GameGird:
                    player.GameGird = AddAndCap(player.GameGird, prices, uint.MaxValue);
                    player.NewGamePointChanged();
                    break;
            }
        }
        else
        {
            if (!Enum.IsDefined(typeof(AuctionSettlementCurrency), currencyType))
                return;
            host.CreditOffline(playerName, (AuctionSettlementCurrency)currencyType, prices);
        }

        switch ((AuctionSettlementCurrency)currencyType)
        {
            case AuctionSettlementCurrency.GameGold when host.LogGameGoldEnabled:
                host.AddGameLog(AuctionSettlementLogType.GameGold, makeIndex, playerName, prices, logAdd);
                break;
            case AuctionSettlementCurrency.GamePoint when host.LogGameGoldEnabled:
                host.AddGameLog(AuctionSettlementLogType.GamePoint, makeIndex, playerName, prices, logAdd);
                break;
            case AuctionSettlementCurrency.Gold when host.LogGoldEnabled:
                host.AddGameLog(AuctionSettlementLogType.Gold, makeIndex, playerName, prices, logAdd);
                break;
            case AuctionSettlementCurrency.GameDiamond when host.LogGameGoldEnabled:
                host.AddGameLog(AuctionSettlementLogType.GameDiamond, makeIndex, playerName, prices, logAdd);
                break;
            case AuctionSettlementCurrency.GameGird when host.LogGameGoldEnabled:
                host.AddGameLog(AuctionSettlementLogType.GameGird, makeIndex, playerName, prices, logAdd);
                break;
        }
    }

    private static uint AddAndCap(uint current, int amount, uint cap)
    {
        long value = (long)current + amount;
        if (value > cap)
            value = cap;
        // Delphi assigns the Int64 result into a LongWord with range checking off;
        // negative credits therefore wrap to the corresponding unsigned value.
        return unchecked((uint)value);
    }
}
