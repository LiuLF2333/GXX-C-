using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var events = new List<string>();
var firstData = new object();
var thirdData = new object();
var source = new CommandSource(events)
{
    Rows =
    [
        new("/alpha", firstData),
        new("/same", null),
        new("/same", thirdData)
    ]
};
var view = new CommandView(events) { Rows = [new("stale", new object())] };
new ViewList2UserCommandCatalog(source, view).RefUserCommandList();

Require(events.SequenceEqual(new[]
{
    "view.clear", "source.count", "source.string:0", "source.object:0", "view.add:/alpha",
    "source.string:1", "source.object:1", "view.add:/same",
    "source.string:2", "source.object:2", "view.add:/same"
}), "clear-first indexed source access and append order");
Require(view.Rows.Select(row => row.Name).SequenceEqual(new[] { "/alpha", "/same", "/same" }),
    "catalog retains source order and duplicate commands");
Require(ReferenceEquals(view.Rows[0].Data, firstData) && view.Rows[1].Data is null &&
        ReferenceEquals(view.Rows[2].Data, thirdData), "ListBox objects retain source identities, including null");
Require(source.CountReads == 1, "Delphi for-loop bound is evaluated once");

var emptyEvents = new List<string>();
var emptySource = new CommandSource(emptyEvents) { Rows = [] };
var emptyView = new CommandView(emptyEvents) { Rows = [new("old", null)] };
new ViewList2UserCommandCatalog(emptySource, emptyView).RefUserCommandList();
Require(emptyView.Rows.Count == 0 && emptySource.CountReads == 1,
    "empty source still clears and evaluates Count once");
Require(emptyEvents.SequenceEqual(new[] { "view.clear", "source.count" }),
    "empty refresh performs no indexed reads");

var readFailEvents = new List<string>();
var readFailSource = new CommandSource(readFailEvents)
{
    Rows = [new("ok", firstData), new("broken", new object())],
    ThrowOnObjectIndex = 1
};
var readFailView = new CommandView(readFailEvents);
try
{
    new ViewList2UserCommandCatalog(readFailSource, readFailView).RefUserCommandList();
    throw new InvalidOperationException("Expected object read failure.");
}
catch (InvalidOperationException exception) when (exception.Message == "source object failure") { }
Require(readFailView.Rows.Count == 1 && readFailView.Rows[0].Name == "ok",
    "source exception propagates after earlier row remains inserted");
Require(readFailEvents.Last() == "source.object:1", "no later listbox call follows a source failure");

var addFailEvents = new List<string>();
var addFailSource = new CommandSource(addFailEvents) { Rows = [new("first", firstData), new("second", thirdData)] };
var addFailView = new CommandView(addFailEvents) { ThrowOnAddIndex = 1 };
try
{
    new ViewList2UserCommandCatalog(addFailSource, addFailView).RefUserCommandList();
    throw new InvalidOperationException("Expected listbox add failure.");
}
catch (InvalidOperationException exception) when (exception.Message == "view add failure") { }
Require(addFailView.Rows.Select(row => row.Name).SequenceEqual(new[] { "first" }),
    "listbox exception preserves prior appended rows and propagates");
Require(addFailEvents.Last() == "view.add:second", "the failed AddObject is the last call");

Console.WriteLine("ViewList2 slice 083 user-command catalog checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed record CommandRow(string Name, object? Data);

sealed class CommandSource(List<string> events) : IViewList2UserCommandSource
{
    public List<CommandRow> Rows { get; set; } = [];
    public int CountReads { get; private set; }
    public int? ThrowOnObjectIndex { get; init; }

    public int Count
    {
        get
        {
            events.Add("source.count");
            CountReads++;
            return Rows.Count;
        }
    }

    public string GetString(int index)
    {
        events.Add($"source.string:{index}");
        return Rows[index].Name;
    }

    public object? GetObject(int index)
    {
        events.Add($"source.object:{index}");
        if (ThrowOnObjectIndex == index) throw new InvalidOperationException("source object failure");
        return Rows[index].Data;
    }
}

sealed class CommandView(List<string> events) : IViewList2UserCommandListBox
{
    public List<CommandRow> Rows { get; set; } = [];
    public int? ThrowOnAddIndex { get; init; }
    private int _addIndex;

    public void ClearItems()
    {
        events.Add("view.clear");
        Rows.Clear();
        _addIndex = 0;
    }

    public void AddObject(string caption, object? data)
    {
        events.Add("view.add:" + caption);
        if (ThrowOnAddIndex == _addIndex++) throw new InvalidOperationException("view add failure");
        Rows.Add(new CommandRow(caption, data));
    }
}
