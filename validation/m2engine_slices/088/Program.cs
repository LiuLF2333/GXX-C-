using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var item = new BoxItem("red potion", 13);
var view = new FakeView(selectedIndex: 2, [null, new BoxItem("ignored", 1), item]);
var catalog = new ViewList2RemainingCatalog(view);
catalog.ListBoxGiveItemClick();
Check(view.NameText == "red potion" && view.CountValue == 13, "selected row populates item name/count");
Check(view.TypeIndex == 0 && view.DeleteEnabled, "Give selection sets Give type and enables delete");
Check(view.HandlerEnabled, "count change handler restored after programmatic value assignment");
Check(view.Events.SequenceEqual(new[]
{
    "selected-index", "selected-index", "get-object:2", "get-name", "get-count", "set-name:red potion",
    "handler:false", "set-count:13", "handler:true", "type:0", "delete:true"
}), "exact source access and side-effect order");

var nullRow = new FakeView(selectedIndex: 0, [null]);
new ViewList2RemainingCatalog(nullRow).ListBoxGiveItemClick();
Check(nullRow.NameText == "old name" && nullRow.CountValue == 77, "nil TBoxItem leaves name/count untouched");
Check(nullRow.TypeIndex == 0 && nullRow.DeleteEnabled, "selected nil object still enables Give delete controls");
Check(nullRow.Events.SequenceEqual(new[] { "selected-index", "selected-index", "get-object:0", "type:0", "delete:true" }),
    "nil item skips record and edit operations");

var noSelection = new FakeView(selectedIndex: -1, []);
new ViewList2RemainingCatalog(noSelection).ListBoxGiveItemClick();
Check(noSelection.NameText == "old name" && noSelection.CountValue == 77 && noSelection.TypeIndex == 3,
    "no selection leaves edit fields and type untouched");
Check(!noSelection.DeleteEnabled && noSelection.Events.SequenceEqual(new[] { "selected-index", "delete:false" }),
    "no selection only disables delete");

var failing = new FakeView(selectedIndex: 0, [new BoxItem("x", 3)]) { ThrowOnCountSet = true };
try
{
    new ViewList2RemainingCatalog(failing).ListBoxGiveItemClick();
    throw new InvalidOperationException("Expected count control exception.");
}
catch (InvalidOperationException ex) when (ex.Message == "count assignment failed")
{
}
Check(!failing.HandlerEnabled && !failing.Events.Contains("handler:true"),
    "source has no try/finally: count exception leaves OnChange detached and skips type/delete updates");

Console.WriteLine("ViewList2 remaining Give-item selection checks passed.");

sealed record BoxItem(string ItemName, int ItemCount) : IViewList2BoxItemSelectionRecord;

sealed class FakeView(int selectedIndex, object?[] rows) : IViewList2GiveItemSelectionView
{
    private readonly int _selectedIndex = selectedIndex;
    private readonly object?[] _rows = rows;
    public string NameText { get; private set; } = "old name";
    public int CountValue { get; private set; } = 77;
    public int TypeIndex { get; private set; } = 3;
    public bool DeleteEnabled { get; private set; }
    public bool HandlerEnabled { get; private set; } = true;
    public bool ThrowOnCountSet { get; init; }
    public List<string> Events { get; } = [];

    public int GiveItemSelectedIndex
    {
        get { Events.Add("selected-index"); return _selectedIndex; }
    }

    public object? GetGiveItemObject(int index)
    {
        Events.Add("get-object:" + index);
        return _rows[index];
    }

    public string GetBoxItemName(object item)
    {
        Events.Add("get-name");
        return ((IViewList2BoxItemSelectionRecord)item).ItemName;
    }

    public int GetBoxItemCount(object item)
    {
        Events.Add("get-count");
        return ((IViewList2BoxItemSelectionRecord)item).ItemCount;
    }

    public void SetBoxItemNameText(string value)
    {
        Events.Add("set-name:" + value);
        NameText = value;
    }

    public void SetBoxItemCountChangeHandlerEnabled(bool enabled)
    {
        Events.Add("handler:" + enabled.ToString().ToLowerInvariant());
        HandlerEnabled = enabled;
    }

    public void SetBoxItemCountValue(int value)
    {
        Events.Add("set-count:" + value);
        if (ThrowOnCountSet) throw new InvalidOperationException("count assignment failed");
        CountValue = value;
    }

    public void SetBoxItemTypeSelectedIndex(int index)
    {
        Events.Add("type:" + index);
        TypeIndex = index;
    }

    public void SetDeleteBoxItemEnabled(bool enabled)
    {
        Events.Add("delete:" + enabled.ToString().ToLowerInvariant());
        DeleteEnabled = enabled;
    }
}
