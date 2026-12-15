using GameOfGeeM2.CSharp.RunGateNewIocp2;

Check(Wave8_077_DelphiSysUtilsTrimPolicy.Trim(" \tAlice\r\n") == "Alice", "ASCII controls and spaces are trimmed");
Check(Wave8_077_DelphiSysUtilsTrimPolicy.Trim("\u0000 Alice\u001f") == "Alice", "all edge code units through U+0020 are trimmed");
Check(Wave8_077_DelphiSysUtilsTrimPolicy.Trim("\u00a0") == "\u00a0", "NBSP is retained by Delphi SysUtils.Trim");
Check(Wave8_077_DelphiSysUtilsTrimPolicy.Trim("\u2003 Alice \u2003") == "\u2003 Alice \u2003", "em-space remains part of the name");
Check(Wave8_077_DelphiSysUtilsTrimPolicy.Trim("A\u0000B") == "A\u0000B", "interior control code units are preserved");
Check(Wave8_077_DelphiSysUtilsTrimPolicy.Trim(null) == string.Empty, "null managed string maps to empty text");

// Production validation must use the same Delphi SysUtils.Trim policy.
Check(Wave8_077_DelphiSysUtilsTrimPolicy.Trim("\u00a0").Length == 1, "Delphi sees NBSP as non-empty");
Check(LogClientPacketSettingsRules.ValidateUserName("\u00a0", Array.Empty<string>()) == string.Empty,
    "production validator preserves a Delphi-valid NBSP name");
Check(LogClientPacketSettingsRules.ValidateUserName("\u0000 \u001f", Array.Empty<string>()) == "人物名称不能为空",
    "production validator trims edge code units through U+0020");

Console.WriteLine("Wave8/077 Delphi SysUtils.Trim checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("Failed: " + name);
}
