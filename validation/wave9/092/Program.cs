using GameOfGeeM2.CSharp.ClientHge.GUI.Mir.RecoveredSlices;
using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MirNewUI205Dlg.pas"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MirNewUI205Dlg.cs"));
Check(delphi.Contains("StringReplace(FlblItemBagGameGold_Text, '<$name>', g_sGameGoldName, [rfIgnoreCase])", StringComparison.Ordinal),
    "Delphi first token replacement is case-insensitive");
Check(!delphi.Contains("rfReplaceAll", StringComparison.Ordinal),
    "Delphi does not request replacement of all occurrences");
Check(csharp.Contains("ReplaceFirstIgnoreCase", StringComparison.Ordinal),
    "staged production code uses first-match replacement");

Check(Wave9_092_MirNewUi205TokenReplacementPolicy.ReplaceTokens(
    "<$NAME> / <$name> / <$value> / <$VALUE>", "金", "123") == "金 / <$name> / 123 / <$VALUE>",
    "one case-insensitive occurrence per Delphi StringReplace call");
Check(Wave9_092_MirNewUi205TokenReplacementPolicy.ReplaceTokens(
    "<$name> <$value>", "<$value>", "123") == "123 <$value>",
    "the second Delphi replacement sees the first replacement's result");
Check(Wave9_092_MirNewUi205TokenReplacementPolicy.ReplaceTokens("plain text", "n", "v") == "plain text",
    "missing tokens leave text unchanged");
Check(Wave9_092_MirNewUi205TokenReplacementPolicy.ReplaceTokens(null, null, null) == string.Empty,
    "nil Delphi strings behave as empty strings");
Check(MirNewUI205Windows.ReplaceTokens("<$name> / <$name> / <$value> / <$value>", "gold", "7") ==
      "gold / <$name> / 7 / <$value>",
    "production ItemBagDirectPaint replacement matches Delphi's one-match-per-call behavior");

Console.WriteLine("Wave9/092 MirNewUI205 StringReplace checks passed.");
