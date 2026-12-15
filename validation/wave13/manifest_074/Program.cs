using System.Reflection;
using System.Text.Json;
using GameOfGeeM2.CSharp.MircroServer;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CheckManifestAndSourceContracts();
        CheckDirectoryPickerRejectsMissingDirectory();
        Console.WriteLine("Wave13 manifest 074 checks passed.");
    }

    private static void CheckManifestAndSourceContracts()
    {
        string root = AppContext.BaseDirectory;
        using JsonDocument assignments = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(root, "audit-assignments.json")));
        JsonElement task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() == "074");

        var expected = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [@"MircroServer\DelphiSource\uFrmMain.ports.pas"] = null,
            [@"MircroServer\DelphiSource\uFrmSafeFilter.pas"] =
                @"CSharpPort\staged\RunGate-NewIOCP2\uFrmSafeFilter.cs",
            [@"MircroServer\DelphiSource\uFrmSafeFilter.ports.pas"] = null,
            [@"MircroServer\DelphiSource\uFrmSetMirClientPath.pas"] =
                @"CSharpPort\staged\MircroServer\DelphiSource\uFrmSetMirClientPath.cs",
            [@"MircroServer\DelphiSource\uFrmSetMirClientPath.ports.pas"] = null
        };

        JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
        Check(files.Length == expected.Count, "task 074 has the five assigned Delphi units");
        foreach (JsonElement file in files)
        {
            string source = file.GetProperty("source").GetString()!;
            JsonElement[] candidates = file.GetProperty("stagedCandidates").EnumerateArray().ToArray();
            Check(expected.TryGetValue(source, out string? candidate), $"manifest includes {source}");
            Check(candidates.Length == (candidate is null ? 0 : 1),
                $"candidate count matches task 074 for {source}");
            Check(candidate is null || candidates[0].GetString() == candidate,
                $"candidate path matches task 074 for {source}");
            Check(File.Exists(Path.Combine(root, Path.GetFileName(source))),
                $"source file is staged for {source}");
        }

        string pathSource = File.ReadAllText(Path.Combine(root, "uFrmSetMirClientPath.pas"));
        string safeFilterSource = File.ReadAllText(Path.Combine(root, "uFrmSafeFilter.pas"));
        Check(pathSource.Contains("Method_749340('指定游戏客户端路径', nil, SelectedDir, $0C, Self)", StringComparison.Ordinal) &&
              pathSource.Contains("DirectoryExists(Dir, True)", StringComparison.Ordinal),
            "Delphi browse wrapper requires an existing directory and preserves option mask 0x0C");
        Check(safeFilterSource.Contains("procedure TFrmSafeFilter.btnOKClick(Sender: TObject);", StringComparison.Ordinal) &&
              safeFilterSource.Contains("Ini.WriteInteger('Safe', 'IPMaxContext'", StringComparison.Ordinal),
            "assigned SafeFilter unit carries the settings save handler");
    }

    private static void CheckDirectoryPickerRejectsMissingDirectory()
    {
        using var host = new FakeDialogHost();
        using var form = new FrmSetMirClientPath(host) { ClientPath = "unchanged" };
        MethodInfo handler = typeof(FrmSetMirClientPath).GetMethod("btnBrowserClick",
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("FAILED: browse handler was not found");

        host.SelectedDirectory = Path.Combine(Path.GetTempPath(), "manifest-074-missing", Guid.NewGuid().ToString("N"));
        handler.Invoke(form, [null, EventArgs.Empty]);
        Check(form.ClientPath == "unchanged", "accepted picker result for a missing directory is ignored");

        host.SelectedDirectory = Path.GetTempPath();
        handler.Invoke(form, [null, EventArgs.Empty]);
        Check(form.ClientPath == Path.GetTempPath(), "existing directory returned by the picker updates the edit");
        Check(host.Captions.SequenceEqual(["指定游戏客户端路径", "指定游戏客户端路径"]) &&
              host.InitialDirectories.SequenceEqual([string.Empty, string.Empty]) &&
              host.OptionMasks.SequenceEqual([FrmSetMirClientPath.BrowseDialogOptions,
                  FrmSetMirClientPath.BrowseDialogOptions]),
            "browse calls preserve the Delphi caption, empty root, and 0x0C options");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private sealed class FakeDialogHost : IMirClientPathDialogHost, IDisposable
    {
        public string SelectedDirectory { get; set; } = string.Empty;
        public List<string> Captions { get; } = [];
        public List<string> InitialDirectories { get; } = [];
        public List<int> OptionMasks { get; } = [];

        public bool SelectDirectory(IWin32Window? owner, string caption, string initialDirectory,
            int legacyOptions, out string selectedDirectory)
        {
            Captions.Add(caption);
            InitialDirectories.Add(initialDirectory);
            OptionMasks.Add(legacyOptions);
            selectedDirectory = SelectedDirectory;
            return true;
        }

        public void ShowValidationError(IWin32Window? owner, string message, string caption, int legacyFlags) { }

        public void Dispose() { }
    }
}
