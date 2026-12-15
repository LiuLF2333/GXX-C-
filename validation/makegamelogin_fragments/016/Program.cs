using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var trace = new List<string>();
var ui = new FakeUi(trace, version: 1);
var ini = new FakeIniService(trace);
var files = new FakeFiles(trace) { FileContent = [0x10, 0x20, 0x30] };
var designer = new FakeDesigner(trace);

TfrmGUI_btnComboGuiEditClick.Execute(ui, ini, files, designer);
Check(trace.Take(13).SequenceEqual(ExpectedIniPrefix()), "INI is fully written before version selection");
Check(trace[13] == "ini:dispose" && trace[14] == "ui:version", "INI writer is freed before reading version");
Check(trace[15] == "ui:stream:5" && trace[16] == "file:exists:C:\\App\\NewUI\\StateWin205.ui", "205 state-win stream and path mapping");
Check(trace[17] == "file:open:C:\\App\\NewUI\\StateWin205.ui" && trace[18] == "file:source-dispose", "existing file source is opened and disposed");
Check(trace[^1] == "designer:StateWin205:5:pos=0", "designer receives stream at position zero and interface kind 5");
Check(ui.Streams[5].ToArray().SequenceEqual(files.FileContent), "file bytes copied into shared document stream");
Check(ini.FileName == @"C:\App\GUI_Config.ini", "INI path is app-directory string concatenation");
Check(ini.Writes.Count == 12, "all 12 string entries persisted");
Check(ini.Writes[0] == ("Setup", "ImageLibrary", @"D:\Images"), "ImageLibrary first");
Check(ini.Writes[1] == ("Setup", "ResourcesDir", @"Data\"), "ResourcesDir second");
Check(ini.Writes[2] == ("NewUI1_PAK", "FileName", "NewUI1.PAK") &&
      ini.Writes[3] == ("NewUI1_PAK", "Password", "PW1") &&
      ini.Writes[^2] == ("NewUI5_PAK", "FileName", "NewUI5.PAK") &&
      ini.Writes[^1] == ("NewUI5_PAK", "Password", "PW5"), "five UI PAK groups use one-based order");

var oldTrace = new List<string>();
var oldUi = new FakeUi(oldTrace, version: 0);
oldUi.Streams[2].Write([0xAA, 0xBB]);
oldUi.Streams[2].Position = 2;
var oldIni = new FakeIniService(oldTrace);
var oldFiles = new FakeFiles(oldTrace);
var oldDesigner = new FakeDesigner(oldTrace);
TfrmGUI_btnComboGuiEditClick.Execute(oldUi, oldIni, oldFiles, oldDesigner);
Check(oldTrace.Contains("designer:StateWin:2:pos=0"), "non-205 selection opens classic StateWin");
Check(!oldTrace.Any(value => value.StartsWith("file:", StringComparison.Ordinal)), "nonempty cached stream skips file/resource lookup");
Check(oldUi.Streams[2].ToArray().SequenceEqual(new byte[] { 0xAA, 0xBB }), "cached document content preserved");

var fallbackTrace = new List<string>();
var fallbackUi = new FakeUi(fallbackTrace, version: -1);
var fallbackIni = new FakeIniService(fallbackTrace);
var fallbackFiles = new FakeFiles(fallbackTrace) { ThrowOnResource = true };
var fallbackDesigner = new FakeDesigner(fallbackTrace);
TfrmGUI_btnComboGuiEditClick.Execute(fallbackUi, fallbackIni, fallbackFiles, fallbackDesigner);
Check(fallbackTrace.Contains("file:resource:StateWin:GUI") && fallbackTrace[^1] == "designer:StateWin:2:pos=0",
    "missing GUI resource is swallowed and empty stream is still sent to designer");
Check(fallbackUi.Streams[2].Length == 0, "missing resource leaves document stream empty");

var failureTrace = new List<string>();
var failureUi = new FakeUi(failureTrace, version: 1) { FailVersionRead = true };
var failureIni = new FakeIniService(failureTrace);
var failureDesigner = new FakeDesigner(failureTrace);
Throws<InvalidOperationException>(() => TfrmGUI_btnComboGuiEditClick.Execute(
    failureUi, failureIni, new FakeFiles(failureTrace), failureDesigner));
Check(failureTrace.Last() == "ui:version" && !failureTrace.Any(value => value.StartsWith("designer:", StringComparison.Ordinal)),
    "version-read failure occurs after INI persistence and before designer call");
Check(failureIni.Disposed, "INI writer is disposed even if post-save version read fails");

Console.WriteLine("TfrmGUI.btnComboGuiEditClick behavior checks passed");

static IEnumerable<string> ExpectedIniPrefix()
{
    yield return "ini:create:C:\\App\\GUI_Config.ini";
    yield return "ini:write:Setup:ImageLibrary=D:\\Images";
    yield return "ini:write:Setup:ResourcesDir=Data\\";
    for (int i = 1; i <= 5; i++)
    {
        yield return $"ini:write:NewUI{i}_PAK:FileName=NewUI{i}.PAK";
        yield return $"ini:write:NewUI{i}_PAK:Password=PW{i}";
    }
}

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + label);
}

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}

sealed class FakeUi : IComboGuiEditUiAdapter
{
    private readonly List<string> _trace;
    private readonly int _version;
    public FakeUi(List<string> trace, int version)
    {
        _trace = trace;
        _version = version;
        Streams = Enumerable.Range(0, 6).Select(_ => new MemoryStream()).ToArray();
    }
    public string AppDirectory => @"C:\App\";
    public string ExecutableDirectory => @"C:\App\";
    public string ImageLibraryDirectory => @"D:\Images";
    public string ResourcesDirectory => @"Data\";
    public IReadOnlyList<GuiEditPakValues> UiPakValues { get; } = Enumerable.Range(1, 5)
        .Select(i => new GuiEditPakValues($"NewUI{i}.PAK", $"PW{i}")).ToArray();
    public MemoryStream[] Streams { get; }
    public bool FailVersionRead { get; set; }
    public int ReadClientVersionItemIndex()
    {
        _trace.Add("ui:version");
        if (FailVersionRead) throw new InvalidOperationException("version unavailable");
        return _version;
    }
    public Stream? GetUiDocumentStream(int slot) { _trace.Add($"ui:stream:{slot}"); return Streams[slot]; }
}

sealed class FakeIniService(List<string> trace) : IComboGuiEditIniService
{
    public string? FileName { get; private set; }
    public List<(string Section, string Key, string Value)> Writes { get; } = new();
    public bool Disposed { get; private set; }
    public IComboGuiEditIniFile Create(string fileName)
    {
        FileName = fileName;
        trace.Add("ini:create:" + fileName);
        return new Writer(this, trace);
    }
    private sealed class Writer(FakeIniService owner, List<string> trace) : IComboGuiEditIniFile
    {
        public void WriteString(string section, string key, string value)
        {
            owner.Writes.Add((section, key, value));
            trace.Add($"ini:write:{section}:{key}={value}");
        }
        public void Dispose() { owner.Disposed = true; trace.Add("ini:dispose"); }
    }
}

sealed class FakeFiles(List<string> trace) : IComboGuiEditDocumentFiles
{
    public byte[] FileContent { get; set; } = [];
    public bool ThrowOnResource { get; set; }
    public bool FileExists(string path) { trace.Add("file:exists:" + path); return FileContent.Length != 0; }
    public Stream OpenRead(string path)
    {
        trace.Add("file:open:" + path);
        return new TracedStream(FileContent, () => trace.Add("file:source-dispose"));
    }
    public Stream OpenResource(string name, string resourceType)
    {
        trace.Add($"file:resource:{name}:{resourceType}");
        if (ThrowOnResource) throw new FileNotFoundException("GUI resource missing");
        return new MemoryStream();
    }
}

sealed class TracedStream(byte[] data, Action onDispose) : MemoryStream(data, writable: false)
{
    protected override void Dispose(bool disposing)
    {
        if (disposing) onDispose();
        base.Dispose(disposing);
    }
}

sealed class FakeDesigner(List<string> trace) : IComboGuiEditDesigner
{
    public void ShowUiDocument(string documentName, int interfaceKind, Stream document) =>
        trace.Add($"designer:{documentName}:{interfaceKind}:pos={document.Position}");
}
