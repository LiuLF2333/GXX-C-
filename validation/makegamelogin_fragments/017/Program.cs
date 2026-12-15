using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var events = new List<string>();
var host = new FakeHost(1, events);
TfrmGUI_btnGameConfigGuiEditClick.Execute(host);
Check(events.SequenceEqual(new[] { "save", "read-version", "open:1:True" }), "205 call order and arguments");

foreach (int itemIndex in new[] { -1, 0, 2, 99 })
{
    events.Clear();
    TfrmGUI_btnGameConfigGuiEditClick.Execute(new FakeHost(itemIndex, events));
    Check(events.SequenceEqual(new[] { "save", "read-version", "open:1:False" }),
        $"non-205 index {itemIndex} mapping");
}

events.Clear();
var failingSave = new FakeHost(1, events) { ThrowOnSave = true };
try
{
    TfrmGUI_btnGameConfigGuiEditClick.Execute(failingSave);
    throw new InvalidOperationException("Save exception should propagate.");
}
catch (ApplicationException ex) when (ex.Message == "ini write failed")
{
    Check(events.SequenceEqual(new[] { "save" }), "save failure stops before index read and designer");
}

Console.WriteLine("MakeGameLogin fragment 017 checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

sealed class FakeHost(int index, List<string> events) : ITfrmGuiGameConfigGuiEditClickHost
{
    public bool ThrowOnSave { get; init; }

    public int ClientVersionItemIndex
    {
        get
        {
            events.Add("read-version");
            return index;
        }
    }

    public void SaveGuiConfig()
    {
        events.Add("save");
        if (ThrowOnSave) throw new ApplicationException("ini write failed");
    }

    public void OpenUiInDesigner(int interfaceIndex, bool is205) =>
        events.Add($"open:{interfaceIndex}:{is205}");
}
