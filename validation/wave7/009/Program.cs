using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var pak = new object();
var host = new PageHost(pak, pak);
Wave7_009_FileListPageChange.Handle(host);
Check(host.Events.SequenceEqual(new[] { "active", "pak", "save:True", "active", "pak", "load:True" }),
    "Pak page shows both buttons, reading each page reference for each setter in source order");

var nonPak = new PageHost(new object(), pak);
Wave7_009_FileListPageChange.Handle(nonPak);
Check(nonPak.Events.SequenceEqual(new[] { "active", "pak", "save:False", "active", "pak", "load:False" }),
    "non-Pak page hides both buttons");

// Reference equality must match Delphi pointer comparison, even if the page objects compare equal by value.
var firstEqual = new EqualPage(7);
var secondEqual = new EqualPage(7);
var equalButDistinct = new PageHost(firstEqual, secondEqual);
Wave7_009_FileListPageChange.Handle(equalButDistinct);
Check(equalButDistinct.SaveVisible == false && equalButDistinct.LoadVisible == false,
    "distinct page objects that compare equal are still different VCL pages");

// The two source expressions are evaluated separately, so a page change after the first setter affects the second.
PageHost? changingPage = null;
changingPage = new PageHost(pak, pak) { AfterSave = () => changingPage!.Active = new object() };
Wave7_009_FileListPageChange.Handle(changingPage);
Check(changingPage.SaveVisible && !changingPage.LoadVisible,
    "the active page is read again for the second button assignment");
Check(changingPage.Events.SequenceEqual(new[] { "active", "pak", "save:True", "active", "pak", "load:False" }),
    "page reads and assignments remain interleaved in source order");

var saveFailure = new PageHost(pak, pak) { SaveException = new InvalidOperationException("save") };
bool saveFailurePropagated = false;
try { Wave7_009_FileListPageChange.Handle(saveFailure); }
catch (InvalidOperationException ex) when (ex.Message == "save") { saveFailurePropagated = true; }
Check(saveFailurePropagated && saveFailure.Events.SequenceEqual(new[] { "active", "pak", "save:True" }),
    "a save-button setter failure propagates and prevents later source operations");

var loadFailure = new PageHost(pak, pak) { LoadException = new InvalidOperationException("load") };
bool loadFailurePropagated = false;
try { Wave7_009_FileListPageChange.Handle(loadFailure); }
catch (InvalidOperationException ex) when (ex.Message == "load") { loadFailurePropagated = true; }
Check(loadFailurePropagated && loadFailure.Events.SequenceEqual(new[] { "active", "pak", "save:True", "active", "pak", "load:True" }),
    "load-button setter failure propagates after the save assignment");

Console.WriteLine("Wave7_009 page-change checks passed.");

sealed class EqualPage(int value)
{
    public override bool Equals(object? obj) => obj is EqualPage other && other.Value == value;
    public override int GetHashCode() => value;
    public int Value => value;
}

sealed class PageHost(object? active, object? pak) : IWave7FileListPageChangeHost
{
    public object? Active { get; set; } = active;
    private readonly object? _pak = pak;
    public Action? AfterSave { get; init; }
    public Exception? SaveException { get; init; }
    public Exception? LoadException { get; init; }
    public bool SaveVisible { get; private set; }
    public bool LoadVisible { get; private set; }
    public List<string> Events { get; } = [];

    public object? GetActivePage() { Events.Add("active"); return Active; }
    public object? GetPakPage() { Events.Add("pak"); return _pak; }
    public void SetSaveButtonVisible(bool visible)
    {
        Events.Add($"save:{visible}");
        if (SaveException is not null) throw SaveException;
        SaveVisible = visible;
        AfterSave?.Invoke();
    }
    public void SetLoadPasswordButtonVisible(bool visible)
    {
        Events.Add($"load:{visible}");
        if (LoadException is not null) throw LoadException;
        LoadVisible = visible;
    }
}
