using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Wave9_055_AuctionPriceConversionPolicy.Parse("0") == 0, "zero price");
Check(Wave9_055_AuctionPriceConversionPolicy.Parse(" 42 \t") == 42, "Delphi trim removes ASCII controls");
Check(Wave9_055_AuctionPriceConversionPolicy.Parse("-1") == uint.MaxValue,
    "negative signed Integer wraps when assigned to LongWord");
Check(Wave9_055_AuctionPriceConversionPolicy.Parse(int.MinValue.ToString()) == 0x80000000u,
    "Int32 minimum preserves its two's-complement bit pattern");
Check(Wave9_055_AuctionPriceConversionPolicy.Parse("2147483648") == 0,
    "signed Int32 overflow uses StrToIntDef default");
Check(Wave9_055_AuctionPriceConversionPolicy.Parse("$2A") == 42
    && Wave9_055_AuctionPriceConversionPolicy.Parse("0x2A") == 42
    && Wave9_055_AuctionPriceConversionPolicy.Parse("x2A") == 42,
    "StrToIntDef accepts Delphi dollar, 0x, and bare x hexadecimal prefixes");
Check(Wave9_055_AuctionPriceConversionPolicy.Parse("$80000000") == 0x80000000u
    && Wave9_055_AuctionPriceConversionPolicy.Parse("$FFFFFFFF") == uint.MaxValue
    && Wave9_055_AuctionPriceConversionPolicy.Parse("-$FFFFFFFF") == 1
    && Wave9_055_AuctionPriceConversionPolicy.Parse("$100000000") == 0,
    "hexadecimal parsing preserves signed Int32 bit patterns and rejects overflow");
Check(Wave9_055_AuctionPriceConversionPolicy.Parse("0$2A") == 0,
    "Delphi rejects the 0-dollar hexadecimal prefix");
Check(Wave9_055_AuctionPriceConversionPolicy.Parse("\u00A0 42 \u00A0") == 0,
    "Delphi Trim retains NBSP so numeric conversion falls back");
Check(ItemRules.ParseUInt32OrZero("-1") == uint.MaxValue,
    "production parser wraps signed -1 into LongWord");
Check(ItemRules.ParseUInt32OrZero("x2A") == 42,
    "production parser accepts the Delphi bare x hexadecimal prefix");
Check(ItemRules.ParseUInt32OrZero(" 42 \t") == 42,
    "production parser removes Delphi ASCII control whitespace");
Check(ItemRules.ParseUInt32OrZero("\u00A0 42 \u00A0") == 0,
    "production parser retains NBSP and falls back");

string testDirectory = Path.Combine(Path.GetTempPath(), "ItemRules-Wave9-055-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(testDirectory);
try
{
    string flags = new string('0', ItemRule.FlagCount);
    File.WriteAllLines(Path.Combine(testDirectory, "ItemRuleList.txt"),
    [
        $"signed\t{flags}| -1 2147483647 2147483648 17 -2147483648 18 42\u000b 19 -2147483649 20",
        $"trim\t{flags}| \u000b42\u000c 7\u00a0 8 9 10",
        $"hex\t{flags}| $2A 0x10 x7F -$FFFFFFFF $FFFFFFFF 1 2 3 4 5"
    ], Encoding.UTF8);

    var host = new ItemRulesTestHost(testDirectory);
    var productionRules = new ItemRules(host);
    productionRules.LoadFromFile();

    Check(productionRules.Count == 3, "production loader admits all valid item records");
    Check(productionRules[0].ItemName == "signed"
        && productionRules[0].Prices.Min.SequenceEqual(new uint[] { uint.MaxValue, 0, 0x80000000u, 42, 0 })
        && productionRules[0].Prices.Max.SequenceEqual(new uint[] { int.MaxValue, 17, 18, 19, 20 }),
        "production loader converts signed values, keeps Int32 maximum, and defaults on signed overflow");
    Check(productionRules[1].ItemName == "trim"
        && productionRules[1].Prices.Min.SequenceEqual(new uint[] { 42, 8, 10, 0, 0 })
        && productionRules[1].Prices.Max.SequenceEqual(new uint[] { 0, 9, 0, 0, 0 }),
        "production loader trims only through U+0020 and defaults when NBSP remains");
    Check(productionRules[2].ItemName == "hex"
        && productionRules[2].Prices.Min.SequenceEqual(new uint[] { 42, 127, uint.MaxValue, 2, 4 })
        && productionRules[2].Prices.Max.SequenceEqual(new uint[] { 16, 1, 1, 3, 5 }),
        "production loader parses all Delphi hexadecimal forms and wraps signed hexadecimal prices");
}
finally
{
    Directory.Delete(testDirectory, recursive: true);
}

string missingDirectory = Path.Combine(Path.GetTempPath(), "ItemRules-Wave9-055-missing-" + Guid.NewGuid().ToString("N"), "envir");
var missingDirectoryRules = new ItemRules(new ItemRulesTestHost(missingDirectory));
missingDirectoryRules.Add("no-create", new bool[ItemRule.FlagCount], new AuctionItemPricesLime());
missingDirectoryRules.SaveToFile();
Check(!Directory.Exists(missingDirectory),
    "SaveToFile must swallow a missing-directory error without creating Delphi's environment directory");

string sourcePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
    "../../../../../../../M2Engine/ItemRules.pas"));
string source = File.ReadAllText(sourcePath, Encoding.UTF8);
Check(source.Contains("StrToIntDef(Trim(sValue), 0)", StringComparison.Ordinal),
    "Delphi source uses signed StrToIntDef with zero fallback");
string portPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
    "../../../../../../../CSharpPort/staged/M2Engine/ItemRules.cs"));
string port = File.ReadAllText(portPath, Encoding.UTF8);
Check(port.Contains("internal static uint ParseUInt32OrZero(string value)", StringComparison.Ordinal)
    && port.Contains("NumberStyles.AllowHexSpecifier", StringComparison.Ordinal),
    "production parser uses signed decimal and hexadecimal StrToIntDef conversion");

Console.WriteLine("Wave9/055 auction-price conversion checks passed, including production ItemRules.LoadFromFile.");

sealed class ItemRulesTestHost(string environmentDirectory) : IItemRulesHost
{
    public string EnvironmentDirectory { get; } = environmentDirectory;
    public Encoding TextFileEncoding => Encoding.UTF8;
    public Encoding AnsiEncoding => Encoding.Latin1;

    public int GetStandardItemIndex(string itemName) => itemName switch
    {
        "signed" => 1,
        "trim" => 2,
        "hex" => 3,
        _ => -1
    };

    public byte[] CompressLegacyZlib(ReadOnlyMemory<byte> data) => data.ToArray();
    public uint BufferCrc(ReadOnlySpan<byte> data) => 0;
    public void SendEnabledAuctionItemList() { }
}
