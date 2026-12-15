using System.Text.Json;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

string root = AppContext.BaseDirectory;
using JsonDocument assignments = JsonDocument.Parse(
    File.ReadAllText(Path.Combine(root, "audit-assignments.json")));
JsonElement task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "055");

var expectedMappings = new Dictionary<string, string>(StringComparer.Ordinal)
{
    [@"M2Engine\ItemDropLimit.pas"] = @"CSharpPort\staged\M2Engine\ItemDropLimit.cs",
    [@"M2Engine\ItemEffects.pas"] = @"CSharpPort\staged\M2Engine\ItemEffects.cs",
    [@"M2Engine\ItemEvent.pas"] = @"CSharpPort\staged\M2Engine\ItemEvent.cs",
    [@"M2Engine\ItemRules.pas"] = @"CSharpPort\staged\M2Engine\ItemRules.cs",
    [@"M2Engine\ItmUnit.pas"] = @"CSharpPort\staged\M2Engine\ItmUnit.cs"
};

JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
Check(files.Length == expectedMappings.Count, "task 055 contains exactly five Pascal sources");
var sourceTexts = new Dictionary<string, string>(StringComparer.Ordinal);
var candidateTexts = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (JsonElement file in files)
{
    string source = file.GetProperty("source").GetString()!;
    string candidate = file.GetProperty("stagedCandidates").EnumerateArray().Single().GetString()!;
    Check(expectedMappings.TryGetValue(source, out string? expected) && candidate == expected,
        $"manifest mapping is exact for {source}");

    string sourceName = Path.GetFileName(source);
    string candidateName = Path.GetFileName(candidate);
    string sourcePath = Path.Combine(root, "sources", sourceName);
    string candidatePath = Path.Combine(root, "candidates", candidateName);
    Check(File.Exists(sourcePath), $"Delphi source is available for {sourceName}");
    Check(File.Exists(candidatePath), $"staged candidate is available for {candidateName}");
    sourceTexts.Add(sourceName, File.ReadAllText(sourcePath));
    candidateTexts.Add(sourceName, File.ReadAllText(candidatePath));
}

// Keep each compiled staged candidate anchored to source-visible contracts. The
// individual wave6/wave9 checks exercise several of these edge cases; this gate
// makes task mapping and the remaining core contracts part of one Release build.
Check(sourceTexts["ItemDropLimit.pas"].Contains("SameText(Rule.MapName, sMapName)", StringComparison.Ordinal) &&
      candidateTexts["ItemDropLimit.pas"].Contains("SameText(rule.MapName, map)", StringComparison.Ordinal) &&
      candidateTexts["ItemDropLimit.pas"].Contains("if (a is >= 'a' and <= 'z')", StringComparison.Ordinal) &&
      candidateTexts["ItemDropLimit.pas"].Contains("Wave9_073_DropLimitMapShortStringPolicy.Store", StringComparison.Ordinal),
    "drop-limit map comparison uses Delphi ASCII-only SameText and fixed-width ANSI map names");
Check(sourceTexts["ItemEffects.pas"].Contains("if not Add(ItemEffect) then", StringComparison.Ordinal) &&
      candidateTexts["ItemEffects.pas"].Contains("Add(effect); // duplicate indexes are ignored", StringComparison.Ordinal) &&
      candidateTexts["ItemEffects.pas"].Contains("Wave6ItemEffectsSaveFailurePolicy.SaveSilently", StringComparison.Ordinal),
    "item effects duplicate filtering and swallowed save failures are represented");
string itemEffectsPath = Path.Combine(Path.GetTempPath(), "Manifest055-EffectList-" + Guid.NewGuid().ToString("N") + ".txt");
try
{
    string[] effectColumns = Enumerable.Repeat("0", 42).ToArray();
    effectColumns[0] = "$A";
    effectColumns[1] = "$B";
    effectColumns[4] = "$10";
    File.WriteAllText(itemEffectsPath, string.Join('\t', effectColumns) + "\tHex effect\n", Encoding.UTF8);

    using var effects = new ItemEffects();
    effects.LoadFromFile(itemEffectsPath, Encoding.UTF8);
    Check(effects.Count == 1 && effects[0].Index == 10,
        "ItemEffects.LoadFromFile must accept Delphi hexadecimal indexes");
    Check(effects[0].FileIndex1 == 11 && effects[0].StartIndex1 == 16,
        "ItemEffects numeric fields must accept Delphi hexadecimal notation");
}
finally
{
    if (File.Exists(itemEffectsPath))
        File.Delete(itemEffectsPath);
}
Check(sourceTexts["ItemEvent.pas"].Contains("m_FreeItemList.Add(ItemObject)", StringComparison.Ordinal) &&
      candidateTexts["ItemEvent.pas"].Contains("_freeItems.Add(item)", StringComparison.Ordinal) &&
      sourceTexts["ItemEvent.pas"].Contains("m_dwRunTick) > 250", StringComparison.Ordinal) &&
      candidateTexts["ItemEvent.pas"].Contains("Elapsed(_runtime.TickCount, item.RunTick) > 250", StringComparison.Ordinal),
    "ground-item retirement and unsigned tick threshold behavior are represented");
Check(sourceTexts["ItemRules.pas"].Contains("StrToIntDef(Trim(sValue), 0)", StringComparison.Ordinal) &&
      candidateTexts["ItemRules.pas"].Contains("ParseUInt32OrZero", StringComparison.Ordinal) &&
      candidateTexts["ItemRules.pas"].Contains("internal static uint ParseUInt32OrZero", StringComparison.Ordinal) &&
      sourceTexts["ItemRules.pas"].Contains("Trim(sLineText)", StringComparison.Ordinal) &&
      candidateTexts["ItemRules.pas"].Contains("TrimDelphi(line.ToString())", StringComparison.Ordinal),
    "item-rule prices and saved rows retain Delphi integer parsing and Trim boundaries");
Check(sourceTexts["ItmUnit.pas"].Contains("if Random(nRate) = 0 then", StringComparison.Ordinal) &&
      candidateTexts["ItmUnit.pas"].Contains("if (Rand(rate) == 0) result++", StringComparison.Ordinal),
    "item upgrade random-range counting is represented");

string itemRuleDirectory = Path.Combine(Path.GetTempPath(), "Manifest055-" + Guid.NewGuid().ToString("N"));
try
{
    // Delphi does not create the environment directory while saving; the normal
    // host creates it during startup, so this fixture must do likewise.
    Directory.CreateDirectory(itemRuleDirectory);
    var rules = new ItemRules(new ManifestItemRulesHost(itemRuleDirectory));
    rules.Add("\u00A0Padded", new bool[ItemRule.FlagCount], new AuctionItemPricesLime());
    rules.SaveToFile();
    string savedRow = File.ReadAllLines(Path.Combine(itemRuleDirectory, "ItemRuleList.txt")).Single();
    Check(savedRow.StartsWith("\u00A0Padded\t", StringComparison.Ordinal),
        "ItemRules.SaveToFile must preserve leading NBSP because Delphi Trim does");
    Check(!savedRow.EndsWith(' '), "ItemRules.SaveToFile still removes the source's trailing ASCII padding");

    string[] flags = Enumerable.Repeat("0", ItemRule.FlagCount).ToArray();
    flags[0] = "1\t0";
    flags[1] = "1";
    File.WriteAllText(Path.Combine(itemRuleDirectory, "ItemRuleList.txt"),
        "tabbed\t" + string.Join(' ', flags) + "|", Encoding.UTF8);
    rules.LoadFromFile();
    Check(!rules[0].Flags[0] && rules[0].Flags[1] && !rules[0].Flags[2],
        "ItemRules.LoadFromFile splits flags on ASCII spaces only, preserving embedded tabs in a token");
}
finally
{
    if (Directory.Exists(itemRuleDirectory))
        Directory.Delete(itemRuleDirectory, recursive: true);
}

Console.WriteLine("Wave13 manifest 055 mapping, source-contract, and candidate compilation checks passed.");

sealed class ManifestItemRulesHost(string environmentDirectory) : IItemRulesHost
{
    public string EnvironmentDirectory { get; } = environmentDirectory;
    public int GetStandardItemIndex(string itemName) => 1;
    public Encoding TextFileEncoding => Encoding.UTF8;
    public Encoding AnsiEncoding => Encoding.UTF8;
    public byte[] CompressLegacyZlib(ReadOnlyMemory<byte> data) => data.ToArray();
    public uint BufferCrc(ReadOnlySpan<byte> data) => 0;
    public void SendEnabledAuctionItemList() { }
}
