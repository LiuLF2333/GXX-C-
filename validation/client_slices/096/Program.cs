using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

Check(ClientUtilityPolicy.ProcessFileNameSpecialChar(string.Empty) == string.Empty, "empty input stays empty");
Check(ClientUtilityPolicy.ProcessFileNameSpecialChar("Plain_文件-123") == "Plain_文件-123", "ordinary ASCII and Unicode text is unchanged");
Check(ClientUtilityPolicy.ProcessFileNameSpecialChar("/\\:*?\"<>|") == "{};@!~()-", "all nine reserved characters map in source order");
Check(ClientUtilityPolicy.ProcessFileNameSpecialChar("/a\\b:c*d?e\"f<g>h|i") == "{a}b;c@d!e~f(g)h-i", "embedded substitutions preserve adjacent text");
Check(ClientUtilityPolicy.ProcessFileNameSpecialChar("😀/😀") == "😀{😀", "supplementary Unicode surrogate pair remains intact");
Check(ClientUtilityPolicy.ProcessFileNameSpecialChar("a\0b|c") == "a\0b-c", "NUL and other untouched UTF-16 code units are preserved");

string same = "unchanged";
Check(ReferenceEquals(ClientUtilityPolicy.ProcessFileNameSpecialChar(same), same), "unchanged input may be returned verbatim");

Check(ClientUtilityPolicy.ProcessFileNameSpecialChar(null) == string.Empty, "nil Delphi string is treated as empty");

Console.WriteLine("Client utility slice 096 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
