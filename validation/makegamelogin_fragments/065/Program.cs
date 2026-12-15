using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var tempDir = Path.Combine(Path.GetTempPath(), "mgl-fragment-065-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempDir);
try
{
    string filePath = Path.Combine(tempDir, "client patch.bin");
    await File.WriteAllBytesAsync(filePath, "abc"u8.ToArray());

    var cancelDialog = new FakeDialog { Accept = false, Path = filePath };
    var cancelHost = new FakeHost(cancelDialog) { FileMd5Text = "old-md5", FileNameText = "old-name" };
    Check(!TFrmMain_btnUpgradeOpenClick.Handle(cancelHost), "cancel returns false");
    Check(cancelDialog.Filter == "*.*|*.*" && cancelDialog.ExecuteCalls == 1, "filter set before execute");
    Check(cancelHost.FileMd5Text == "old-md5" && cancelHost.FileNameText == "old-name" && cancelHost.PostProcessCalls == 0,
        "cancel leaves both fields and selection untouched");

    var acceptedDialog = new FakeDialog { Accept = true, Path = filePath };
    var host = new FakeHost(acceptedDialog) { FileMd5Text = "prior", FileNameText = "prior name" };
    Check(TFrmMain_btnUpgradeOpenClick.Handle(host), "accepted path returns true");
    Check(host.FileMd5Text == "900150983cd24fb0d6963f7d28e17f72", "file md5 is lowercase hex");
    Check(host.FileNameText == "client patch.bin", "selected path is reduced to filename");
    Check(host.PostProcessCalls == 1 && host.PostProcessSawMd5 == host.FileMd5Text && host.PostProcessSawFileName == host.FileNameText,
        "edit post-process runs after both text assignments");

    var missingDialog = new FakeDialog { Accept = true, Path = Path.Combine(tempDir, "missing.bin") };
    var failureHost = new FakeHost(missingDialog) { FileMd5Text = "keep-md5", FileNameText = "keep-name" };
    bool threw = false;
    try { TFrmMain_btnUpgradeOpenClick.Handle(failureHost); }
    catch (FileNotFoundException) { threw = true; }
    Check(threw, "file open failure is propagated");
    Check(failureHost.FileMd5Text == "keep-md5" && failureHost.FileNameText == "keep-name" && failureHost.PostProcessCalls == 0,
        "digest failure precedes all field mutations");

    Check(TFrmMain_btnUpgradeOpenClick.ExtractWindowsFileName(@"C:\data\patch.dat") == "patch.dat", "backslash ExtractFileName");
    Check(TFrmMain_btnUpgradeOpenClick.ExtractWindowsFileName("C:/data/patch.dat") == "patch.dat", "slash ExtractFileName");
    Check(TFrmMain_btnUpgradeOpenClick.ExtractWindowsFileName("C:patch.dat") == "patch.dat", "drive-relative ExtractFileName treats colon as a delimiter");
    Check(TFrmMain_btnUpgradeOpenClick.ExtractWindowsFileName("plain.dat") == "plain.dat", "bare filename");

    Console.WriteLine("MGL fragment 065 behavior checks passed.");
}
finally
{
    Directory.Delete(tempDir, recursive: true);
}

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

sealed class FakeDialog : IUpgradeOpenFileDialog
{
    public string Filter { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public bool Accept { get; set; }
    public int ExecuteCalls { get; private set; }
    public string FileName => Path;
    public bool Execute() { ExecuteCalls++; return Accept; }
}

sealed class FakeHost(IUpgradeOpenFileDialog dialog) : IUpgradeOpenClickHost
{
    public IUpgradeOpenFileDialog OpenDialog { get; } = dialog;
    public string FileMd5Text { get; set; } = string.Empty;
    public string FileNameText { get; set; } = string.Empty;
    public int PostProcessCalls { get; private set; }
    public string PostProcessSawMd5 { get; private set; } = string.Empty;
    public string PostProcessSawFileName { get; private set; } = string.Empty;
    public void PostProcessMd5Edit()
    {
        PostProcessCalls++;
        PostProcessSawMd5 = FileMd5Text;
        PostProcessSawFileName = FileNameText;
    }
}
