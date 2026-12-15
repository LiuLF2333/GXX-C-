using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding legacyAnsi = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
var temporaryDirectory = Path.Combine(Path.GetTempPath(), "gameofgeem2-boxes-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temporaryDirectory);
try
{
    var runtime = new Runtime();
    var options = new BoxStorageOptions(temporaryDirectory + Path.DirectorySeparatorChar, Path.Combine(temporaryDirectory, "BoxsList.txt"))
    {
        TextEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        LegacyAnsiEncoding = legacyAnsi
    };
    var boxes = new BoxList(options, runtime);

    var lookup = new BoxItemList();
    var first = new BoxItem("Potion", 3);
    var second = new BoxItem("POTION", 4);
    lookup.Add(first);
    lookup.Add(second);
    Assert(ReferenceEquals(first, lookup.GetByName("potion")), "case-insensitive first lookup");
    Assert(ReferenceEquals(second, lookup.GetByName("potion", 4)), "name and count lookup");
    Assert(lookup.DeleteByName("PoTiOn", 3), "delete first matching name/count");
    Assert(lookup.Count == 1 && ReferenceEquals(second, lookup[0]), "delete leaves later duplicate intact");
    Assert(!lookup.DeleteByName("missing"), "delete missing item returns false");

    File.WriteAllLines(options.ListFile, ["0", "1"], options.TextEncoding);
    File.WriteAllLines(Path.Combine(temporaryDirectory, "0.txt"),
    [
        "1 10 20 30 40 50 60 7",
        "经验(250) 0 250",
        "声望(9) 0 9",
        "金刚石(5) 2 5",
        "Potion 1 3",
        new string('A', 48) + "中Z 0 1",
        "Unknown 0 1",
        "; comment"
    ], options.TextEncoding);
    File.WriteAllLines(Path.Combine(temporaryDirectory, "1.txt"), ["0 1 2 3 4 5 6 255", "Potion 0 2"], options.TextEncoding);

    boxes.LoadFromFile();
    Assert(boxes.Count == 2, "contiguous source list loaded");
    Assert(boxes.Find("potion") is null, "box names default to empty and lookup is case insensitive");
    Assert(boxes.Find(1)!.Settings.Count == 255, "TBoxSet byte narrowing retained");
    Assert(boxes[0].Settings.Next && boxes[0].Settings.NowGold == 0 && boxes[0].Settings.NowCount == 0, "box settings and runtime counters initialized");
    Assert(boxes[0].Give.Count == 3 && boxes[0].NoGive.Count == 1 && boxes[0].Center.Count == 1, "prize categories and unknown item filtering");
    Assert(runtime.LogMessages.Any(message => message.Contains("Unknown", StringComparison.Ordinal)), "unknown item logged and skipped");
    Assert(boxes[0].Give[0].ItemName == "经验" && boxes[0].Give[0].ItemCount == 250, "special counted item normalized");
    string truncatedAnsiName = new string('A', 48) + "中";
    Assert(boxes[0].Give[2].ItemName == truncatedAnsiName && legacyAnsi.GetByteCount(boxes[0].Give[2].ItemName) == 50,
        "item name uses Delphi ShortString[50] ANSI byte capacity");

    var clientItem = new BoxClientItem { MakeIndex = -42 };
    BoxSet returnedSettings = boxes.GetBoxItem(0, 0, 91, ref clientItem);
    Assert(returnedSettings.Gold == 10 && clientItem.MakeIndex == 91, "selected prize returns box settings and requested make index");
    Assert(clientItem.Standard.StdMode == 255 && clientItem.Standard.Looks == 1186 && clientItem.Standard.Price == 250, "experience prize client mapping");
    Assert(clientItem.Dura == 0 && clientItem.DuraMax == 0, "special prize preserves zeroed standard-item durability");

    boxes.GetBoxItem(0, 1, 93, ref clientItem);
    Assert(clientItem.Standard.Name == "Potion" && clientItem.Standard.Price == 3, "standard prize lookup and quantity");
    Assert(clientItem.Dura == 100 && clientItem.DuraMax == 100, "non-overlap prize starts at max durability");

    boxes.GetBoxItem(0, 2, 92, ref clientItem);
    Assert(clientItem.Standard.Name == "金刚石" && clientItem.Standard.Looks == 1187 && clientItem.Standard.Price == 5, "diamond prize uses runtime display name and fixed look");
    Assert(clientItem.Dura == 0 && clientItem.DuraMax == 0, "special prize preserves zeroed standard-item durability");

    boxes.SaveToFile();
    string[] saved = File.ReadAllLines(Path.Combine(temporaryDirectory, "0.txt"), options.TextEncoding);
    Assert(saved[0] == "1\t10\t20\t30\t40\t50\t60\t7\t", "settings line uses tab-separated fields and a trailing tab");
    Assert(saved.Any(line => line == "经验(250)\t0\t250"), "experience count encoded into item name on save");
    Assert(saved.Any(line => line == "Potion\t1\t3"), "standard item count is retained on save");
    Assert(saved.Any(line => line == truncatedAnsiName + "\t0\t1"), "saved item name retains only the first 50 ANSI bytes");

    var gapDir = Path.Combine(temporaryDirectory, "gap");
    Directory.CreateDirectory(gapDir);
    File.WriteAllLines(Path.Combine(gapDir, "BoxsList.txt"), ["0", "2"], options.TextEncoding);
    File.WriteAllLines(Path.Combine(gapDir, "0.txt"), ["0 0 0 0 0 0 0 0"], options.TextEncoding);
    File.WriteAllLines(Path.Combine(gapDir, "2.txt"), ["0 0 0 0 0 0 0 0"], options.TextEncoding);
    var gapBoxes = new BoxList(new BoxStorageOptions(gapDir + Path.DirectorySeparatorChar, Path.Combine(gapDir, "BoxsList.txt"))
    {
        TextEncoding = options.TextEncoding
    }, runtime);
    gapBoxes.LoadFromFile();
    Assert(gapBoxes.Count == 1, "numbering gap stops load but keeps prior boxes");

    Console.WriteLine("Box configuration and prize selection checks passed.");
}
finally
{
    Directory.Delete(temporaryDirectory, recursive: true);
}

static void Assert(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException("Failed: " + name);
}

sealed class Runtime : IBoxRuntime
{
    public string CreditPointName => "声望";
    public string GameDiamondName => "金刚石";
    public List<string> LogMessages { get; } = new();
    public int NextRandom(int exclusiveUpperBound) => 0;
    public bool IsOverlapItem(in BoxStandardItem item) => item.Looks == 1186;
    public void Log(string message) => LogMessages.Add(message);

    public bool TryGetStandardItem(string itemName, out BoxStandardItem item)
    {
        if (itemName == new string('A', 48) + "中Z")
        {
            item = new BoxStandardItem { Name = itemName, StdMode = 0, Looks = 13, Price = 1, DuraMax = 100 };
            return true;
        }
        if (string.Equals(itemName, "Potion", StringComparison.OrdinalIgnoreCase))
        {
            item = new BoxStandardItem { Name = "Potion", StdMode = 0, Looks = 12, Price = 1, DuraMax = 100 };
            return true;
        }
        item = default;
        return false;
    }
}
