using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void CheckSequence(IReadOnlyList<string> actual, params string[] expected)
{
    if (!actual.SequenceEqual(expected))
        throw new InvalidOperationException($"Expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]");
}

// No selection: message precedes tree focus, and validation never reads caption/list.
{
    var form = new TestForm(null, "ignored", true);
    var groups = new TestGroups(false, form.Events);
    TFrmMain_btnChgServerCaptionClick.Handle(form, groups);
    CheckSequence(form.Events, "selected", "message:" + TFrmMain_btnChgServerCaptionClick.SelectGroupMessage, "focus-tree");
    FragmentCheck.That(groups.LookupCount == 0, "no lookup when selection is missing");
}

// Selecting a concrete game node is rejected by the same first validation branch.
{
    var zone = new TestZone("actual-game", "My group", false);
    var form = new TestForm(zone, "unused", false);
    TFrmMain_btnChgServerCaptionClick.Handle(form, new TestGroups(false, form.Events));
    CheckSequence(form.Events, "selected", "zone-game", "message:" + TFrmMain_btnChgServerCaptionClick.SelectGroupMessage, "focus-tree");
    FragmentCheck.That(zone.GroupCaption == "My group", "game selection is not mutated");
}

// Blank text uses Delphi Trim's <= U+0020 rule, messages and focuses in order.
{
    var zone = new TestZone(string.Empty, "Old", false);
    var form = new TestForm(zone, " \t\r\n", true);
    TFrmMain_btnChgServerCaptionClick.Handle(form, new TestGroups(false, form.Events));
    CheckSequence(form.Events, "selected", "zone-game", "caption", "message:" + TFrmMain_btnChgServerCaptionClick.InvalidCaptionMessage, "focus-caption");
    FragmentCheck.That(zone.GroupCaption == "Old" && form.ChangeButtonEnabled, "blank validation leaves model/button unchanged");
}

// A changed caption checks duplicates; a collision must not mutate or rebuild.
{
    var zone = new TestZone(string.Empty, "Old", false);
    var form = new TestForm(zone, "New", true);
    var groups = new TestGroups(true, form.Events);
    TFrmMain_btnChgServerCaptionClick.Handle(form, groups);
    CheckSequence(form.Events, "selected", "zone-game", "caption", "caption-read:Old", "exists:New", "message:" + TFrmMain_btnChgServerCaptionClick.DuplicateCaptionMessage, "focus-caption");
    FragmentCheck.That(zone.GroupCaption == "Old" && !zone.Checked && form.ChangeButtonEnabled, "duplicate leaves model/button unchanged");
}

// An unchanged caption skips duplicate lookup but still updates Checked and runs success side effects.
{
    var zone = new TestZone(string.Empty, "Same", false);
    var form = new TestForm(zone, " Same ", true);
    var groups = new TestGroups(true, form.Events);
    TFrmMain_btnChgServerCaptionClick.Handle(form, groups);
    CheckSequence(form.Events, "selected", "zone-game", "caption", "caption-read:Same", "caption-set:Same", "expand", "checked-set:True", "button:False", "rebuild", "resources-dirty");
    FragmentCheck.That(groups.LookupCount == 0, "unchanged caption skips duplicate lookup");
    FragmentCheck.That(zone.GroupCaption == "Same" && zone.Checked && !form.ChangeButtonEnabled, "unchanged caption still applies checkbox and disables button");
}

// A changed non-duplicate caption applies assignments before button/rebuild/dirty state.
{
    var zone = new TestZone(string.Empty, "Old", false);
    var form = new TestForm(zone, "\t New \r", false);
    var groups = new TestGroups(false, form.Events);
    TFrmMain_btnChgServerCaptionClick.Handle(form, groups);
    CheckSequence(form.Events, "selected", "zone-game", "caption", "caption-read:Old", "exists:New", "caption-set:New", "expand", "checked-set:False", "button:False", "rebuild", "resources-dirty");
    FragmentCheck.That(zone.GroupCaption == "New" && !zone.Checked && !form.ChangeButtonEnabled, "success mutation");
}

// Unicode whitespace above U+0020 is intentionally retained by Delphi Trim semantics.
{
    var zone = new TestZone(string.Empty, "Old", false);
    var form = new TestForm(zone, "\u00A0", false);
    TFrmMain_btnChgServerCaptionClick.Handle(form, new TestGroups(false, form.Events));
    FragmentCheck.That(zone.GroupCaption == "\u00A0", "NBSP is not removed by Delphi Trim");
}

Console.WriteLine("MakeGameLogin fragment 051 checks passed.");

sealed class TestForm : IChangeServerCaptionFormAdapter
{
    private readonly IEditableServerGroupNodeAdapter? _selected;
    private readonly string _caption;
    private readonly bool _expand;
    public TestForm(IEditableServerGroupNodeAdapter? selected, string caption, bool expand)
    {
        _selected = selected;
        _caption = caption;
        _expand = expand;
        if (selected is TestZone zone) zone.Attach(Events);
    }
    public List<string> Events { get; } = [];
    public bool ChangeButtonEnabled { get; private set; } = true;
    public IEditableServerGroupNodeAdapter? SelectedZone
    {
        get { Events.Add("selected"); return _selected; }
    }
    public string GroupCaptionText
    {
        get { Events.Add("caption"); return _caption; }
    }
    public bool ExpandChecked
    {
        get { Events.Add("expand"); return _expand; }
    }
    public void ShowMessage(string text, string messageCaption, uint flags)
    {
        FragmentCheck.That(messageCaption == TFrmMain_btnChgServerCaptionClick.MessageCaption, "message caption");
        FragmentCheck.That(flags == TFrmMain_btnChgServerCaptionClick.MessageIconAsterisk, "message flags");
        Events.Add("message:" + text);
    }
    public void FocusGameTree() => Events.Add("focus-tree");
    public void FocusGroupCaption() => Events.Add("focus-caption");
    public void SetChangeCaptionButtonEnabled(bool enabled)
    {
        ChangeButtonEnabled = enabled;
        Events.Add("button:" + enabled);
    }
    public void RebuildGameTree() => Events.Add("rebuild");
    public void MarkResourcesChanged() => Events.Add("resources-dirty");
}

sealed class TestGroups(bool exists, List<string> events) : IServerGroupListAdapter
{
    public int LookupCount { get; private set; }
    public bool GameZoneGroupExists(string caption)
    {
        LookupCount++;
        events.Add("exists:" + caption);
        return exists;
    }
    public IServerGroupNodeAdapter? AddGameZoneGroup(string caption) => throw new NotSupportedException();
}

sealed class TestZone(string gameName, string groupCaption, bool isChecked) : IEditableServerGroupNodeAdapter
{
    private string _groupCaption = groupCaption;
    private bool _checked = isChecked;
    public string GameName
    {
        get { _events?.Add("zone-game"); return gameName; }
    }
    public string GroupCaption
    {
        get { _events?.Add("caption-read:" + _groupCaption); return _groupCaption; }
        set { _groupCaption = value; _events?.Add("caption-set:" + value); }
    }
    public bool Checked
    {
        get => _checked;
        set { _checked = value; _events?.Add("checked-set:" + value); }
    }
    private List<string>? _events;
    public void Attach(List<string> events) => _events = events;
}

static class FragmentCheck
{
    public static void That(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
    }
}
