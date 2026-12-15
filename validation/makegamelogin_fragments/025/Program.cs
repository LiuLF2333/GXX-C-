using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Empty designer state + existing JSY.ini: save, query state, check the exact
// ExtractFilePath + literal path, open, then refresh.
var existing = new FakeHost(0, true, @"C:\Launcher\MakeGameLogin.exe");
TfrmGUI_Button1Click.Execute(existing);
Check(existing.Calls.SequenceEqual(new[]
{
    "save", "state", @"exists:C:\Launcher\NewUI\JSY.ini",
    @"open:C:\Launcher\NewUI\JSY.ini", "refresh"
}), "zero-state existing-file order and path");

// Nonzero state skips both path check and open, but still refreshes.
var active = new FakeHost(0x1234, true, @"D:\App\Login.exe");
TfrmGUI_Button1Click.Execute(active);
Check(active.Calls.SequenceEqual(new[] { "save", "state", "refresh" }),
    "nonzero designer state skips open and refreshes");

// Missing file skips only the open; refresh still occurs after FileExists returns false.
var missing = new FakeHost(0, false, @"E:\Gxx\App.exe");
TfrmGUI_Button1Click.Execute(missing);
Check(missing.Calls.SequenceEqual(new[]
{
    "save", "state", @"exists:E:\Gxx\NewUI\JSY.ini", "refresh"
}), "missing designer file still refreshes");

// A failure propagates unchanged and stops later calls. In particular, refresh
// is not in a finally block around FileExists or DesignerOpenFile.
var openFailure = new FakeHost(0, true, @"C:\App.exe") { ThrowOn = "open" };
Exception? propagated = null;
try { TfrmGUI_Button1Click.Execute(openFailure); }
catch (Exception ex) { propagated = ex; }
Check(propagated is TestFailure && propagated.Message == "open failed", "open exception propagated");
Check(openFailure.Calls.SequenceEqual(new[]
{
    "save", "state", @"exists:C:\NewUI\JSY.ini", @"open:C:\NewUI\JSY.ini"
}), "open failure stops before refresh");

var saveFailure = new FakeHost(0, true, @"C:\App.exe") { ThrowOn = "save" };
propagated = null;
try { TfrmGUI_Button1Click.Execute(saveFailure); }
catch (Exception ex) { propagated = ex; }
Check(propagated is TestFailure && saveFailure.Calls.SequenceEqual(new[] { "save" }),
    "save failure stops before state query");

Check(TfrmGUI_Button1Click.ExtractFilePath("MakeGameLogin.exe") == string.Empty,
    "bare executable path has empty directory prefix");
Check(TfrmGUI_Button1Click.ExtractFilePath(@"C:\one/two\Login.exe") == @"C:\one/two\",
    "ExtractFilePath uses the last path separator");

Console.WriteLine("TfrmGUI.Button1Click ordering, path, branch and exception checks passed.");

sealed class FakeHost(ulong state, bool fileExists, string executablePath) : ITfrmGUIButton1ClickHost
{
    public List<string> Calls { get; } = new();
    public string? ThrowOn { get; init; }
    public ulong DesignerState
    {
        get
        {
            Calls.Add("state");
            ThrowIf("state");
            return state;
        }
    }
    public string ExecutablePath => executablePath;

    public void SaveGuiConfig()
    {
        Calls.Add("save");
        ThrowIf("save");
    }

    public bool FileExists(string path)
    {
        Calls.Add("exists:" + path);
        ThrowIf("exists");
        return fileExists;
    }

    public void DesignerOpenFile(string path)
    {
        Calls.Add("open:" + path);
        ThrowIf("open");
    }

    public void DesignerRefresh()
    {
        Calls.Add("refresh");
        ThrowIf("refresh");
    }

    private void ThrowIf(string point)
    {
        if (ThrowOn == point) throw new TestFailure(point + " failed");
    }
}

sealed class TestFailure(string message) : Exception(message);
