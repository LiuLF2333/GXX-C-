using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var first = new object();
var second = new object();
var third = new object();
var source = new CatalogSource
{
    Items =
    [
        new ViewList2GroupCatalogItem(17, "first-description", 2, ["A", "B"], first),
        new ViewList2GroupCatalogItem(-3, "second", 0, [], second),
        new ViewList2GroupCatalogItem(42, "third", 9, ["Only"], third)
    ]
};
var view = new CatalogView { CurrentSelection = 1 };
source.Events = view.Events;
var catalog = new ViewList2SecondaryCatalog(source, view);
catalog.RefGroupItemList();

AssertEx.Require(view.Events.SequenceEqual(["BeginUpdate", "SelectedIndex", "Clear", "Source.Items", "Add:17", "Add:-3", "Add:42", "ItemCount", "Select:1", "EndUpdate"]),
    "Refresh order matches the Delphi routine and EndUpdate is last.");
AssertEx.Require(view.Rows.Select(row => row.Caption).SequenceEqual(["17", "-3", "42"]), "Rows preserve source order and index captions.");
AssertEx.Require(view.Rows[0].Description == "first-description" && view.Rows[0].Count == "2" && view.Rows[0].ItemNames == "A|B|",
    "First row formats description, count, and trailing-pipe item list.");
AssertEx.Require(view.Rows[1].ItemNames == string.Empty && view.Rows[2].ItemNames == "Only|", "Empty and singleton item-name formatting.");
AssertEx.Require(ReferenceEquals(view.Rows[0].Identity, first) && ReferenceEquals(view.Rows[1].Identity, second) &&
      ReferenceEquals(view.Rows[2].Identity, third), "Each view row retains its source tag identity.");
AssertEx.Require(view.Selected == 1, "A still-valid previous numeric selection is restored.");

view.Events.Clear();
view.CurrentSelection = 5;
catalog.RefGroupItemList();
AssertEx.Require(view.Selected == -1 && !view.Events.Any(e => e.StartsWith("Select:", StringComparison.Ordinal)),
    "Out-of-range previous selection is not restored.");

source.Items = null;
view.Events.Clear();
view.CurrentSelection = 0;
catalog.RefGroupItemList();
AssertEx.Require(view.Rows.Count == 0 && view.Selected == -1, "A nil group collection leaves the cleared view empty.");
AssertEx.Require(view.Events.SequenceEqual(["BeginUpdate", "SelectedIndex", "Clear", "Source.Items", "ItemCount", "EndUpdate"]),
    "Nil source still closes the update scope and checks selection against the cleared view.");

var failingSource = new CatalogSource { ThrowOnRead = true };
var failureView = new CatalogView();
failingSource.Events = failureView.Events;
var failureCatalog = new ViewList2SecondaryCatalog(failingSource, failureView);
try
{
    failureCatalog.RefGroupItemList();
    throw new InvalidOperationException("Expected source failure.");
}
catch (InvalidOperationException exception) when (exception.Message == "source failure") { }
AssertEx.Require(failureView.Events.Last() == "EndUpdate", "Source exceptions propagate after EndUpdate runs in finally.");

var addFailureSource = new CatalogSource
{
    Items = [new ViewList2GroupCatalogItem(1, "row", 1, ["x"], new object())]
};
var addFailureView = new CatalogView { ThrowOnAdd = true };
try
{
    new ViewList2SecondaryCatalog(addFailureSource, addFailureView).RefGroupItemList();
    throw new InvalidOperationException("Expected view failure.");
}
catch (InvalidOperationException exception) when (exception.Message == "add failure") { }
AssertEx.Require(addFailureView.Events.Last() == "EndUpdate", "Row-add exceptions also close the update scope.");

Console.WriteLine("ViewList2 slice 070 group catalog refresh checks passed.");

static class AssertEx
{
    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

sealed class CatalogSource : IViewList2GroupCatalogSource
{
    public IReadOnlyList<ViewList2GroupCatalogItem>? Items { get; set; }
    public bool ThrowOnRead { get; set; }
    public List<string>? Events { get; set; }

    public IReadOnlyList<ViewList2GroupCatalogItem>? GroupItems
    {
        get
        {
            Events?.Add("Source.Items");
            if (ThrowOnRead) throw new InvalidOperationException("source failure");
            return Items;
        }
    }
}

sealed class CatalogView : IViewList2GroupCatalogView
{
    public List<string> Events { get; } = [];
    public List<GroupRow> Rows { get; } = [];
    public int CurrentSelection { get; set; } = -1;
    public int Selected { get; private set; } = -1;
    public bool ThrowOnAdd { get; set; }
    public int SelectedIndex { get { Events.Add("SelectedIndex"); return CurrentSelection; } }
    public int ItemCount { get { Events.Add("ItemCount"); return Rows.Count; } }

    public void BeginUpdate() => Events.Add("BeginUpdate");

    public void ClearItems()
    {
        Events.Add("Clear");
        Rows.Clear();
        Selected = -1;
    }

    public void AddGroupRow(string caption, string description, object groupIdentity, string count, string itemNames)
    {
        Events.Add("Add:" + caption);
        if (ThrowOnAdd) throw new InvalidOperationException("add failure");
        Rows.Add(new GroupRow(caption, description, groupIdentity, count, itemNames));
    }

    public void SetSelectedIndex(int index)
    {
        Events.Add("Select:" + index);
        Selected = index;
    }

    public void EndUpdate() => Events.Add("EndUpdate");

    public sealed record GroupRow(string Caption, string Description, object Identity, string Count, string ItemNames);
}
