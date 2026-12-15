using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var noSelection = new Host(-1, initialEnabled: true);
TFrmLoginConfig_ListBoxDirectoryClick.Execute(noSelection);
Check(!noSelection.DeleteDirectoryEnabled, "no selection disables delete");
Check(noSelection.Calls.SequenceEqual(new[] { "read-index", "write-enabled:False" }), "single index read then enabled write");

var firstItem = new Host(0, initialEnabled: false);
TFrmLoginConfig_ListBoxDirectoryClick.Execute(firstItem);
Check(firstItem.DeleteDirectoryEnabled, "first selected item enables delete");
Check(firstItem.Calls.SequenceEqual(new[] { "read-index", "write-enabled:True" }), "index zero is a valid selection");

var laterItem = new Host(7, initialEnabled: false);
TFrmLoginConfig_ListBoxDirectoryClick.Execute(laterItem);
Check(laterItem.DeleteDirectoryEnabled, "later selected item enables delete");

var emptyList = new Host(-1, initialEnabled: true, itemCount: 0);
TFrmLoginConfig_ListBoxDirectoryClick.Execute(emptyList);
Check(!emptyList.DeleteDirectoryEnabled, "empty list uses VCL no-selection index");

var invalidNegative = new Host(-2, initialEnabled: true);
TFrmLoginConfig_ListBoxDirectoryClick.Execute(invalidNegative);
Check(!invalidNegative.DeleteDirectoryEnabled, "any negative index disables delete");

Console.WriteLine("MakeGameLogin fragment 126 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + message);
}

sealed class Host(int index, bool initialEnabled, int itemCount = 8) : ITFrmLoginConfigDirectoryClickHost
{
    private bool _enabled = initialEnabled;
    private readonly int _index = index;
    public int ItemCount { get; } = itemCount;
    public List<string> Calls { get; } = new();
    public int DirectoryItemIndex { get { Calls.Add("read-index"); return _index; } }
    public bool DeleteDirectoryEnabled
    {
        get => _enabled;
        set { Calls.Add("write-enabled:" + value); _enabled = value; }
    }
}
