using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string name) { if (!value) throw new Exception("FAILED: " + name); }
var codec = new PackedGameGoldDealCodec(1, Encoding.Latin1);
string path = Path.Combine(Path.GetTempPath(), "GameGoldDealDB-smoke-" + Guid.NewGuid().ToString("N") + ".dat");
var items = new DealItemsPayload(Enumerable.Range(1, 9).Select(x => (byte)x).ToArray());
var offer = new GameGoldDeal { DealState = GameGoldDealState.Normal, SellCharacterName = "seller", BuyCharacterName = "buyer", GameGold = 100, GameDiamond = 2, SellDateTime = DateTime.Now, ItemCount = 1 };
try
{
    foreach (int partialHeaderLength in new[] { 1, 2, 3 })
    {
        using (var truncated = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
            truncated.Write(Enumerable.Repeat((byte)0x01, partialHeaderLength).ToArray());

        using (var recovered = new GameGoldDealDB(codec))
        {
            recovered.LoadFromFile(path);
            Check(recovered.Header == 0 && new FileInfo(path).Length == 4,
                $"partial {partialHeaderLength}-byte nonzero header resets to an empty database");
            Check(recovered.Sell(offer, items) == 1 && recovered.Header == 1,
                $"database accepts a sale after recovering a {partialHeaderLength}-byte header");
        }

        using (var reloadedPartial = new GameGoldDealDB(codec))
        {
            reloadedPartial.LoadFromFile(path);
            Check(reloadedPartial.Header == 1 && reloadedPartial.QueryDeal("buyer", out var recoveredDeal, out _) &&
                  recoveredDeal?.SellCharacterName == "seller",
                $"sale after {partialHeaderLength}-byte recovery remains readable after reload");
        }
    }
    File.Delete(path);

    using (var db = new GameGoldDealDB(codec))
    {
        db.LoadFromFile(path);
        Check(db.Sell(offer, items) == 1, "sell inserts record");
        Check(db.QueryDeal("buyer", out var queried, out var queriedItems) && queried?.SellCharacterName == "seller", "query buy-side record");
        Check(queriedItems!.Bytes.SequenceEqual(items.Bytes), "items roundtrip");
        Check(db.Buy(99, offer, out _, out _) == -4, "insufficient currency");

        long unusedNameByteOffset = 4 + 2 + Encoding.Latin1.GetByteCount(offer.SellCharacterName);
        const byte preservedPadding = 0xA5;
        using (var seeded = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            seeded.Position = unusedNameByteOffset;
            seeded.WriteByte(preservedPadding);
        }
        Check(db.Buy(100, offer, out var bought, out var boughtItems) == 1, "successful buy");
        byte observedPadding;
        using (var verify = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            verify.Position = unusedNameByteOffset;
            observedPadding = (byte)verify.ReadByte();
        }
        Check(observedPadding == preservedPadding, "buy preserves unused short-string padding in current record");
        Check(bought?.DealState == GameGoldDealState.Normal && boughtItems!.Bytes.SequenceEqual(items.Bytes), "purchase returns offer");
        Check(db.QueryDealLog("buyer", out var buyLog) && buyLog?.DealState == GameGoldDealState.Succeed, "buyer history");
        Check(db.QueryDealLog("seller", out var sellLog) && sellLog?.DealState == GameGoldDealState.Succeed, "seller history");

        var second = offer with { BuyCharacterName = "buyer2", GameGold = 90, SellDateTime = DateTime.Now };
        Check(db.Sell(second, items) == 1, "reuses cleared seller slot");
        Check(db.BuyerCancel("buyer2"), "buyer cancellation");
        Check(db.QuerySell("seller", out var canceled, out _) && canceled?.DealState == GameGoldDealState.Cancel, "cancel state visible to seller");
    }

    using (var reloaded = new GameGoldDealDB(codec))
    {
        reloaded.LoadFromFile(path);
        Check(reloaded.QuerySell("seller", out var persisted, out _) && persisted?.DealState == GameGoldDealState.Cancel, "cancellation persists");
        Check(reloaded.QueryDealLog("buyer", out var persistedLog) && persistedLog?.DealState == GameGoldDealState.Succeed, "history persists across reload");
    }
    Console.WriteLine("GameGoldDealDB smoke checks passed.");
}
finally { if (File.Exists(path)) File.Delete(path); }
