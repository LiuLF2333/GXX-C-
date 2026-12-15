using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var journal = new List<string>();
var host = new FakeHost(journal, "C:\\Game\\MakeGameLogin.exe");
host.Streams[0] = new FakeStream("s0", 12, journal, host.RecordSave);
host.Streams[1] = new FakeStream("s1", 0, journal, host.RecordSave);
host.Streams[2] = null;
host.Streams[3] = new FakeStream("s3", 8, journal, host.RecordSave);
host.Streams[4] = new FakeStream("s4", -2, journal, host.RecordSave);
host.Streams[5] = new FakeStream("s5", 1, journal, host.RecordSave);

TfrmGUI_btnSaveGuiToFileClick.Execute(host);

Check(host.StreamRequests.SequenceEqual(Enumerable.Range(0, 6)), "the six stream slots are requested in source order");
Check(host.ExecutablePathReads == 6, "the executable directory is resolved for each SaveUiFile call");
Check(host.Saved.SequenceEqual(new[]
{
    ("s0", "C:\\Game\\NewUI\\Mir.ui"),
    ("s3", "C:\\Game\\NewUI\\Mir205.ui"),
    ("s5", "C:\\Game\\NewUI\\StateWin205.ui")
}), "only nonempty streams are saved to the six documented paths");
Check(host.CreatedDirectories.SequenceEqual(new[] { "C:\\Game\\NewUI\\" }),
    "the parent directory is created once when absent");
Check(((FakeStream)host.Streams[0]!).PositionValue == 0 && ((FakeStream)host.Streams[3]!).PositionValue == 0 && ((FakeStream)host.Streams[5]!).PositionValue == 0,
    "each saved stream is rewound before saving");

var failureJournal = new List<string>();
var failingHost = new FakeHost(failureJournal, "D:\\Launcher\\Login.exe")
{
    ThrowOnDirectoryCreation = true
};
for (int i = 0; i < 6; i++) failingHost.Streams[i] = new FakeStream($"f{i}", 2, failureJournal, failingHost.RecordSave);
try
{
    TfrmGUI_btnSaveGuiToFileClick.Execute(failingHost);
    throw new InvalidOperationException("directory failure should propagate");
}
catch (IOException ex) when (ex.Message == "create failed")
{
    Check(failingHost.StreamRequests.SequenceEqual(new[] { 0 }), "failure stops before requesting the next stream");
    Check(failingHost.Saved.Count == 0, "directory failure prevents stream save");
    Check(failureJournal.SequenceEqual(new[]
    {
        "exe", "stream:0", "directory:D:\\Launcher\\NewUI\\", "create:D:\\Launcher\\NewUI\\"
    }), "directory failure call order and exception are preserved");
}

var saveFailureJournal = new List<string>();
var saveFailingHost = new FakeHost(saveFailureJournal, "E:\\Client\\Login.exe")
{
    ThrowOnSaveName = "fail1"
};
saveFailingHost.ExistingDirectories.Add("E:\\Client\\NewUI\\");
for (int i = 0; i < 6; i++)
    saveFailingHost.Streams[i] = new FakeStream(i == 1 ? "fail1" : $"ok{i}", 1, saveFailureJournal, saveFailingHost.RecordSave);
try
{
    TfrmGUI_btnSaveGuiToFileClick.Execute(saveFailingHost);
    throw new InvalidOperationException("stream save failure should propagate");
}
catch (IOException ex) when (ex.Message == "save failed")
{
    Check(saveFailingHost.StreamRequests.SequenceEqual(new[] { 0, 1 }), "save failure stops before the next slot");
    Check(saveFailingHost.Saved.SequenceEqual(new[] { ("ok0", "E:\\Client\\NewUI\\Mir.ui") }),
        "earlier saved file remains when a later stream save fails");
    Check(saveFailureJournal.Take(8).SequenceEqual(new[]
    {
        "exe", "stream:0", "directory:E:\\Client\\NewUI\\", "ok0.position:0",
        "ok0.save:E:\\Client\\NewUI\\Mir.ui", "exe", "stream:1", "directory:E:\\Client\\NewUI\\"
    }), "file save and subsequent failure ordering");
}

Check(TfrmGUI_btnSaveGuiToFileClick.UiName(-1, 0) == string.Empty &&
      TfrmGUI_btnSaveGuiToFileClick.UiName(3, 1) == string.Empty &&
      TfrmGUI_btnSaveGuiToFileClick.UiName(2, 9) == "StateWin205",
    "name mapping returns empty for invalid indices and treats any nonzero version as 205");

Console.WriteLine("MakeGameLogin fragment 023 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost(List<string> journal, string executablePath) : ITfrmGuiSaveUiFilesHost
{
    public Dictionary<int, IGuiDocumentSaveStream?> Streams { get; } = new();
    public List<int> StreamRequests { get; } = new();
    public List<(string Name, string Path)> Saved { get; } = new();
    public List<string> CreatedDirectories { get; } = new();
    public HashSet<string> ExistingDirectories { get; } = new(StringComparer.Ordinal);
    public int ExecutablePathReads { get; private set; }
    public bool ThrowOnDirectoryCreation { get; init; }
    public string? ThrowOnSaveName { get; init; }

    public string ApplicationExecutablePath
    {
        get
        {
            ExecutablePathReads++;
            journal.Add("exe");
            return executablePath;
        }
    }

    public IGuiDocumentSaveStream? GetUiStream(int streamSlot)
    {
        journal.Add($"stream:{streamSlot}");
        StreamRequests.Add(streamSlot);
        return Streams.GetValueOrDefault(streamSlot);
    }

    public bool DirectoryExists(string directoryPath)
    {
        journal.Add($"directory:{directoryPath}");
        return ExistingDirectories.Contains(directoryPath);
    }

    public void CreateDirectories(string directoryPath)
    {
        journal.Add($"create:{directoryPath}");
        if (ThrowOnDirectoryCreation) throw new IOException("create failed");
        CreatedDirectories.Add(directoryPath);
        ExistingDirectories.Add(directoryPath);
    }

    public void RecordSave(string name, string path)
    {
        if (name == ThrowOnSaveName) throw new IOException("save failed");
        Saved.Add((name, path));
    }
}

sealed class FakeStream(string name, long size, List<string> journal, Action<string, string> recordSave) : IGuiDocumentSaveStream
{
    public long Size => size;
    public long PositionValue { get; private set; } = 17;

    public long Position
    {
        set
        {
            PositionValue = value;
            journal.Add($"{name}.position:{value}");
        }
    }

    public void SaveToFile(string fileName)
    {
        journal.Add($"{name}.save:{fileName}");
        recordSave(name, fileName);
    }
}
