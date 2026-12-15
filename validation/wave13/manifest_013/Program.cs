using System.Text.Json;
using GameOfGeeM2.CSharp.ClientHge.GUI.Mir.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string root = AppContext.BaseDirectory;
using JsonDocument assignments = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "audit-assignments.json")));
JsonElement task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "013");
var expectedMappings = new Dictionary<string, string>(StringComparer.Ordinal)
{
    [@"Client-HGE\GUI\Mir\Mir176WindowsDlg.pas"] = @"CSharpPort\staged\Client-HGE\GUI\Mir\Mir176WindowsDlg.cs",
    [@"Client-HGE\GUI\Mir\Mir185WindowsDlg.pas"] = @"CSharpPort\staged\Client-HGE\GUI\Mir\Mir185WindowsDlg.cs",
    [@"Client-HGE\GUI\Mir\MirNewUI205Dlg.pas"] = @"CSharpPort\staged\Client-HGE\GUI\Mir\MirNewUI205Dlg.cs",
    [@"Client-HGE\GUI\Mir\MirSequelDlg.pas"] = @"CSharpPort\staged\Client-HGE\GUI\Mir\MirSequelDlg.cs"
};
JsonElement[] manifestFiles = task.GetProperty("files").EnumerateArray().ToArray();
Check(manifestFiles.Length == expectedMappings.Count, "task 013 contains exactly four Pascal sources");
var pascal = new Dictionary<string, string>(StringComparer.Ordinal);
var csharp = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (JsonElement file in manifestFiles)
{
    string source = file.GetProperty("source").GetString()!;
    string candidate = file.GetProperty("stagedCandidates").EnumerateArray().Single().GetString()!;
    Check(expectedMappings.TryGetValue(source, out string? expected) && candidate == expected,
        $"manifest mapping is exact for {source}");
    string sourceName = Path.GetFileName(source);
    string candidateName = Path.GetFileName(candidate);
    Check(File.Exists(Path.Combine(root, sourceName)), $"Pascal source is available for {sourceName}");
    Check(File.Exists(Path.Combine(root, candidateName)), $"staged candidate is available for {candidateName}");
    pascal.Add(sourceName, File.ReadAllText(Path.Combine(root, sourceName)));
    csharp.Add(sourceName, File.ReadAllText(Path.Combine(root, candidateName)));
}

// Tie each compiled candidate to source-visible, active behavior. Detailed behavior
// checks also run in the earlier per-unit validators; these assertions keep this
// manifest gate sensitive to mapping drift and the key source contracts.
Check(pascal["Mir176WindowsDlg.pas"].Contains("if MagicIndex + 5 < g_MagicList.Count then", StringComparison.Ordinal) &&
      csharp["Mir176WindowsDlg.pas"].Contains("else if (host.MagicIndex + 5 < host.MagicCount)", StringComparison.Ordinal) &&
      csharp["Mir176WindowsDlg.pas"].Contains("CreateLegacyAnsiEncoding()", StringComparison.Ordinal),
    "176 source paging bound and CP936 byte-width caption behavior are represented");
Check(pascal["Mir185WindowsDlg.pas"].Contains("DStateTabSheet5.TabVisible := False", StringComparison.Ordinal) &&
      csharp["Mir185WindowsDlg.pas"].Contains("Control(\"DStateTabSheet5\")).TabVisible = false", StringComparison.Ordinal) &&
      csharp["Mir185WindowsDlg.pas"].Contains("DStatePageControl", StringComparison.Ordinal),
    "185 fifth-tab visibility and page-control behavior are represented");
Check(pascal["MirNewUI205Dlg.pas"].Contains("StringReplace(S, '<$value>', sTempName, [rfIgnoreCase])", StringComparison.Ordinal) &&
      !pascal["MirNewUI205Dlg.pas"].Contains("rfReplaceAll", StringComparison.Ordinal) &&
      csharp["MirNewUI205Dlg.pas"].Contains("ReplaceFirstIgnoreCase", StringComparison.Ordinal),
    "205 token substitution keeps Delphi's case-insensitive first-match policy");
Check(Wave9_092_MirNewUi205TokenReplacementPolicy.ReplaceTokens(
          "<$NAME> <$name> <$value> <$VALUE>", "gold", "7") == "gold <$name> 7 <$VALUE>" &&
      Wave9_092_MirNewUi205TokenReplacementPolicy.ReplaceTokens(
          "<$name> <$value>", "<$value>", "7") == "7 <$value>",
    "205 replacement calls preserve first-match and sequential substitution semantics");
Check(pascal["MirSequelDlg.pas"].Contains("if SCREENWIDTH <> 1024 then begin", StringComparison.Ordinal) &&
      csharp["MirSequelDlg.pas"].Contains("if (_host.ScreenWidth != 1024)", StringComparison.Ordinal) &&
      csharp["MirSequelDlg.pas"].Contains("SetUp(\"DChatMemo.ScrollImageIndex\", 500, isImageIndex: true)", StringComparison.Ordinal),
    "Sequel 1024px image choice and scroll-thumb single-index update are represented");

Console.WriteLine("Wave13 manifest 013 mapping and source-contract checks passed.");

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent
{
    public enum GuiClientVersion : byte { Cv176, Cv185, CvHero, CvSerial, CvMirSequel, CvMirNewUi205 }
}
