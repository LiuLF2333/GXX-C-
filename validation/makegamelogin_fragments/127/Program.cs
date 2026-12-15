using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void VerifyIndex(int selectedIndex, bool initialEnabled, bool expectedEnabled, string name)
{
    var host = new ListBoxHost(selectedIndex, initialEnabled);
    TFrmLoginConfig_ListBoxFileNameClick.Execute(host);
    Check(host.DeleteFileNameButtonEnabled == expectedEnabled, $"{name}: enabled state");
    Check(host.Events.SequenceEqual(new[] { "read-index", $"write-enabled:{expectedEnabled}" }), $"{name}: read/write order and count");
    Check(host.ReadCount == 1 && host.WriteCount == 1, $"{name}: one index read and one property assignment");
}

VerifyIndex(-1, true, false, "no selection sentinel");
VerifyIndex(-2, true, false, "any negative index");
VerifyIndex(0, false, true, "first selected item");
VerifyIndex(1, false, true, "second selected item");
VerifyIndex(27, true, true, "later selected item");
VerifyIndex(0, true, true, "selected button already enabled");
VerifyIndex(-1, false, false, "no selection and already disabled");

bool rejectedNullHost = false;
try { TFrmLoginConfig_ListBoxFileNameClick.Execute(null!); }
catch (ArgumentNullException) { rejectedNullHost = true; }
Check(rejectedNullHost, "null host is rejected");

Console.WriteLine("ListBoxFileNameClick behavior passed: ItemIndex >= 0 controls delete-button enabled state.");

sealed class ListBoxHost(int itemIndex, bool initialEnabled) : ITFrmLoginConfigListBoxFileNameClickHost
{
    private bool _enabled = initialEnabled;

    public List<string> Events { get; } = new();
    public int ReadCount { get; private set; }
    public int WriteCount { get; private set; }

    public int FileNameListBoxItemIndex
    {
        get
        {
            ReadCount++;
            Events.Add("read-index");
            return itemIndex;
        }
    }

    public bool DeleteFileNameButtonEnabled
    {
        get => _enabled;
        set
        {
            WriteCount++;
            _enabled = value;
            Events.Add($"write-enabled:{value}");
        }
    }
}
