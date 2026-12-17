using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding cp936 = Encoding.GetEncoding(
    936,
    EncoderFallback.ReplacementFallback,
    DecoderFallback.ReplacementFallback);

CheckSourceAnchors();
CheckShortStringCapacities(cp936);
CheckFileFormatsAndPersistence(cp936);

Console.WriteLine("Wave 39 / 006 SndaShop ShortString and file-format checks passed.");

static void CheckSourceAnchors()
{
    string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sources", "SndaShop.pas"));
    Check(pas.Contains("Memo1: string[18];", StringComparison.Ordinal) &&
          pas.Contains("Memo2: string[150];", StringComparison.Ordinal),
        "Delphi TShopItem declares Memo1/Memo2 as 18/150-byte ShortStrings");
    Check(pas.Contains("ShopItem.Memo1 := sMemo1;", StringComparison.Ordinal) &&
          pas.Contains("ShopItem.Memo2 := sMemo2;", StringComparison.Ordinal),
        "Delphi LoadFromFile assigns parsed strings to the ShortString record fields");
    Check(pas.Contains("ShopItem.Memo1 + '|' + sMemo2", StringComparison.Ordinal) &&
          pas.Contains("AnsiReplaceText(sMemo2, WideCRLF, '|')", StringComparison.Ordinal) &&
          pas.Contains("AnsiReplaceText(sMemo2, '|', WideCRLF)", StringComparison.Ordinal),
        "Delphi save/load maps Memo2 CRLF to the pipe marker");
    Check(pas.Contains("GetValidStr3(tStr, sMemo2, [ { ' ', } #9])", StringComparison.Ordinal) &&
          pas.Contains("LoadList.LoadFromFile(sFileName)", StringComparison.Ordinal) &&
          pas.Contains("SaveList.SaveToFile(sFileName)", StringComparison.Ordinal),
        "Delphi memo parsing is tab-only and load/save use TStringList");
}

static void CheckShortStringCapacities(Encoding cp936)
{
    using var shop = new SndaShopList(new Catalog(), () => string.Empty, cp936);

    var bestFit = NewItem("BestFit", "A\u00B2B", "A\u00A6B");
    Check(shop.Add(bestFit), "best-fit fixture is accepted");
    if (OperatingSystem.IsWindows())
    {
        Check(bestFit.Memo1 == "A2B" && bestFit.Memo2 == "A|B",
            "CP936 ShortString conversion uses Win32 flags-zero best fit");
    }

    var ascii = NewItem("AsciiCaps", new string('A', 19), new string('B', 151));
    Check(shop.Add(ascii), "ASCII capacity fixture is accepted");
    Check(ascii.Memo1 == new string('A', 18) && ascii.Memo2 == new string('B', 150),
        "Memo1/Memo2 stop at 18/150 ASCII bytes on Add");
    ascii.Memo1 = new string('C', 25);
    ascii.Memo2 = new string('D', 200);
    Check(ascii.Memo1 == new string('C', 18) && ascii.Memo2 == new string('D', 150),
        "direct property assignment after Add still enforces 18/150 bytes");

    var exact = NewItem("ExactChinese", new string('中', 9), new string('龙', 75));
    Check(shop.Add(exact), "exact Chinese boundary fixture is accepted");
    Check(exact.Memo1 == new string('中', 9) && cp936.GetByteCount(exact.Memo1) == 18 &&
          exact.Memo2 == new string('龙', 75) && cp936.GetByteCount(exact.Memo2) == 150,
        "9/75 CP936 Chinese characters fill 18/150 bytes exactly");

    var overlong = NewItem("OverlongChinese", new string('中', 10), new string('龙', 76));
    Check(shop.Add(overlong), "overlong Chinese fixture is accepted");
    Check(overlong.Memo1 == new string('中', 9) && cp936.GetByteCount(overlong.Memo1) == 18 &&
          overlong.Memo2 == new string('龙', 75) && cp936.GetByteCount(overlong.Memo2) == 150,
        "10/76 CP936 Chinese characters are truncated to 9/75");

    var split = NewItem(
        "SplitBoundary",
        new string('中', 8) + "A" + "中",
        new string('龙', 74) + "A" + "龙");
    Check(shop.Add(split), "split multibyte boundary fixture is accepted");
    Check(split.Memo1 == new string('中', 8) + "A?" && cp936.GetByteCount(split.Memo1) == 18 &&
          split.Memo2 == new string('龙', 74) + "A?" && cp936.GetByteCount(split.Memo2) == 150,
        "byte 18/150 cutting a CP936 character yields a single '?' and stays within capacity");

    var oneByteRoom = NewItem(
        "OneByteRoom",
        new string('E', 17) + "中",
        new string('F', 149) + "龙");
    Check(shop.Add(oneByteRoom), "one-byte-remaining fixture is accepted");
    Check(oneByteRoom.Memo1 == new string('E', 17) + "?" &&
          oneByteRoom.Memo2 == new string('F', 149) + "?",
        "a trailing CP936 lead byte at the exact 18/150 byte cap decodes as '?'");

    if (OperatingSystem.IsWindows())
    {
        var bestFitBoundary = NewItem(
            "BestFitBoundary",
            new string('G', 17) + "\u00B2",
            new string('H', 149) + "\u00B2");
        Check(shop.Add(bestFitBoundary), "best-fit boundary fixture is accepted");
        Check(bestFitBoundary.Memo1 == new string('G', 17) + "2" &&
              bestFitBoundary.Memo2 == new string('H', 149) + "2",
            "Win32 best-fit runs before the final 18/150 byte cap");

        int acp = checked((int)Native.GetACP());
        string probeText = acp == 1252 ? "A\u03A9B" : "A\u00B2B";
        string expectedProbe = acp == 1252 ? "AOB" : acp == 936 ? "A2B" : string.Empty;
        using var defaultShop = new SndaShopList(new Catalog());
        var defaultProbe = NewItem("DefaultAcp", probeText, probeText);
        Check(defaultShop.Add(defaultProbe), "default ACP fixture is accepted");
        if (expectedProbe.Length > 0)
        {
            Check(defaultProbe.Memo1 == expectedProbe && defaultProbe.Memo2 == expectedProbe,
                $"default ShortString conversion uses Win32 ACP {acp} best fit");
        }
    }
}

static void CheckFileFormatsAndPersistence(Encoding cp936)
{
    string root = Path.Combine(Path.GetTempPath(), "wave39-006-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
        CheckCanonicalRoundTrip(root, cp936);
        CheckLegacyRows(root, cp936);
        CheckInvalidFieldTails(root, cp936);
    }
    finally
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }
}

static void CheckCanonicalRoundTrip(string root, Encoding cp936)
{
    string directory = Path.Combine(root, "roundtrip") + Path.DirectorySeparatorChar;
    Directory.CreateDirectory(directory);
    string path = directory + SndaShopFilePathPolicy.FileName;
    string canonicalMemo1 = new string('中', 8) + "A?";
    string canonicalMemo2 = new string('龙', 74) + "\r\n";

    using (var shop = new SndaShopList(new Catalog(), () => directory, cp936))
    {
        var item = new SndaShopItem
        {
            ShopType = 3,
            StdItem = new SndaStandardItem { Name = "屠龙", Looks = 17, Price = 345 },
            GameMoney = 2,
            ImageIndex = 380,
            ImageCount = 1,
            Memo1 = new string('中', 8) + "A" + "中",
            Memo2 = new string('龙', 74) + "\r\n",
            ItemCount = 4,
            BulkBuy = true,
            BulkBuyCount = 7
        };
        Check(shop.Add(item), "round-trip item is accepted");
        Check(item.Memo1 == canonicalMemo1 && item.Memo2 == canonicalMemo2,
            "item carries canonical 18/150-byte boundary strings before save");
        shop.SaveToFile();
    }

    string expectedLine = "3\t屠龙\t17\t345|2\t380\t1\t" + canonicalMemo1 + "|" +
        new string('龙', 74) + "|\t4\t1\t7" + Environment.NewLine;
    byte[] expectedBytes = cp936.GetBytes(expectedLine);
    byte[] firstSave = File.ReadAllBytes(path);
    Check(firstSave.SequenceEqual(expectedBytes),
        "SaveToFile writes canonical CP936 bytes with '?' instead of a dangling lead byte");

    using (var reloaded = new SndaShopList(new Catalog(), () => directory, cp936))
    {
        reloaded.LoadFromFile();
        Check(reloaded.RecordCount == 1, "round-trip row reloads once");
        SndaShopItem loaded = reloaded.Get("屠龙") ??
            throw new InvalidOperationException("FAILED: round-trip item was not loaded");
        Check(loaded.Memo1 == canonicalMemo1 && loaded.Memo2 == canonicalMemo2 &&
              cp936.GetByteCount(loaded.Memo1) == 18 && cp936.GetByteCount(loaded.Memo2) == 150,
            "LoadFromFile restores 18/150-byte memos and the CRLF ending");
        Check(loaded.StdItem.Price == 345 && loaded.GameMoney == 2 && loaded.ItemCount == 4 &&
              loaded.BulkBuy && loaded.BulkBuyCount == 7,
            "LoadFromFile preserves the remaining shop fields");
        reloaded.SaveToFile();
    }

    Check(File.ReadAllBytes(path).SequenceEqual(firstSave),
        "reload then save is byte-stable for boundary memos and CRLF markers");
}

static void CheckLegacyRows(string root, Encoding cp936)
{
    string directory = Path.Combine(root, "legacy") + Path.DirectorySeparatorChar;
    Directory.CreateDirectory(directory);
    string path = directory + SndaShopFilePathPolicy.FileName;
    string source =
        "; comment\r\n" +
        "\r\n" +
        "1\tSpaceMemo\t17\t90|2\t0\t0\t短说明|第二行 含 空格\t2\t1\t9\r\n" +
        "2 LegacyScalar 17 55|1 12 3 旧说明|第二行 无空格\t4\t0\t-3\r\n" +
        "3\tMultiLine\t17\t10|0\t4\t5\t第一行|第二行|第三行\t1\t0\t99\r\n" +
        "4\tMissing\t17\t10|0\t1\t1\t丢弃|不存在\t1\t0\t0\r\n";
    File.WriteAllBytes(path, cp936.GetBytes(source));

    using var list = new SndaShopList(new Catalog(), () => directory, cp936);
    list.LoadFromFile();
    Check(list.RecordCount == 3, "blank, comment, and missing-catalog rows are skipped");

    SndaShopItem spaceMemo = list.Get("SpaceMemo") ??
        throw new InvalidOperationException("FAILED: tab-delimited row did not load");
    Check(spaceMemo.ImageIndex == 380 && spaceMemo.ImageCount == 1 &&
          spaceMemo.Memo1 == "短说明" && spaceMemo.Memo2 == "第二行 含 空格" &&
          spaceMemo.ItemCount == 2 && spaceMemo.BulkBuy && spaceMemo.BulkBuyCount == 9,
        "tab row applies zero defaults while preserving spaces in Memo2");

    SndaShopItem legacy = list.Get("LegacyScalar") ??
        throw new InvalidOperationException("FAILED: space-delimited scalar row did not load");
    Check(legacy.StdItem.Price == 55 && legacy.GameMoney == 1 &&
          legacy.ImageIndex == 12 && legacy.ImageCount == 3 &&
          legacy.Memo1 == "旧说明" && legacy.Memo2 == "第二行 无空格" &&
          legacy.ItemCount == 4 && !legacy.BulkBuy && legacy.BulkBuyCount == 1,
        "old space-delimited scalar fields load with the tab-delimited memo field");

    SndaShopItem multi = list.Get("MultiLine") ??
        throw new InvalidOperationException("FAILED: multiline memo row did not load");
    Check(multi.Memo2 == "第二行\r\n第三行" && cp936.GetByteCount(multi.Memo2) < 150,
        "each additional pipe in Memo2 becomes CRLF");

    list.SaveToFile();
    string expected =
        "1\tSpaceMemo\t17\t90|2\t380\t1\t短说明|第二行 含 空格\t2\t1\t9" + Environment.NewLine +
        "2\tLegacyScalar\t17\t55|1\t12\t3\t旧说明|第二行 无空格\t4\t0\t1" + Environment.NewLine +
        "3\tMultiLine\t17\t10|0\t4\t5\t第一行|第二行|第三行\t1\t0\t99" + Environment.NewLine;
    Check(File.ReadAllBytes(path).SequenceEqual(cp936.GetBytes(expected)),
        "SaveToFile normalizes loaded legacy rows to canonical tab-separated CP936");
}

static void CheckInvalidFieldTails(string root, Encoding cp936)
{
    string directory = Path.Combine(root, "invalid") + Path.DirectorySeparatorChar;
    Directory.CreateDirectory(directory);
    string path = directory + SndaShopFilePathPolicy.FileName;
    byte[] memo1Core = cp936.GetBytes(new string('中', 8) + "A");
    byte[] between = cp936.GetBytes("|" + new string('龙', 74) + "A");
    byte[] invalidPair = [0xD6, 0x3F];
    byte[] danglingEofTail = [0xD6];
    byte[] rawFile = JoinBytes(
        cp936.GetBytes("2\tRawInvalid\t17\t20|0\t380\t1\t"),
        memo1Core,
        invalidPair,
        between,
        invalidPair,
        cp936.GetBytes("\t3\t1\t8\r\n"),
        danglingEofTail);
    File.WriteAllBytes(path, rawFile);

    string canonicalMemo1 = new string('中', 8) + "A?";
    string canonicalMemo2 = new string('龙', 74) + "A?";
    using (var list = new SndaShopList(new Catalog(), () => directory, cp936))
    {
        list.LoadFromFile();
        Check(list.RecordCount == 1,
            "invalid CP936 pairs and a dangling EOF byte do not abort valid row loading");
        SndaShopItem item = list.Get("RawInvalid") ??
            throw new InvalidOperationException("FAILED: invalid-tail row did not load");
        Check(item.Memo1 == canonicalMemo1 && item.Memo2 == canonicalMemo2 &&
              cp936.GetByteCount(item.Memo1) == 18 && cp936.GetByteCount(item.Memo2) == 150,
            "invalid CP936 pairs decode to canonical '?' at the 18/150 byte capacities");
        list.SaveToFile();
    }

    string expected = "2\tRawInvalid\t17\t20|0\t380\t1\t" + canonicalMemo1 + "|" +
        canonicalMemo2 + "\t3\t1\t8" + Environment.NewLine;
    Check(File.ReadAllBytes(path).SequenceEqual(cp936.GetBytes(expected)),
        "SaveToFile drops the invalid EOF tail and rewrites invalid pairs as 0x3F");

    using var reloaded = new SndaShopList(new Catalog(), () => directory, cp936);
    reloaded.LoadFromFile();
    SndaShopItem roundTripped = reloaded.Get("RawInvalid") ??
        throw new InvalidOperationException("FAILED: canonicalized invalid-tail row did not reload");
    Check(roundTripped.Memo1 == canonicalMemo1 && roundTripped.Memo2 == canonicalMemo2,
        "canonicalized invalid-tail memos reload identically");
}

static SndaShopItem NewItem(string name, string memo1, string memo2) => new()
{
    ShopType = 0,
    StdItem = new SndaStandardItem { Name = name, Looks = 17, Price = 100 },
    GameMoney = 1,
    ImageIndex = 380,
    ImageCount = 1,
    Memo1 = memo1,
    Memo2 = memo2,
    ItemCount = 2,
    BulkBuy = true,
    BulkBuyCount = 5
};

static byte[] JoinBytes(params byte[][] parts)
{
    int length = 0;
    foreach (byte[] part in parts) length += part.Length;
    byte[] joined = new byte[length];
    int offset = 0;
    foreach (byte[] part in parts)
    {
        Buffer.BlockCopy(part, 0, joined, offset, part.Length);
        offset += part.Length;
    }
    return joined;
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class Catalog : ISndaShopCatalog
{
    public SndaStandardItem? GetStdItem(string name) =>
        string.Equals(name, "Missing", StringComparison.Ordinal)
            ? null
            : new SndaStandardItem { Name = name, Looks = 17, Price = 999 };
}

internal static class Native
{
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    internal static extern uint GetACP();
}
