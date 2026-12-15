using GameOfGeeM2.CSharp.DBServer.RecoveredHandlers;

Equal("alpha.dll", PluginEntryTrimPolicy.TrimLikeDelphi(" \talpha.dll\r\n"), "ASCII whitespace trimmed");
Equal("\u00a0alpha\u00a0.dll\u00a0", PluginEntryTrimPolicy.TrimLikeDelphi("\u00a0alpha\u00a0.dll\u00a0"), "non-breaking spaces retained");
Equal("a b.dll", PluginEntryTrimPolicy.TrimLikeDelphi("\ta b.dll\t"), "embedded spaces retained");
Equal(string.Empty, PluginEntryTrimPolicy.TrimLikeDelphi("\0\u001f \t"), "all code units through U+0020 trimmed");
Equal("", PluginEntryTrimPolicy.TrimLikeDelphi(""), "empty input remains empty");

Console.WriteLine("Wave8/041 Delphi plugin-entry trimming checks passed.");

static void Equal(string expected, string actual, string name)
{
    if (!string.Equals(expected, actual, StringComparison.Ordinal))
        throw new InvalidOperationException($"{name}: expected <{expected}>, got <{actual}>");
}
