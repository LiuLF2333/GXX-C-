using GameOfGeeM2.CSharp.M2Engine.Forms;

Check(Wave8_066_DelphiMissionPageTrimPolicy.Trim(" \t页面名称\r\n") == "页面名称",
    "Delphi Trim removes ASCII controls and spaces at the edges.");
Check(Wave8_066_DelphiMissionPageTrimPolicy.Trim("\u00A0页面\u2003") == "\u00A0页面\u2003",
    "NBSP and em-space are not removed by Delphi SysUtils.Trim.");
Check(Wave8_066_DelphiMissionPageTrimPolicy.Trim("  \u00A0  ") == "\u00A0",
    "ASCII spaces are removed while an embedded Unicode whitespace remains.");
Check(Wave8_066_DelphiMissionPageTrimPolicy.Trim("\u0000\u001F") == string.Empty,
    "All edge code units through U+0020 are removed.");
Check(Wave8_066_DelphiMissionPageTrimPolicy.Trim(string.Empty) == string.Empty,
    "Empty input remains empty.");
CheckThrows<ArgumentNullException>(() => Wave8_066_DelphiMissionPageTrimPolicy.Trim(null!),
    "A null CLR reference is rejected at the policy boundary.");

Console.WriteLine("Wave8/066 mission page Delphi trim checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void CheckThrows<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }

    throw new InvalidOperationException(message);
}
