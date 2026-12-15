using System.Text;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

var tokens = SerialWindowsTokenPolicy.Parse("队员 {$name:6} {$sex} {$job} {$level} {$mapid} {$mystery} {$hp:x} {bad} {$maxmp:999999999999999999999999}");
Check(tokens.Count == 13, "valid placeholders and intervening literal runs form ordered token list");
Check(tokens[0].VariableName.Length == 0 && tokens[0].Text == "队员 ", "leading literal retained");
Check(tokens[1] == new SerialWindowsFormatToken("$name", "{$name:6}", 6), "fixed width token parsed");
Check(tokens[3].VariableName == "$sex" && tokens[3].FixedLength == 0, "widthless token defaults to zero");
Check(tokens[5].VariableName == "$job", "job token parsed");
Check(tokens[9].VariableName == "$mapid", "map token parsed");
Check(tokens[11].VariableName == "$mystery", "unknown but syntactically valid variable is retained");
Check(tokens[12].VariableName.Length == 0 && tokens[12].Text == " {$hp:x} {bad} {$maxmp:999999999999999999999999}",
    "malformed widths remain grouped as literal text");

var member = new SerialWindowsGroupMember("小明", "M001", "边境地图", 1, 2, 78, 123, 456, 9, 10);
var caption = SerialWindowsTokenPolicy.FormatMemberCaption(tokens, member);
Check(caption.StartsWith("队员 小明     女 法 78 M001", StringComparison.Ordinal), "known values expand and fixed width pads right");
Check(!caption.Contains("$mystery", StringComparison.Ordinal), "syntactically valid unknown token expands to empty");
Check(caption.Contains("{bad}", StringComparison.Ordinal), "invalid token syntax remains visible");

var duplicates = SerialWindowsTokenPolicy.Parse("{$name}{$name:2}");
Check(duplicates.Count == 2 && SerialWindowsTokenPolicy.FormatMemberCaption(duplicates, member) == "小明小明",
    "duplicate tokens are retained and rendered in order");

var negatives = SerialWindowsTokenPolicy.Parse("{$name:-2}");
Check(negatives[0].FixedLength == -2 && SerialWindowsTokenPolicy.FormatMemberCaption(negatives, member) == "小明",
    "negative width is accepted but does not pad");

var malformed = SerialWindowsTokenPolicy.Parse("a{$name:no}b{$name:}c{$name:4:5}d{");
Check(malformed.Count == 1 && malformed[0].Text == "a{$name:no}b{$name:}c{$name:4:5}d{",
    "invalid numeric widths and unterminated opening brace remain one literal run");

var dollarOnly = SerialWindowsTokenPolicy.Parse("{$:4}");
Check(dollarOnly.Count == 1 && dollarOnly[0].VariableName == "$" &&
      SerialWindowsTokenPolicy.FormatMemberCaption(dollarOnly, member) == string.Empty,
    "Delphi accepts an otherwise unknown one-character token name");

var encoded = Encoding.GetEncoding("utf-8");
var fromBytes = SerialWindowsTokenPolicy.ParseBytes(encoded.GetBytes("你好{$name}"), encoded);
Check(fromBytes.Count == 2 && fromBytes[0].Text == "你好" && fromBytes[1].VariableName == "$name",
    "byte inputs use the explicitly selected encoding");

var withDuplicateAdded = SerialWindowsTokenPolicy.Add(duplicates, "$name", "manual", 0);
Check(withDuplicateAdded.Count == 3 && withDuplicateAdded[2].Text == "manual",
    "Add appends rather than de-duplicating");

Console.WriteLine("SerialWindowsDlg token policy compatibility checks passed.");
