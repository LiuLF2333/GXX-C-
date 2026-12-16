using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

string root = AppContext.BaseDirectory;
string pascal = File.ReadAllText(Path.Combine(root, "sources", "ItemRules.pas"));
string candidate = File.ReadAllText(Path.Combine(root, "candidates", "ItemRules.cs"));
Check(pascal.Contains("ExtractStrings([' '], [], PChar(Trim(sLineText)), TempList)", StringComparison.Ordinal) &&
      candidate.Contains("line = TrimDelphi(flagsText)", StringComparison.Ordinal),
    "the flag tokenizer trims Delphi control whitespace before splitting on ASCII spaces");
Check(pascal.Contains("AcutionItemPrices := ItemRule.PricesLime", StringComparison.Ordinal) &&
      candidate.Contains("ref AuctionItemPricesLime prices", StringComparison.Ordinal),
    "GetEx preserves the Pascal var-parameter boundary");

var host = new TestItemRulesHost(Path.Combine(Path.GetTempPath(), "Wave37-014-" + Guid.NewGuid().ToString("N")));
var rules = new ItemRules(host);

var prices = new AuctionItemPricesLime();
prices.Min[0] = 71;
prices.Max[0] = 81;
prices.Min[4] = 75;
prices.Max[4] = 85;
var flags = new bool[ItemRule.FlagCount];
flags[2] = true;
ItemRule? high = rules.Add("high", flags, prices);
ItemRule? low = rules.Add("low", new bool[ItemRule.FlagCount], prices);
Check(high is not null && low is not null && rules.Count == 2 &&
      rules[0].ItemName == "low" && rules[1].ItemName == "high",
    "Add inserts unique standard-item indices in ascending order");
Check(rules.Add("high", flags, prices) is null && ReferenceEquals(rules.Find("low"), low),
    "duplicate Add is ignored and Find resolves the registered item");
Check(rules.Get(30, 2) && !rules.Get(30, -1) && !rules.Get(30, ItemRule.FlagCount) &&
      !rules.Get(-1, 2),
    "Get honors stored flags and rejects invalid indices or flag numbers");

var untouched = new AuctionItemPricesLime();
untouched.Min[0] = 123;
untouched.Max[4] = 456;
AuctionItemPricesLime original = untouched;
Check(!rules.GetEx(999, 2, ref untouched) && ReferenceEquals(untouched, original) &&
      untouched.Min[0] == 123 && untouched.Max[4] == 456,
    "GetEx leaves its var prices untouched when the item is missing");
Check(!rules.GetEx(30, -1, ref untouched) && ReferenceEquals(untouched, original) &&
      untouched.Min[0] == 123 && untouched.Max[4] == 456,
    "GetEx leaves its var prices untouched for an invalid flag number");
Check(!rules.GetEx(30, 1, ref untouched) && ReferenceEquals(untouched, original) &&
      untouched.Min[0] == 71 && untouched.Max[4] == 85,
    "GetEx copies prices for an existing rule even when the selected flag is false");
Check(rules.Delete("low") && !rules.Delete("low") && rules.Count == 1,
    "Delete reports only the first successful removal");
rules.Clear();
Check(rules.Count == 0 && !rules.Get(30, 2), "Clear removes the rule table");

Directory.CreateDirectory(host.EnvironmentDirectory);
string[] loadedFlags = Enumerable.Repeat("0", ItemRule.FlagCount).ToArray();
loadedFlags[0] = "1";
loadedFlags[27] = "1";
string[] duplicateFlags = Enumerable.Repeat("0", ItemRule.FlagCount).ToArray();
duplicateFlags[0] = "0";
duplicateFlags[27] = "1";
File.WriteAllLines(Path.Combine(host.EnvironmentDirectory, "ItemRuleList.txt"),
[
    "auction\t\t" + string.Join(' ', loadedFlags) + "| 100 101 200 201 300 301 400 401 500 501",
    "auction\t\t" + string.Join(' ', duplicateFlags) + "| 900 901 902 903 904 905 906 907 908 909"
], Encoding.UTF8);

try
{
    rules.LoadFromFile();
    Check(rules.Count == 1 && rules[0].Flags[0] && rules[0].Flags[27],
        "LoadFromFile trims repeated tab padding before parsing flag zero and the auction flag");
    Check(rules[0].Prices.Min.SequenceEqual(new uint[] { 100, 200, 300, 400, 500 }) &&
          rules[0].Prices.Max.SequenceEqual(new uint[] { 101, 201, 301, 401, 501 }),
        "LoadFromFile parses all five min/max price pairs and ignores duplicate item indices");

    byte[] record = host.LastCompressedInput;
    Check(rules.EnabledAuctionItemListTextLength == 101 && record.Length == 101 && record[0] == 7 &&
          Encoding.Latin1.GetString(record, 1, 7) == "auction",
        "auction rules pack the 60-byte short-string record with the expected name");
    Check(ReadUInt32(record, 61) == 100 && ReadUInt32(record, 81) == 101 &&
          ReadUInt32(record, 77) == 500 && ReadUInt32(record, 97) == 501,
        "auction rule bounds are serialized as five little-endian min/max pairs");

    rules.SaveToFile();
    Check(host.SendCount == 0, "saving an unchanged compressed auction list does not resend it");
    rules[0].Prices.Min[0] = 777;
    rules.SaveToFile();
    Check(host.SendCount == 1 && rules.EnabledAuctionItemListTextLength == 101 &&
          ReadUInt32(host.LastCompressedInput, 61) == 777,
        "saving a changed auction record updates its payload and sends one list");
    rules.SaveToFile();
    Check(host.SendCount == 1, "unchanged repeated save does not send a second list");
}
finally
{
    if (Directory.Exists(host.EnvironmentDirectory))
        Directory.Delete(host.EnvironmentDirectory, recursive: true);
}

Console.WriteLine("Wave37/014 ItemRules checks passed.");

static uint ReadUInt32(byte[] value, int offset) =>
    (uint)(value[offset] | value[offset + 1] << 8 | value[offset + 2] << 16 | value[offset + 3] << 24);

sealed class TestItemRulesHost(string environmentDirectory) : IItemRulesHost
{
    public string EnvironmentDirectory { get; } = environmentDirectory;
    public Encoding TextFileEncoding => Encoding.UTF8;
    public Encoding AnsiEncoding => Encoding.Latin1;
    public byte[] LastCompressedInput { get; private set; } = Array.Empty<byte>();
    public int SendCount { get; private set; }

    public int GetStandardItemIndex(string itemName) => itemName switch
    {
        "low" => 10,
        "high" => 30,
        "auction" => 20,
        _ => -1
    };

    public byte[] CompressLegacyZlib(ReadOnlyMemory<byte> data)
    {
        LastCompressedInput = data.ToArray();
        return LastCompressedInput.ToArray();
    }

    public uint BufferCrc(ReadOnlySpan<byte> data)
    {
        uint hash = 2166136261;
        foreach (byte value in data)
            hash = unchecked((hash ^ value) * 16777619);
        return hash;
    }

    public void SendEnabledAuctionItemList() => SendCount++;
}
