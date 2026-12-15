using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var cp936 = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
var cp1252 = Encoding.GetEncoding(1252, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);

Check(CombatPowerShortStringPolicy.Assign(null, cp936) == string.Empty, "nil Delphi string becomes empty");
Check(CombatPowerShortStringPolicy.Assign(new string('A', 40), cp936).Length == 40, "40 single-byte characters are retained");
Check(CombatPowerShortStringPolicy.Assign(new string('A', 41), cp936) == new string('A', 40), "41 bytes truncate to 40");

var byteLimitedName = new string('中', 21);
var byteLimitedVariable = new CombatPowerVariable(byteLimitedName, 0, 0, 0, string.Empty, cp936);
Check(byteLimitedVariable.Name == new string('中', 20), "production variable constructor truncates at 40 ANSI bytes");
byteLimitedVariable.Name = new string('中', 21);
Check(byteLimitedVariable.Name == new string('中', 20), "production variable setter truncates at 40 ANSI bytes");
using var byteLimitedManager = new CombatPowerVariableManager(cp936);
Check(byteLimitedManager.Add(byteLimitedName, 0, 0, 0, string.Empty)?.Name == new string('中', 20),
    "production manager applies the configured ANSI byte limit");

string mixed = new string('A', 39) + "中";
string encodedCut = CombatPowerShortStringPolicy.Assign(mixed, cp936);
Check(cp936.GetByteCount(encodedCut) <= 40, "CP936 storage never exceeds the 40-byte capacity");
Check(encodedCut == cp936.GetString(cp936.GetBytes(mixed), 0, 40), "truncation decodes the first 40 source ANSI bytes");

// Character counts differ by code page; string[40] is still a byte-limited ShortString.
string unicodeName = new string('é', 41);
Check(CombatPowerShortStringPolicy.Assign(unicodeName, cp1252) == new string('é', 40), "single-byte code page retains 40 characters");
string chineseName = new string('中', 21);
string limitedChinese = CombatPowerShortStringPolicy.Assign(chineseName, cp936);
Check(cp936.GetByteCount(limitedChinese) <= 40 && cp936.GetByteCount(limitedChinese) >= 39,
    "multibyte code page is clipped at the packed byte boundary");

bool nullEncodingRejected = false;
try { CombatPowerShortStringPolicy.Assign("X", null!); }
catch (ArgumentNullException ex) { nullEncodingRejected = ex.ParamName == "ansiEncoding"; }
Check(nullEncodingRejected, "encoding is a required host policy");

Console.WriteLine("CombatPower short-string checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}
