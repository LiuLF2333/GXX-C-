using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
int codePage = checked((int)NativeAcp.GetACP());
Encoding expectedEncoding = Encoding.GetEncoding(codePage,
    EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
string root = Path.Combine(Path.GetTempPath(), "snda-acp-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
string directory = root + Path.DirectorySeparatorChar;
string path = directory + SndaShopFilePathPolicy.FileName;
try
{
    using (var shop = new SndaShopList(new Catalog(), () => directory))
    {
        Check(shop.Add(new SndaShopItem
        {
            ShopType = 0,
            StdItem = new SndaStandardItem { Name = "中文药品", Looks = 17, Price = 25 },
            GameMoney = 2,
            ImageIndex = 380,
            ImageCount = 1,
            Memo1 = "生命恢复",
            Memo2 = "补充\r\n体力",
            ItemCount = 3,
            BulkBuy = true,
            BulkBuyCount = 8
        }), "ShopItemList record accepted");
        shop.SaveToFile();
    }

    string expectedText = "0\t中文药品\t17\t25|2\t380\t1\t生命恢复|补充|体力\t3\t1\t8" + Environment.NewLine;
    byte[] actualBytes = File.ReadAllBytes(path);
    byte[] expectedBytes = expectedEncoding.GetBytes(expectedText);
    Check(actualBytes.SequenceEqual(expectedBytes), "default SaveToFile bytes use the Windows ACP and no inferred UTF-8 encoding");

    using (var reloaded = new SndaShopList(new Catalog(), () => directory))
    {
        reloaded.LoadFromFile();
        SndaShopItem? item = reloaded.Get("中文药品");
        Check(item is not null && item.Memo1 == "生命恢复" && item.Memo2 == "补充\r\n体力" &&
              item.StdItem.Price == 25 && item.BulkBuy && item.BulkBuyCount == 8,
            "default LoadFromFile round-trips legacy ACP Chinese text and fields");
    }

    string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SndaShop.pas"));
    Check(pas.Contains("SaveList.SaveToFile(sFileName)", StringComparison.Ordinal) &&
          pas.Contains("LoadList.LoadFromFile(sFileName)", StringComparison.Ordinal),
        "validator is anchored to the source's default-encoding TStringList calls");
    Console.WriteLine($"SndaShop default ACP checks passed (ACP {codePage}).");
}
finally
{
    if (File.Exists(path)) File.Delete(path);
    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Catalog : ISndaShopCatalog
{
    public SndaStandardItem? GetStdItem(string name) =>
        name == "中文药品" ? new SndaStandardItem { Name = name, Looks = 17 } : null;
}

internal static class NativeAcp
{
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    internal static extern uint GetACP();
}
