using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string FindGameSource(string relativePath)
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        string candidate = Path.Combine(directory.FullName, relativePath);
        if (File.Exists(candidate))
            return candidate;
    }
    throw new FileNotFoundException("Could not locate " + relativePath);
}

static void CheckSourceLine(string parent, Encoding encoding, string sourceLine, bool shouldLoad, string label)
{
    string directory = Path.Combine(parent, "source-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    string listFile = Path.Combine(directory, "BoxsList.txt");
    File.WriteAllLines(listFile, [sourceLine], encoding);
    File.WriteAllLines(Path.Combine(directory, "0.txt"), ["0 0 0 0 0 0 0 1"], encoding);

    var boxes = new BoxList(new BoxStorageOptions(directory, listFile)
    {
        TextEncoding = encoding,
        LegacyAnsiEncoding = encoding
    }, new RecordingBoxRuntime());
    boxes.LoadFromFile();
    Check((boxes.Count == 1) == shouldLoad, label);
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding ansi1252 = Encoding.GetEncoding(1252,
    EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
Encoding ansi936 = Encoding.GetEncoding(936,
    EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);

Check(BoxShortString.Truncate("AΩB", ansi1252, maximumBytes: 50) == "AOB",
    "ShortString uses Windows best-fit conversion for code page 1252");
Check(BoxShortString.Truncate("A²B", ansi936, maximumBytes: 50) == "A2B",
    "ShortString uses Windows best-fit conversion for code page 936");
Check(BoxShortString.Truncate("A中B", ansi1252, maximumBytes: 50) == "A?B",
    "ShortString falls back to '?' when best-fit cannot map a character");
string defaultCanonical = BoxShortString.Truncate("A\uD800B", BoxShortString.DefaultEncoding, maximumBytes: 50);
Check(defaultCanonical == "A?B",
    "ShortString canonicalizes through the host ACP even when no byte truncation occurs");
var canonicalItem = new BoxItem("AΩB", 1, ansi1252);
Check(canonicalItem.ItemName == "AOB",
    "BoxItem stores the canonical ANSI form rather than the original Unicode text");
Check(BoxShortString.Truncate(new string('A', 49) + "Ω", ansi1252, maximumBytes: 50) == new string('A', 49) + "O",
    "best-fit canonicalization happens before the byte cap is applied");
Check(BoxShortString.Truncate("屠龙", ansi936, maximumBytes: 50) == "屠龙",
    "representable ANSI characters retain their original form");
string splitAnsi = BoxShortString.Truncate(new string('A', 49) + "中Z", ansi936, maximumBytes: 50);
Check(splitAnsi == new string('A', 49) + "?" && ansi936.GetByteCount(splitAnsi) == 50,
    "a multibyte ANSI character split by the byte cap decodes with the replacement character");
Check(BoxShortString.Truncate("content", ansi1252, maximumBytes: 0) == string.Empty,
    "zero ShortString capacity yields an empty string");
Check(BoxList.TryParseCountedSpecial("(7)", string.Empty, out string emptyName, out int emptyCount) &&
      emptyName == string.Empty && emptyCount == 7,
    "CompareLStr with an empty expected name recognizes a leading parenthesized count");
Check(BoxList.TryParseCountedSpecial("A(B(7)", "A(B", out string nestedName, out int nestedCount) &&
      nestedName == "A(B" && nestedCount == 0,
    "ArrestStringEx extracts from the first '(' even when the configured name contains '('");
Check(!BoxList.TryParseCountedSpecial("é(7)", "É", out _, out _),
    "CompareLStr applies ASCII-only case folding");

string hutilSource = File.ReadAllText(FindGameSource(Path.Combine("Common", "HUtil32.pas")));
Check(hutilSource.Contains("function Str_ToInt(Str: string; Def: LongInt): LongInt;", StringComparison.Ordinal) &&
      hutilSource.Contains("Result := StrToInt64(Str);", StringComparison.Ordinal),
    "Str_ToInt behavior is anchored to Common/HUtil32.pas");
const string arrestSignature =
    "function ArrestStringEx(const Source: WideString; const SearchStart, SearchEnd: WideChar; var ArrestStr: string): WideString;";
int arrestDeclaration = hutilSource.IndexOf(arrestSignature, StringComparison.Ordinal);
int arrestImplementation = arrestDeclaration < 0
    ? -1
    : hutilSource.IndexOf(arrestSignature, arrestDeclaration + arrestSignature.Length, StringComparison.Ordinal);
int arrestBodyEnd = arrestImplementation < 0
    ? -1
    : hutilSource.IndexOf("function ArrestStringEx_Ansi", arrestImplementation, StringComparison.Ordinal);
string arrestBody = arrestImplementation >= 0 && arrestBodyEnd > arrestImplementation
    ? hutilSource[arrestImplementation..arrestBodyEnd]
    : string.Empty;
Check(arrestBody.Contains("Result := Source;", StringComparison.Ordinal) &&
      arrestBody.Contains("ArrestStr := '';", StringComparison.Ordinal) &&
      arrestBody.Contains("if P2 <> nil then", StringComparison.Ordinal),
    "ArrestStringEx implementation is in Common/HUtil32.pas and preserves source/empty output without a pair");

string root = Path.Combine(Path.GetTempPath(), "box-parity-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    string detailFile = Path.Combine(root, "0.txt");
    File.WriteAllLines(detailFile,
    [
        "1 2147483648 4294967296 0x10 -$10 x10 9223372036854775808 $100000000",
        "经验(250\t0\t250",
        "经验($10) 0 0",
        "经验(+$10) 0 0",
        "经验(-x10) 1 0",
        "经验(0x80000000) 1 0",
        "经验(9223372036854775808) 2 0",
        "经验(10abc) 0 0",
        "经验(+12) 0 0",
        "经验(4294967296) 3 0"
    ], encoding);

    var runtime = new RecordingBoxRuntime();
    var boxes = new BoxList(new BoxStorageOptions(root, Path.Combine(root, "BoxsList.txt"))
    {
        TextEncoding = encoding,
        LegacyAnsiEncoding = ansi936
    }, runtime);

    Check(boxes.LoadBoxItemList(detailFile, 0), "the detail file should load as box zero");
    Check(boxes.Count == 1 &&
          boxes[0].Settings.Next &&
          boxes[0].Settings.Gold == int.MinValue &&
          boxes[0].Settings.GameGold == 0 &&
          boxes[0].Settings.AddGold == 16 &&
          boxes[0].Settings.AddGameGold == -16 &&
          boxes[0].Settings.EndGold == -1 &&
          boxes[0].Settings.EndGameGold == -1 &&
          boxes[0].Settings.Count == 255,
        "header fields follow Str_ToInt's first-character gate, unchecked narrowing, and fallback");
    Check(boxes[0].Give.Count == 5 && boxes[0].NoGive.Count == 2 &&
          boxes[0].Center.Count == 1 && boxes[0].EndNoGive.Count == 1,
        "special entries retain their configured category after numeric normalization");
    Check(boxes[0].Give.Select(item => item.ItemCount).SequenceEqual([0, 0, 16, 0, 12]) &&
          boxes[0].NoGive.Select(item => item.ItemCount).SequenceEqual([-16, int.MinValue]) &&
          boxes[0].Center[0].ItemCount == 0 &&
          boxes[0].EndNoGive[0].ItemCount == 0,
        "special quantities cover missing delimiters, the gate, signed hex, overflow, narrowing, and fallback zero");
    Check(boxes[0].Give.All(item => item.ItemName == "经验") &&
          boxes[0].NoGive.All(item => item.ItemName == "经验") &&
          boxes[0].Center[0].ItemName == "经验" &&
          boxes[0].EndNoGive[0].ItemName == "经验",
        "recognized special rewards normalize back to the configured special-item name");

    BoxItem configured = boxes[0].Give[0];
    Check(configured.ItemName == "经验" && configured.ItemCount == 0,
        "a special item with no closing parenthesis is normalized to 经验 with count zero");
    Check(runtime.StandardLookups == 0,
        "loading special items, including malformed quantities, must not query standard items");

    BoxClientItem clientItem = default;
    boxes.GetBoxItem(0, 0, 73001, ref clientItem);
    Check(clientItem.MakeIndex == 73001 &&
          clientItem.Standard.Name == "经验" &&
          clientItem.Standard.StdMode == 255 &&
          clientItem.Standard.Looks == 1186 &&
          clientItem.Standard.Color == 255 &&
          clientItem.Standard.Price == 0 &&
          clientItem.Dura == 0,
        "GetBoxItem preserves the zero quantity on the special reward");
    Check(runtime.StandardLookups == 0,
        "materializing the special reward must not query standard items");

    boxes.SaveToFile();
    string[] saved = File.ReadAllLines(detailFile, encoding);
    Check(saved.Length == 10 &&
          saved[0] == "1\t-2147483648\t0\t16\t-16\t-1\t-1\t255\t" &&
          saved[1] == "经验(0)\t0\t0",
        "saving writes parsed settings and normalizes the malformed special reward");
    Check(saved.Contains("经验(16)\t0\t16", StringComparer.Ordinal) &&
          saved.Contains("经验(-16)\t1\t-16", StringComparer.Ordinal) &&
          saved.Contains("经验(-2147483648)\t1\t-2147483648", StringComparer.Ordinal) &&
          saved.Contains("经验(12)\t0\t12", StringComparer.Ordinal),
        "saving preserves normalized special quantities in their original category lists");

    string standardFile = Path.Combine(root, "standard.txt");
    File.WriteAllLines(standardFile,
    [
        "0 0 0 0 0 0 0 1",
        "Potion 0x1 0x10"
    ], encoding);
    var standardRuntime = new RecordingBoxRuntime();
    var standardBoxes = new BoxList(new BoxStorageOptions(root, Path.Combine(root, "unused.txt"))
    {
        TextEncoding = encoding,
        LegacyAnsiEncoding = ansi936
    }, standardRuntime);
    Check(standardBoxes.LoadBoxItemList(standardFile, 0), "standard-entry fixture should load");
    Check(standardRuntime.StandardLookups == 1 &&
          standardBoxes[0].NoGive.Count == 1 &&
          standardBoxes[0].NoGive[0].ItemName == "Potion" &&
          standardBoxes[0].NoGive[0].ItemCount == 16,
        "category and standard-item quantity also use Str_ToInt hex parsing");

    (string Line, bool Loads, string Label)[] sourceLines =
    [
        ("0", true, "plain zero source loads"),
        (" 0", false, "the Str_ToInt gate rejects a leading space"),
        ("  +0", false, "a leading space is rejected before a sign"),
        ("$0", false, "the Str_ToInt gate rejects a bare dollar prefix"),
        ("  $0", false, "a leading space and dollar prefix are rejected"),
        ("x0", false, "the Str_ToInt gate rejects a bare x prefix"),
        ("  x0", false, "a leading space and x prefix are rejected"),
        ("4294967296", true, "Int64 to LongInt narrowing turns 2^32 into source zero"),
        ("$100000000", false, "a leading dollar prefix is rejected by the Str_ToInt gate"),
        ("0x0", true, "0x-prefixed hexadecimal source is accepted"),
        (" 0X0", false, "a leading space before 0X is rejected"),
        ("+0x0", true, "signed hexadecimal source is accepted"),
        ("-$0", true, "a sign may precede the dollar prefix"),
        ("0 ", false, "trailing ASCII space is rejected"),
        ("0\t", false, "trailing tab is rejected"),
        ("\t0", false, "leading tab is not an ASCII space"),
        ("+ $0", false, "spaces between a sign and the numeric token are rejected"),
        ("0x", false, "a hexadecimal prefix without digits falls back"),
        ("$", false, "a bare dollar prefix falls back"),
        ("x", false, "a bare x prefix falls back"),
        ("9223372036854775808", false, "positive Int64 overflow falls back to the negative sentinel")
    ];
    foreach (var sourceLine in sourceLines)
        CheckSourceLine(root, encoding, sourceLine.Line, sourceLine.Loads, sourceLine.Label);
}
finally
{
    Directory.Delete(root, recursive: true);
}

Console.WriteLine("Wave 38 / 002 Boxs parsing and ShortString checks passed.");

sealed class RecordingBoxRuntime : IBoxRuntime
{
    public string CreditPointName => "声望";
    public string GameDiamondName => "金刚石";
    public int StandardLookups { get; private set; }
    public int NextRandom(int exclusiveUpperBound) => 0;

    public bool TryGetStandardItem(string itemName, out BoxStandardItem item)
    {
        StandardLookups++;
        if (itemName == "Potion")
        {
            item = new BoxStandardItem { Name = itemName };
            return true;
        }
        item = default;
        return false;
    }

    public bool IsOverlapItem(in BoxStandardItem item) => false;
    public void Log(string message) { }
}
