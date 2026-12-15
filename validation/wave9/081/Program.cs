using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Wave9_081_GeneralConfigTrimPolicy.Trim(null) == string.Empty, "nil managed Delphi string becomes empty");
Check(Wave9_081_GeneralConfigTrimPolicy.Trim(" \t\r\n\0Gate\0 ") == "Gate", "ASCII and control boundaries are removed");
Check(Wave9_081_GeneralConfigTrimPolicy.Trim("\u0000Gate\u001F") == "Gate", "the entire U+0000..U+001F control range is removed");
Check(Wave9_081_GeneralConfigTrimPolicy.Trim("\u0020Gate\u0020") == "Gate", "U+0020 is included in the trim range");
Check(Wave9_081_GeneralConfigTrimPolicy.Trim("\u0021Gate\u0021") == "\u0021Gate\u0021", "U+0021 is outside the trim range");
Check(Wave9_081_GeneralConfigTrimPolicy.Trim("\u00A0Gate\u00A0") == "\u00A0Gate\u00A0", "NBSP is retained by SysUtils.Trim");
Check(Wave9_081_GeneralConfigTrimPolicy.Trim("\u2003Gate\u2003") == "\u2003Gate\u2003", "EM SPACE is retained by SysUtils.Trim");
Check(Wave9_081_GeneralConfigTrimPolicy.Trim(" Gate ") == "Gate", "ordinary spaces are removed");
Check(Wave9_081_GeneralConfigTrimPolicy.Trim("a b") == "a b", "internal spaces remain unchanged");
Check(GeneralConfigForm.TrimEditValue("\u00A0Gate\u00A0") == "\u00A0Gate\u00A0", "the production input normalizer preserves Unicode whitespace");
Check(GeneralConfigForm.TrimEditValue("\0Gate\u001F") == "Gate", "the production input normalizer removes Delphi edge controls");

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GeneralConfig.pas"));
string cs = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GeneralConfig.cs"));
Check(pas.Contains("Gateaddr := Trim(EditGateAddr.Text)", StringComparison.Ordinal), "Delphi trims network edit inputs");
Check(pas.Contains("GameName := Trim(EditGameName.Text)", StringComparison.Ordinal), "Delphi trims server name inputs");
Check(pas.Contains("GuildDir := Trim(EditGuildDir.Text)", StringComparison.Ordinal), "Delphi trims directory inputs");
Check(cs.Contains("private string Value(string key) => TrimEditValue(_text[key].Text);", StringComparison.Ordinal),
    "all GeneralConfig save handlers route edit values through the Delphi-compatible trim policy");
Check(cs.Contains("internal static string TrimEditValue(string? value) => Wave9_081_GeneralConfigTrimPolicy.Trim(value);", StringComparison.Ordinal),
    "the production input normalizer uses the tested Delphi-compatible policy");
Check(!cs.Contains("_text[key].Text.Trim()", StringComparison.Ordinal),
    "GeneralConfig save handlers do not use the broader .NET Unicode trim");

Console.WriteLine("Wave9/081 GeneralConfig Delphi Trim checks passed.");
