using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

CheckSourceAnchors();
CheckCapacityAndCanonicalization();
CheckBoundaryBytes();
CheckHostAcp();
CheckCallerCompatibility();

Console.WriteLine("Wave 39 / 010 drop-limit map ShortString checks passed.");

static void CheckSourceAnchors()
{
    string dropLimitPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ItemDropLimit.pas"));
    string grobalPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));

    Check(
        dropLimitPas.Contains("MapName: string[MAP_NAME_LEN];", StringComparison.Ordinal) &&
        dropLimitPas.Contains("Result^:= ItemRule;", StringComparison.Ordinal) &&
        dropLimitPas.Contains("ItemRule.MapName := S1;", StringComparison.Ordinal) &&
        dropLimitPas.Contains("Sections: TStringList;", StringComparison.Ordinal) &&
        dropLimitPas.Contains("FIniFile.ReadSections(Sections);", StringComparison.Ordinal),
        "ItemDropLimit.pas declares a ShortString map name, copies the record into Add, and enumerates sections with TStringList");
    Check(
        grobalPas.Contains("MAP_NAME_LEN = 30;", StringComparison.Ordinal) &&
        Grobal2.MAP_NAME_LEN == 30 &&
        Wave9_073_DropLimitMapShortStringPolicy.CapacityBytes == 30,
        "the 30-byte MAP_NAME_LEN contract is shared by Delphi and C#");
}

static void CheckCapacityAndCanonicalization()
{
    Encoding cp936 = CreateEncoding(936);
    Encoding cp1252 = CreateEncoding(1252);
    string ascii30 = new('A', 30);
    string fifteenChinese = new('中', 15);
    string sixteenChinese = new('中', 16);

    Check(
        Wave9_073_DropLimitMapShortStringPolicy.Store(null, cp936) == string.Empty &&
        Wave9_073_DropLimitMapShortStringPolicy.Store(string.Empty, cp936) == string.Empty,
        "nil and empty managed strings become an empty ShortString");
    Check(
        Wave9_073_DropLimitMapShortStringPolicy.Store(ascii30, cp936) == ascii30 &&
        cp936.GetByteCount(ascii30) == 30,
        "exactly 30 ASCII bytes are retained");
    Check(
        Wave9_073_DropLimitMapShortStringPolicy.Store(new string('A', 31), cp936) == ascii30,
        "ASCII overflow is cut at 30 bytes");
    Check(
        Wave9_073_DropLimitMapShortStringPolicy.Store(fifteenChinese, cp936) == fifteenChinese &&
        cp936.GetByteCount(fifteenChinese) == 30,
        "15 CP936 Chinese characters occupy the full 30-byte capacity");

    string storedSixteen = Wave9_073_DropLimitMapShortStringPolicy.Store(sixteenChinese, cp936);
    Check(
        storedSixteen == fifteenChinese && cp936.GetByteCount(storedSixteen) == 30,
        "16 CP936 Chinese characters truncate to 15 complete characters");
    Check(
        Wave9_073_DropLimitMapShortStringPolicy.Store(new string('中', 100_000), cp936) == fifteenChinese,
        "a very large Unicode tail is still bounded by the 30-unit source and 30-byte destination limits");

    if (OperatingSystem.IsWindows())
    {
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store("A\u00B2B", cp936) == "A2B",
            "CP936 Windows best-fit maps U+00B2 to '2' even without truncation");
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store("A\u00A6B", cp936) == "A|B",
            "CP936 Windows best-fit maps U+00A6 to '|'");
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store("A\u03A9B", cp1252) == "AOB",
            "CP1252 Windows best-fit maps U+03A9 to 'O'");
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store(new string('A', 29) + "\u00B2Z", cp936) ==
                new string('A', 29) + "2" &&
            Wave9_073_DropLimitMapShortStringPolicy.Store(new string('A', 29) + "\u03A9Z", cp1252) ==
                new string('A', 29) + "O",
            "Windows best-fit runs before enforcing the 30-byte cap");
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store("A\u4E2DB", cp1252) == "A?B",
            "unmappable CP1252 input uses the Windows replacement character");
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store("A\u00B2B", Encoding.GetEncoding(936)) == "A2B",
            "the default CP936 Encoding uses Win32 best-fit rather than .NET's internal fallback");
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store("A\uD800B", cp936) == "A?B",
            "an unpaired UTF-16 surrogate is canonicalized through the ANSI conversion");
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store("\u00C9cole", cp936) == "\u00E9cole",
            "fitting CP936 map names are decoded from their best-fit ANSI bytes");
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store(new string('A', 29) + "\u00C9", cp936) ==
                new string('A', 29) + "?",
            "a case alias that crosses the 30-byte cap is still decoded from its truncated bytes");
    }
    else
    {
        Check(
            Wave9_073_DropLimitMapShortStringPolicy.Store("A\u4E2DB", cp1252) == "A?B",
            "non-Windows fallback canonicalizes unmappable input");
    }

    Check(
        Wave9_073_DropLimitMapShortStringPolicy.Store("MapA", Encoding.UTF8) == "MapA" &&
        Wave9_073_DropLimitMapShortStringPolicy.Store("\u4E2D", Encoding.UTF8) == "\u4E2D",
        "existing callers using UTF-8 still round-trip representable text");

    bool rejectedNullEncoding = false;
    try
    {
        _ = Wave9_073_DropLimitMapShortStringPolicy.Store("MapA", null!);
    }
    catch (ArgumentNullException)
    {
        rejectedNullEncoding = true;
    }
    Check(rejectedNullEncoding, "a null encoding retains the existing ArgumentNullException contract");
}

static void CheckBoundaryBytes()
{
    Encoding cp936 = CreateEncoding(936);
    string crossing = new string('A', 29) + "\u4E2DZ";
    byte[] fullBytes = cp936.GetBytes(crossing);
    Check(
        fullBytes.Length == 32 &&
        fullBytes[29] == 0xD6 &&
        fullBytes[30] == 0xD0 &&
        fullBytes[31] == (byte)'Z',
        "the fixture places a D6 D0 CP936 character across byte 30");

    string decodedPrefix = cp936.GetString(fullBytes, 0, 30);
    string stored = Wave9_073_DropLimitMapShortStringPolicy.Store(crossing, cp936);
    byte[] storedBytes = cp936.GetBytes(stored);
    Check(
        decodedPrefix == new string('A', 29) + "?" &&
        stored == decodedPrefix,
        "a CP936 lead byte split at byte 30 decodes to the replacement character");
    Check(
        cp936.GetByteCount(stored) == 30 &&
        storedBytes.Length == 30 &&
        storedBytes[^1] == (byte)'?',
        "the decoded split character still re-encodes within the 30-byte capacity");
    Check(
        Wave9_073_DropLimitMapShortStringPolicy.Store(stored, cp936) == stored,
        "the canonical split-tail result is stable when stored again");
}

static void CheckHostAcp()
{
    if (!OperatingSystem.IsWindows())
    {
        return;
    }

    int acp = checked((int)NativeMethods.GetACP());
    Encoding defaultEncoding = Encoding.GetEncoding(acp);
    Encoding replacementEncoding = CreateEncoding(acp);
    Check(defaultEncoding.CodePage == acp && replacementEncoding.CodePage == acp, "host ACP lookup is consistent");

    switch (acp)
    {
        case 936:
            Check(
                Wave9_073_DropLimitMapShortStringPolicy.Store("A\u00B2B", defaultEncoding) == "A2B" &&
                Wave9_073_DropLimitMapShortStringPolicy.Store("A\u00A6B", replacementEncoding) == "A|B",
                "the host CP936 ACP uses Windows best-fit");
            break;
        case 1252:
            Check(
                Wave9_073_DropLimitMapShortStringPolicy.Store("A\u03A9B", defaultEncoding) == "AOB" &&
                Wave9_073_DropLimitMapShortStringPolicy.Store("A\u4E2DB", replacementEncoding) == "A?B",
                "the host CP1252 ACP uses Windows best-fit and replacement");
            break;
        case 65001:
            Check(
                Wave9_073_DropLimitMapShortStringPolicy.Store("A\u4E2DB", defaultEncoding) == "A\u4E2DB",
                "a UTF-8 Windows ACP preserves representable text");
            break;
        default:
            string stored = Wave9_073_DropLimitMapShortStringPolicy.Store("MapA", defaultEncoding);
            Check(stored == "MapA", $"host ACP {acp} preserves an ASCII map name");
            break;
    }
}

static void CheckCallerCompatibility()
{
    Encoding cp936 = CreateEncoding(936);
    string incomingMap = new string('A', 29) + "\u4E2DZ";
    string expectedStored = new string('A', 29) + "?";
    string row = incomingMap + "\t0\t0\t0\t20250101\t0\t0\t0\t0\t0";
    string root = Path.Combine(Path.GetTempPath(), "Wave39_010_" + Guid.NewGuid().ToString("N"));

    try
    {
        var runtime = new FakeRuntime(root, cp936, row);
        using var manager = new TDropLimitManager(runtime);
        manager.LoadConfig();

        TDropLimitItem loadedItem = manager[0] ?? throw new InvalidOperationException("FAILED: LoadConfig did not load the section.");
        TDropItemRule loadedRule = loadedItem[0] ?? throw new InvalidOperationException("FAILED: LoadConfig did not load rule 0.");
        Check(
            loadedRule.MapName == expectedStored,
            "TStringList-style section loading still applies the runtime ShortString policy to MapName");
        Check(
            !manager.CanDropItem(new FakeEnvironment(expectedStored), "Sword"),
            "a zero-limit loaded rule matches the canonical decoded map name");

        var incoming = new TDropItemRule { MapName = incomingMap };
        TDropItemRule stored = loadedItem.Add(incoming);
        Check(incoming.MapName == incomingMap, "Add preserves the caller-owned incoming rule");
        Check(stored.MapName == expectedStored, "Add copies and applies the runtime ANSI byte policy");

        stored.MapName = "A\u00B2B";
        Check(
            OperatingSystem.IsWindows()
                ? stored.MapName == "A2B"
                : stored.MapName == "A?B",
            "subsequent edits through the stored rule use the same encoding policy");
        stored.MapName = "\u00C9cole";
        Check(
            stored.MapName == (OperatingSystem.IsWindows()
                ? "\u00E9cole"
                : cp936.GetString(cp936.GetBytes("\u00C9cole"))),
            "stored rules decode retained ANSI bytes, including best-fit aliases");
        Check(
            new TDropItemRule { MapName = incomingMap }.Copy().MapName == incomingMap,
            "Copy retains the existing behavior for rules not yet attached to a runtime");
    }
    finally
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }
}

static Encoding CreateEncoding(int codePage) =>
    Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);

static void Check(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException("FAILED: " + message);
    }
}

sealed class FakeRuntime(string root, Encoding encoding, string row) : IDropLimitRuntime
{
    public bool DropLimitEnabled => true;
    public string ConfigDirectory => Path.Combine(root, "config");
    public string LogDirectory => Path.Combine(root, "log");
    public DateTime Now => new(2025, 1, 1);
    public Encoding LegacyEncoding { get; } = encoding;
    public IDropLimitIni OpenIni(string path) => new FakeIni(row);
    public void WriteLogError(string message) { }
}

sealed class FakeIni(string row) : IDropLimitIni
{
    public IReadOnlyList<string> ReadSections() => ["Sword"];
    public string ReadString(string section, string key, string defaultValue = "") =>
        section == "Sword" && key == "0" ? row : defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue = false) => defaultValue;
    public void WriteString(string section, string key, string value) { }
    public void WriteBoolean(string section, string key, bool value) { }
    public void ClearSection(string section) { }
    public void EraseSection(string section) { }
    public void UpdateFile() { }
    public void Dispose() { }
}

sealed class FakeEnvironment(string mapName) : IDropLimitEnvironment
{
    public string MapName { get; } = mapName;
    public string MainMapName => MapName;
    public bool IsMirror => false;
    public bool IsFb => false;
}

internal static class NativeMethods
{
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    internal static extern uint GetACP();
}
