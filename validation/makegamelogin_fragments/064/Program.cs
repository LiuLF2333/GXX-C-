using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected [{expected}], got [{actual}]");
}

// No selected item and null row payload exit before any follow-up side effects.
var noSelection = new FakeHost { SelectedUpgradeItem = null, Records = [new UpgradeDeleteInfo()] };
TFrmMainUpgradeDeleteHandler.BtnUpgradeDelClick(noSelection);
Equal(0, noSelection.Trace.Count, "nil selection is a no-op");
var noRecord = new FakeHost { SelectedUpgradeItem = new UpgradeDeleteListItem(null), Records = [new UpgradeDeleteInfo()] };
TFrmMainUpgradeDeleteHandler.BtnUpgradeDelClick(noRecord);
Equal(0, noRecord.Trace.Count, "nil bound record is a no-op");

// If the list is nil/empty or does not contain the selected pointer, the handler still rebuilds,
// disables the button, and marks resources changed in that order.
var missing = new FakeHost { SelectedUpgradeItem = new UpgradeDeleteListItem(new UpgradeDeleteInfo()), Records = [] };
TFrmMainUpgradeDeleteHandler.BtnUpgradeDelClick(missing);
Equal("rebuild,button:false,resources:true", string.Join(',', missing.Trace), "missing entry side-effect order");

// Reverse search deletes only the last matching pointer, with dispose before delete, then rebuild,
// button disable, and dirty flag. The earlier duplicate reference remains, matching Delphi.
var firstDuplicate = new UpgradeDeleteInfo { FileName = "same" };
var middle = new UpgradeDeleteInfo { FileName = "middle" };
var lastDuplicate = firstDuplicate;
var matches = new FakeHost
{
    SelectedUpgradeItem = new UpgradeDeleteListItem(firstDuplicate),
    Records = [firstDuplicate, middle, lastDuplicate]
};
TFrmMainUpgradeDeleteHandler.BtnUpgradeDelClick(matches);
Equal("dispose:2,delete:2,rebuild,button:false,resources:true", string.Join(',', matches.Trace), "reverse-match operation order");
Equal(2, matches.Records.Count, "only one matching list element deleted");
Check(ReferenceEquals(firstDuplicate, matches.Records[0]), "first duplicate pointer remains due to break after last match");
Check(!matches.DeleteEnabled, "delete button disabled");
Check(matches.ResourcesChanged, "resource dirty flag set");

// Exceptions are not swallowed: a dispose failure prevents list mutation and later UI effects.
var disposeFailure = new FakeHost
{
    SelectedUpgradeItem = new UpgradeDeleteListItem(new UpgradeDeleteInfo()),
    Records = []
};
var target = new UpgradeDeleteInfo();
disposeFailure.SelectedUpgradeItem = new UpgradeDeleteListItem(target);
disposeFailure.Records.Add(target);
disposeFailure.ThrowOnDispose = true;
try
{
    TFrmMainUpgradeDeleteHandler.BtnUpgradeDelClick(disposeFailure);
    throw new InvalidOperationException("dispose exception should propagate");
}
catch (InvalidOperationException ex) when (ex.Message == "dispose failed")
{
    Equal("dispose:0", string.Join(',', disposeFailure.Trace), "dispose failure halts sequence");
    Equal(1, disposeFailure.Records.Count, "delete not reached after dispose failure");
}

Console.WriteLine("MakeGameLogin fragment 064 behavior checks passed.");

sealed class FakeHost : IUpgradeDeleteHost
{
    public UpgradeDeleteListItem? SelectedUpgradeItem { get; set; }
    public List<UpgradeDeleteInfo> Records { get; set; } = [];
    public List<string> Trace { get; } = [];
    public bool DeleteEnabled { get; private set; } = true;
    public bool ResourcesChanged { get; private set; }
    public bool ThrowOnDispose { get; set; }
    public int UpgradeCount => Records.Count;
    public UpgradeDeleteInfo? GetUpgradeAt(int index) => Records[index];
    public void DisposeUpgradeRecord(UpgradeDeleteInfo record)
    {
        int index = Records.FindLastIndex(item => ReferenceEquals(item, record));
        Trace.Add($"dispose:{index}");
        if (ThrowOnDispose) throw new InvalidOperationException("dispose failed");
    }
    public void DeleteUpgradeAt(int index)
    {
        Trace.Add($"delete:{index}");
        Records.RemoveAt(index);
    }
    public void RebuildUpgradeList() => Trace.Add("rebuild");
    public void SetUpgradeDeleteEnabled(bool enabled) { DeleteEnabled = enabled; Trace.Add($"button:{enabled.ToString().ToLowerInvariant()}"); }
    public void SetResourcesChanged(bool changed) { ResourcesChanged = changed; Trace.Add($"resources:{changed.ToString().ToLowerInvariant()}"); }
}

