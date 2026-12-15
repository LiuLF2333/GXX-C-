using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var trim = Wave8_037_CombatPowerVariableNamePolicy.TrimSysUtils;
var validate = Wave8_037_CombatPowerVariableNamePolicy.ValidateAfterTrim;

Check(trim(null) == string.Empty, "nil Delphi string trims to empty");
Check(trim(" \t\r\nD\u001f ") == "D", "ASCII controls and ordinary spaces are trimmed");
Check(trim("\u00a0D") == "\u00a0D", "leading NBSP is retained");
Check(trim("D\u00a0") == "D\u00a0", "trailing NBSP is retained");
Check(trim("\u00a0") == "\u00a0", "NBSP-only input is not empty after Delphi Trim");

Check(validate(" \tD\r") is null, "trimmed D prefix is supported");
Check(validate("N$anything") is null, "N prefix is accepted before the legacy N$ fallback");
Check(validate("\u00a0D") == "不支持的变量", "leading NBSP prevents a supported first character");
Check(validate("\u00a0") == "不支持的变量", "NBSP-only input reaches the unsupported-name error");
Check(validate("  ") == "变量名不能为空", "ASCII whitespace-only input is empty");
Check(validate("X") == "不支持的变量", "unsupported prefixes remain rejected");

Console.WriteLine("Wave8/037 combat-power variable-name checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
