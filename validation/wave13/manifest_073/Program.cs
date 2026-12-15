using System.Text.Json;
using GameOfGeeM2.CSharp.MircroServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

CheckManifestAndCandidates();
CheckBaseConfig();
CheckFileListRules();
CheckMainFormAttribution();

Console.WriteLine("Wave13 manifest 073 checks passed.");

static void CheckManifestAndCandidates()
{
    using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "073");

    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["MircroServer\\DelphiSource\\uFrmAddProtectFileIndex.ports.pas"] = [],
        ["MircroServer\\DelphiSource\\uFrmBaseConfig.pas"] = ["CSharpPort\\staged\\MicroServer\\uFrmBaseConfig.cs"],
        ["MircroServer\\DelphiSource\\uFrmFileList.pas"] = ["CSharpPort\\staged\\MircroServer\\uFrmFileList.cs"],
        ["MircroServer\\DelphiSource\\uFrmFileList.ports.pas"] = [],
        ["MircroServer\\DelphiSource\\uFrmMain.pas"] = ["CSharpPort\\staged\\DBServer\\uFrmMain.cs"]
    };

    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 073 contains exactly five assigned Pascal sources");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(item => item.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string[]? expectedCandidates) && candidates.SequenceEqual(expectedCandidates),
            $"task 073 has the exact candidate mapping for {source}");
        Check(File.Exists(Path.Combine(GameRoot(), source.Replace('\\', Path.DirectorySeparatorChar))),
            $"assigned Delphi source is present for {source}");
        foreach (string candidate in candidates)
        {
            string candidatePath = Path.Combine(GameRoot(), candidate.Replace('\\', Path.DirectorySeparatorChar));
            Check(File.Exists(candidatePath), $"staged candidate exists for {source}: {candidate}");
        }
    }
}

static void CheckBaseConfig()
{
    string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmBaseConfig.dfm"));
    string candidate = File.ReadAllText(Path.Combine(GameRoot(), "CSharpPort", "staged", "MicroServer", "uFrmBaseConfig.cs"));
    Check(dfm.Contains("ClientHeight = 293", StringComparison.Ordinal) &&
          dfm.Contains("ClientWidth = 487", StringComparison.Ordinal),
        "base-config DFM fixes the client dimensions");
    Check(!dfm.Contains("  object ", StringComparison.Ordinal), "base-config DFM has no child controls");
    Check(candidate.Contains("ClientSize = new Size(487, 293)", StringComparison.Ordinal) &&
          !candidate.Contains("Controls.Add", StringComparison.Ordinal),
        "base-config candidate preserves the empty form and dimensions");
}

static void CheckFileListRules()
{
    SharedResourceFile[] files =
    [
        new("Data\\one.wzl", 1),
        new("Audio/two.wav", 2),
        new("Maps\\three.map", 3),
        new("Other/four.bin", 4),
        new("Omitted/five", 0)
    ];

    Check(FileListRules.KindForCode(0) is null &&
          FileListRules.KindForCode(1) == SharedResourceKind.Wzl &&
          FileListRules.KindForCode(2) == SharedResourceKind.Wav &&
          FileListRules.KindForCode(3) == SharedResourceKind.Map &&
          FileListRules.KindForCode(4) == SharedResourceKind.Other,
        "Delphi category-byte dispatch preserves omitted, Wzl, Wav, Map, and fallback categories");
    IReadOnlyList<FileListRow> mapRows = FileListRules.BuildRows(files, SharedResourceKind.Map);
    Check(mapRows.Count == 1 && mapRows[0] == new FileListRow(1, "Maps\\three.map", 2),
        "category rows retain source order, one-based display ordinal, and source index");

    Check(FileListRules.GenericFilterTarget(0) == SharedResourceKind.Wzl &&
          FileListRules.GenericFilterTarget(1) == SharedResourceKind.Map &&
          FileListRules.GenericFilterTarget(2) == SharedResourceKind.Wav &&
          FileListRules.GenericFilterTarget(3) == SharedResourceKind.Other &&
          FileListRules.GenericFilterTarget(4) is null,
        "generic filters retain the Delphi Tag switch, including the DFM's unmatched Other tag");
    Check(FileListRules.FilterRows(files, SharedResourceKind.Wzl, "ONE.WZL", fileNameOnly: true).Count == 1 &&
          FileListRules.FilterRows(files, SharedResourceKind.Wzl, "data\\one", fileNameOnly: false).Count == 1 &&
          FileListRules.FilterRows(files, SharedResourceKind.Wzl, "data\\one", fileNameOnly: true).Count == 0,
        "resource filter is case-insensitive and honors filename-only mode");
    Check(FileListRules.MatchesPakFilter(new PakPasswordRow("Pack\\Hero.PAK", "", "", false), "HERO", true) &&
          !FileListRules.MatchesPakFilter(new PakPasswordRow("Pack\\Hero.PAK", "", "", false), "Pack", true) &&
          FileListRules.MatchesPakIncrementalSearch("Pack\\Hero.PAK", "her") &&
          !FileListRules.MatchesPakIncrementalSearch("Pack\\Hero.PAK", "pak"),
        "Pak filtering uses the requested path mode and incremental search matches basename without extension");

    string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmFileList.pas"));
    string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmFileList.dfm"));
    Check(source.Contains("Tree.AddChild(nil, Pointer(I))", StringComparison.Ordinal) &&
          source.Contains("vstPak.NodeDataSize := 32", StringComparison.Ordinal),
        "Delphi form creates category nodes from shared-list indices and configures the Pak node payload");
    Check(dfm.Contains("edtMapFilter", StringComparison.Ordinal) && dfm.Contains("Tag = 2", StringComparison.Ordinal) &&
          dfm.Contains("edtOtherFilter", StringComparison.Ordinal) && dfm.Contains("Tag = 4", StringComparison.Ordinal),
        "DFM evidence for the preserved generic filter tag behavior is present");
}

static void CheckMainFormAttribution()
{
    string assignedSource = File.ReadAllText(Path.Combine(GameRoot(), "MircroServer", "DelphiSource", "uFrmMain.pas"));
    string candidate = File.ReadAllText(Path.Combine(GameRoot(), "CSharpPort", "staged", "DBServer", "uFrmMain.cs"));
    string candidateSource = File.ReadAllText(Path.Combine(GameRoot(), "DBServer", "uFrmMain.pas"));
    Check(assignedSource.Contains("procedure TFrmMain.btnSettingOKClick", StringComparison.Ordinal) &&
          assignedSource.Contains("procedure TFrmMain.miViewFileListClick", StringComparison.Ordinal),
        "assigned MicroServer main form contains its updater settings and file-list handlers");
    Check(candidate.StartsWith("// C# port of GameOfGeeM2/DBServer/uFrmMain.pas.", StringComparison.Ordinal) &&
          candidateSource.Contains("procedure TFrmMain.StartService", StringComparison.Ordinal),
        "mapped main-form candidate is attributed to the separate DBServer Delphi unit");
}

static string GameRoot() => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
    "..", "..", "..", "..", "..", "..", ".."));
