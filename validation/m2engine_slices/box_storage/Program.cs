using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
int ansiCodePage = OperatingSystem.IsWindows() ? checked((int)NativeMethods.GetACP()) : 936;
Encoding legacyEncoding = Encoding.GetEncoding(ansiCodePage,
    EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);

string root = Path.Combine(Path.GetTempPath(), "gameofgeem2-box-encoding-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    const string detailText = "0\t0\t0\t0\t0\t0\t0\t1\t" + "\r\n" + "屠龙\t0\t1";
    string legacyDetailFile = Path.Combine(root, "0.txt");
    File.WriteAllText(legacyDetailFile, detailText, legacyEncoding);

    var defaultOptions = new BoxStorageOptions(root, Path.Combine(root, "BoxsList.txt"));
    Check(defaultOptions.TextEncoding.CodePage == ansiCodePage,
        "default box text encoding uses the Windows ANSI code page");

    var legacyBoxes = new BoxList(defaultOptions, new FakeRuntime());
    Check(legacyBoxes.LoadBoxItemList(legacyDetailFile, 0), "legacy encoded box file loads");
    Check(legacyBoxes[0].Give.Count == 1 && legacyBoxes[0].Give[0].ItemName == "屠龙",
        "Chinese item name survives default legacy-encoding load");
    legacyBoxes.SaveToFile();
    string legacyRoundTrip = File.ReadAllText(legacyDetailFile, legacyEncoding);
    Check(legacyRoundTrip.Contains("屠龙\t0\t1", StringComparison.Ordinal),
        "Chinese item name survives default legacy-encoding save");

    var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    string utf8DetailFile = Path.Combine(root, "utf8-0.txt");
    File.WriteAllText(utf8DetailFile, detailText, utf8);
    var overrideOptions = new BoxStorageOptions(root, Path.Combine(root, "Utf8BoxsList.txt"))
    {
        TextEncoding = utf8
    };
    var utf8Boxes = new BoxList(overrideOptions, new FakeRuntime());
    Check(utf8Boxes.LoadBoxItemList(utf8DetailFile, 0), "explicit UTF-8 override loads");
    utf8Boxes.SaveToFile();
    string utf8OutputFile = Path.Combine(root, "0.txt");
    Check(File.ReadAllText(utf8OutputFile, utf8).Contains("屠龙\t0\t1", StringComparison.Ordinal),
        "explicit UTF-8 override controls output encoding");

    Console.WriteLine("Box storage encoding checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static class NativeMethods
{
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    internal static extern uint GetACP();
}

sealed class FakeRuntime : IBoxRuntime
{
    public string CreditPointName => "声望";
    public string GameDiamondName => "金刚石";
    public int NextRandom(int exclusiveUpperBound) => 0;
    public bool TryGetStandardItem(string itemName, out BoxStandardItem item)
    {
        item = new BoxStandardItem { Name = itemName, DuraMax = 100 };
        return itemName == "屠龙";
    }
    public bool IsOverlapItem(in BoxStandardItem item) => false;
    public void Log(string message) { }
}
