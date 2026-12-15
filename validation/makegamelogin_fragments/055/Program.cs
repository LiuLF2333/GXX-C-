using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var noSelection = new FakeHost();
TFrmMain_btnGameListDelClick.Execute(noSelection);
Check(noSelection.Events.SequenceEqual(["button:false", "message"]), "no-selection branch ordering");
Check(noSelection.SelectedGameZone is null && noSelection.Zones.Count == 2, "no-selection leaves list and selection unchanged");
Check(noSelection.MessageText == "请选择一个需要删除的游戏区！！！" &&
      noSelection.MessageCaption == "提示信息" && noSelection.MessageType == 0x40,
    "exact missing-selection message and icon");
Check(!noSelection.DeleteEnabled && !noSelection.ResourcesChanged && noSelection.RebuildCount == 0,
    "no-selection only disables the delete button and reports the prompt");

var selected = new object();
var host = new FakeHost { SelectedGameZone = selected };
host.Zones.Add(selected);
TFrmMain_btnGameListDelClick.Execute(host);
Check(!host.Zones.Contains(selected), "selected item removed from backing list");
Check(host.SelectedGameZone is null, "selection cleared");
Check(host.Events.SequenceEqual(["remove", "selection:null", "rebuild", "button:false", "changed:true"]),
    "selected deletion mutation, tree rebuild, and flag order");
Check(!host.DeleteEnabled && host.ResourcesChanged && host.RebuildCount == 1,
    "successful deletion final state");
Check(host.SelectionWasClearDuringRebuild, "selection is cleared before rebuilding the tree");

Console.WriteLine("MakeGameLogin fragment 055 checks passed.");

sealed class FakeHost : IGameListDeleteHost
{
    private object? _selected;
    public object? SelectedGameZone
    {
        get => _selected;
        set { _selected = value; if (value is null) Events.Add("selection:null"); }
    }
    public List<object> Zones { get; } = [new object(), new object()];
    public List<string> Events { get; } = [];
    public bool DeleteEnabled { get; private set; } = true;
    public bool ResourcesChanged { get; private set; }
    public int RebuildCount { get; private set; }
    public bool SelectionWasClearDuringRebuild { get; private set; }
    public string? MessageText { get; private set; }
    public string? MessageCaption { get; private set; }
    public uint MessageType { get; private set; }

    public void RemoveGameZone(object zone)
    {
        Events.Add("remove");
        Check(Zones.Remove(zone), "selected game zone should be in the backing list");
    }

    public void RebuildGameTree()
    {
        Events.Add("rebuild");
        RebuildCount++;
        SelectionWasClearDuringRebuild = SelectedGameZone is null;
    }

    public void SetGameListDeleteEnabled(bool enabled)
    {
        DeleteEnabled = enabled;
        Events.Add("button:" + enabled.ToString().ToLowerInvariant());
    }

    public void ShowMessage(string text, string caption, uint messageBoxType)
    {
        Events.Add("message");
        MessageText = text;
        MessageCaption = caption;
        MessageType = messageBoxType;
    }

    public void MarkResourcesChanged()
    {
        Events.Add("changed:true");
        ResourcesChanged = true;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
