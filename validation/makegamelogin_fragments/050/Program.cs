using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

var order = new List<string>();
var form = new TestForm(order) { GroupCaptionText = "  New zone\t", ExpandChecked = true };
var groups = new TestGroups(order) { Exists = false, AddedNode = new TestNode(order) };
TFrmMain_btnAddServerCaptionClick.Handle(form, groups);
Require(order.SequenceEqual(["read-caption", "exists:New zone", "add:New zone", "read-checked", "set-checked:True", "rebuild"]),
    "success path must retain Delphi validation/add/checked/rebuild order");
Require(groups.AddedNode.Checked, "the added zone receives CheckBoxExpand.Checked");

order = [];
form = new TestForm(order) { GroupCaptionText = " \t\r\n " };
groups = new TestGroups(order) { Exists = false };
TFrmMain_btnAddServerCaptionClick.Handle(form, groups);
Require(order.SequenceEqual(["read-caption", $"message:{TFrmMain_btnAddServerCaptionClick.InvalidCaptionMessage}:{TFrmMain_btnAddServerCaptionClick.MessageCaption}:64", "focus"]),
    "blank caption must message then focus, without list operations");
Require(groups.Events.Count == 0, "blank caption must be rejected before list access");

order = [];
form = new TestForm(order) { GroupCaptionText = " existing " };
groups = new TestGroups(order) { Exists = true };
TFrmMain_btnAddServerCaptionClick.Handle(form, groups);
Require(order.SequenceEqual(["read-caption", "exists:existing", $"message:{TFrmMain_btnAddServerCaptionClick.DuplicateCaptionMessage}:{TFrmMain_btnAddServerCaptionClick.MessageCaption}:64", "focus"]),
    "duplicate caption must message then focus");
Require(groups.Events.SequenceEqual(["exists:existing"]), "duplicate path must not add");

order = [];
form = new TestForm(order) { GroupCaptionText = " unique " };
groups = new TestGroups(order) { Exists = false, AddedNode = null };
TFrmMain_btnAddServerCaptionClick.Handle(form, groups);
Require(order.SequenceEqual(["read-caption", "exists:unique", "add:unique", "rebuild"]), "nil AddGameZoneGroup result still rebuilds the tree");
Require(groups.Events.SequenceEqual(["exists:unique", "add:unique"]), "new caption uses one existence query and one add");

order = [];
form = new TestForm(order) { GroupCaptionText = "\u00A0kept\u00A0" };
groups = new TestGroups(order) { Exists = false, AddedNode = null };
TFrmMain_btnAddServerCaptionClick.Handle(form, groups);
Require(groups.Events.SequenceEqual(["exists:\u00A0kept\u00A0", "add:\u00A0kept\u00A0"]),
    "Delphi Trim keeps non-ASCII whitespace characters");

Console.WriteLine("MGL fragment 050 validation/order checks passed.");

sealed class TestForm(List<string> events) : IServerCaptionFormAdapter
{
    public string GroupCaptionText { get; set; } = string.Empty;
    public bool ExpandChecked { get; set; }
    string IServerCaptionFormAdapter.GroupCaptionText
    {
        get { events.Add("read-caption"); return GroupCaptionText; }
    }

    bool IServerCaptionFormAdapter.ExpandChecked
    {
        get { events.Add("read-checked"); return ExpandChecked; }
    }

    public void ShowMessage(string text, string caption, uint iconFlags) => events.Add($"message:{text}:{caption}:{iconFlags}");
    public void FocusGroupCaption() => events.Add("focus");
    public void RebuildGameTree() => events.Add("rebuild");
}

sealed class TestGroups(List<string> order) : IServerGroupListAdapter
{
    public bool Exists { get; set; }
    public TestNode? AddedNode { get; set; }
    public List<string> Events { get; } = [];
    public bool GameZoneGroupExists(string caption)
    {
        string operation = $"exists:{caption}";
        Events.Add(operation);
        order.Add(operation);
        return Exists;
    }
    public IServerGroupNodeAdapter? AddGameZoneGroup(string caption)
    {
        string operation = $"add:{caption}";
        Events.Add(operation);
        order.Add(operation);
        return AddedNode;
    }
}

sealed class TestNode(List<string> events) : IServerGroupNodeAdapter
{
    private bool _checked;
    public bool Checked
    {
        get => _checked;
        set { _checked = value; events.Add($"set-checked:{value}"); }
    }
}
