using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string dealPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GameGoldDealDB.pas"));
string quickListPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MudUtil.pas"));
string staged = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GameGoldDealDB.cs"));
Check(dealPas.Contains("LastDealInfo.LastDeal := DealingInfo.Dealing", StringComparison.Ordinal) &&
      dealPas.Contains("if LastDealInfo.LastDeal.SellDateTime < DBRecord.LastDeal.SellDateTime", StringComparison.Ordinal),
    "Pascal keeps independent live last-deal values and date-orders buyer history on reload");
Check(quickListPas.Contains("CompareText(sName, Self.Strings[0])", StringComparison.Ordinal) &&
      quickListPas.Contains("if Self.Sorted", StringComparison.Ordinal),
    "TQuickList uses its case-insensitive text comparison mode for the unsorted name lists");
Check(staged.Contains("StringComparer.CurrentCultureIgnoreCase", StringComparison.Ordinal) &&
      staged.Contains("private sealed class LastDealInfo", StringComparison.Ordinal),
    "the staged implementation maps Delphi name comparison and independent last-deal snapshots");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var codec = new PackedGameGoldDealCodec(1, Encoding.Latin1);
string directory = Path.Combine(Path.GetTempPath(), "gold-deal-history-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
string file = Path.Combine(directory, "deals.dat");
var items = new DealItemsPayload([1, 2, 3, 4, 5, 6, 7, 8, 9]);
try
{
    CheckIndependentSnapshotsAndLivePurchaseOrder(codec, file, items);
    CheckBuyerHistoryUsesTimestampAfterReload(codec, file, items);
    CheckTextComparison(codec, file, items);
    Console.WriteLine("GameGoldDealDB history checks passed.");
}
finally
{
    Directory.Delete(directory, recursive: true);
}

static void CheckIndependentSnapshotsAndLivePurchaseOrder(
    PackedGameGoldDealCodec codec, string file, DealItemsPayload items)
{
    using var database = new GameGoldDealDB(codec);
    database.LoadFromFile(file);

    GameGoldDeal first = Offer("seller", "buyer", DateTime.Now.AddDays(-2), 100);
    Check(database.Sell(first, items) == 1, "first listing is accepted");
    const byte padding = 0xA5;
    long unusedSellerNameByte = 4 + 2 + Encoding.Latin1.GetByteCount(first.SellCharacterName);
    using (var seeded = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
    {
        seeded.Position = unusedSellerNameByte;
        seeded.WriteByte(padding);
    }
    Check(database.Buy(100, first, out _, out _) == 1, "first listing is purchased");
    using (var verify = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
    {
        verify.Position = unusedSellerNameByte;
        Check(verify.ReadByte() == padding, "purchase preserves unused current-record short-string padding");
        verify.Position = unusedSellerNameByte + PackedGameGoldDealCodec.DealRecordSize;
        Check(verify.ReadByte() == padding, "the source-equivalent history record copies the packed current bytes");
    }
    Check(database.QueryDealLog("buyer", out GameGoldDeal? firstLog) &&
          firstLog?.BuyCharacterName == "buyer" && firstLog.GameGold == 100,
        "first buyer receives a completed-history snapshot");

    GameGoldDeal replacement = Offer("seller", "nextBuyer", DateTime.Now.AddDays(-1), 75);
    Check(database.Sell(replacement, items) == 1, "seller can reuse the cleared current listing");
    Check(database.QueryDealLog("buyer", out GameGoldDeal? duringReplacement) &&
          duringReplacement?.BuyCharacterName == "buyer" && duringReplacement.GameGold == 100,
        "reusing a current listing does not mutate the earlier buyer's history");
    Check(database.Buy(75, replacement, out _, out _) == 1, "replacement listing is purchased");
    Check(database.QueryDealLog("buyer", out GameGoldDeal? retained) &&
          retained?.BuyCharacterName == "buyer" && retained.GameGold == 100,
        "a later purchase by the same seller preserves the prior buyer snapshot in memory");
    Check(database.QueryDealLog("seller", out GameGoldDeal? sellerLog) &&
          sellerLog?.BuyCharacterName == "nextBuyer" && sellerLog.GameGold == 75,
        "seller live history follows purchase order");
}

static void CheckBuyerHistoryUsesTimestampAfterReload(
    PackedGameGoldDealCodec codec, string file, DealItemsPayload items)
{
    File.Delete(file);
    using (var database = new GameGoldDealDB(codec))
    {
        database.LoadFromFile(file);
        GameGoldDeal newer = Offer("sellerA", "sharedBuyer", DateTime.Now.AddDays(-1), 80);
        GameGoldDeal older = Offer("sellerB", "sharedBuyer", DateTime.Now.AddDays(-2), 40);
        Check(database.Sell(newer, items) == 1 && database.Buy(80, newer, out _, out _) == 1,
            "first shared-buyer purchase completes");
        Check(database.Sell(older, items) == 1 && database.Buy(40, older, out _, out _) == 1,
            "later purchase can carry an earlier listing timestamp");
        Check(database.QueryDealLog("sharedBuyer", out GameGoldDeal? liveLog) &&
              liveLog?.SellCharacterName == "sellerB",
            "live buyer history follows the last completed purchase even when its listing timestamp is older");
    }

    using var reopened = new GameGoldDealDB(codec);
    reopened.LoadFromFile(file);
    Check(reopened.QueryDealLog("sharedBuyer", out GameGoldDeal? reloadedLog) &&
          reloadedLog?.SellCharacterName == "sellerA",
        "reload chooses the buyer record with the greatest stored SellDateTime");
}

static void CheckTextComparison(PackedGameGoldDealCodec codec, string file, DealItemsPayload items)
{
    File.Delete(file);
    CultureInfo previous = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        using var database = new GameGoldDealDB(codec);
        database.LoadFromFile(file);
        GameGoldDeal offer = Offer("I", "buyer", DateTime.Now, 10);
        Check(database.Sell(offer, items) == 1, "Turkish-culture listing is accepted");
        Check(database.QuerySell("ı", out GameGoldDeal? found, out _) && found?.SellCharacterName == "I",
            "Delphi-style CompareText name lookup observes the current culture's case folding");
    }
    finally
    {
        CultureInfo.CurrentCulture = previous;
    }
}

static GameGoldDeal Offer(string seller, string buyer, DateTime when, int gold) => new()
{
    DealState = GameGoldDealState.Normal,
    SellCharacterName = seller,
    BuyCharacterName = buyer,
    GameGold = gold,
    SellDateTime = when,
    ItemCount = 1
};
