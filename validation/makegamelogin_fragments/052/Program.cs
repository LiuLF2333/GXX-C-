using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckCalls(RecordingHost host, params string[] expected) =>
    Check(host.Calls.SequenceEqual(expected), $"Expected [{string.Join(", ", expected)}], got [{string.Join(", ", host.Calls)}]");

var host = new RecordingHost();
TFrmMain_btnDelServerCaptionClick.Execute(host);
CheckCalls(host, "message:请选择游戏分组！！！:提示信息", "focus-tree");
Check(!host.ResourcesChanged && host.DeleteButtonEnabled, "missing selection leaves resource/button state untouched");

host = new RecordingHost { SelectedNode = new("Group", "Server-A"), GroupCaptionText = "My Group" };
host.ResetTrace();
TFrmMain_btnDelServerCaptionClick.Execute(host);
CheckCalls(host, "message:请选择游戏分组！！！:提示信息", "focus-tree");
Check(ReferenceEquals(host.SelectedNode, host.OriginalNode) && !host.ResourcesChanged, "leaf selection early exit leaves state untouched");

host = new RecordingHost { SelectedNode = new("Group", string.Empty), GroupCaptionText = " \t\r\n" };
host.ResetTrace();
TFrmMain_btnDelServerCaptionClick.Execute(host);
CheckCalls(host, "message:请输入正确的服务器分组名称！！！:提示信息", "focus-caption");
Check(ReferenceEquals(host.SelectedNode, host.OriginalNode) && host.DeleteButtonEnabled && !host.ResourcesChanged, "empty caption exits before mutation");

host = new RecordingHost { SelectedNode = new("Group", string.Empty), GroupCaptionText = " \u00A0 " };
host.ResetTrace();
TFrmMain_btnDelServerCaptionClick.Execute(host);
CheckCalls(host, "remove", "selection:null", "button:false", "rebuild");
Check(host.ResourcesChanged && !host.DeleteButtonEnabled && host.SelectedNode is null, "Delphi Trim treats NBSP as non-empty; successful mutation updates state");
Check(host.StateTrace.SequenceEqual(["remove:selected", "selection:null", "button:false", "tree", "resources:true"]), "exact successful mutation order");

host = new RecordingHost { SelectedNode = new("Nested group", string.Empty), GroupCaptionText = "Nested group" };
host.ResetTrace();
TFrmMain_btnDelServerCaptionClick.Execute(host);
CheckCalls(host, "remove", "selection:null", "button:false", "rebuild");
Check(host.Removed is { GroupCaption: "Nested group", GameName: "" }, "the selected group object is passed to removal");

Console.WriteLine("MakeGameLogin fragment 052 checks passed.");

sealed class RecordingHost : IDeleteServerGroupHost
{
    private DeleteServerGroupNode? _selectedNode;
    public DeleteServerGroupNode? SelectedNode
    {
        get => _selectedNode;
        set { _selectedNode = value; if (value is not null) OriginalNode = value; Calls.Add(value is null ? "selection:null" : "selection:set"); StateTrace.Add(value is null ? "selection:null" : "selection:set"); }
    }
    public DeleteServerGroupNode? OriginalNode { get; private set; }
    public string GroupCaptionText { get; set; } = string.Empty;
    private bool _deleteButtonEnabled = true;
    public bool DeleteButtonEnabled
    {
        get => _deleteButtonEnabled;
        set { _deleteButtonEnabled = value; Calls.Add("button:" + value.ToString().ToLowerInvariant()); StateTrace.Add("button:" + value.ToString().ToLowerInvariant()); }
    }
    private bool _resourcesChanged;
    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set { _resourcesChanged = value; StateTrace.Add("resources:" + value.ToString().ToLowerInvariant()); }
    }
    public List<string> Calls { get; } = [];
    public List<string> StateTrace { get; } = [];
    public DeleteServerGroupNode? Removed { get; private set; }
    public RecordingHost() => OriginalNode = null;

    public void ShowInformation(string message, string caption) => Calls.Add("message:" + message + ":" + caption);
    public void FocusGameListTree() => Calls.Add("focus-tree");
    public void FocusGroupCaptionEditor() => Calls.Add("focus-caption");
    public void RemoveGameZoneGroup(DeleteServerGroupNode group)
    {
        Calls.Add("remove"); StateTrace.Add("remove:selected"); Removed = group;
    }
    public void RebuildGameTree() { Calls.Add("rebuild"); StateTrace.Add("tree"); }

    public void SetSelection(DeleteServerGroupNode? node)
    {
        OriginalNode = node;
        _selectedNode = node;
    }
    public void ResetTrace() { Calls.Clear(); StateTrace.Clear(); }
}
