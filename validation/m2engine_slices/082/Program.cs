using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

VerifyClearLookupAndPopulationOrder();
VerifyMissingBoxStopsAfterClears();
VerifyExceptionsExposeSourcePartialState();
Console.WriteLine("ViewList2 box catalog slice 082 checks passed.");

static void VerifyClearLookupAndPopulationOrder()
{
    object give1 = new(), give2 = new(), center = new(), noGive = new(), endNoGive = new();
    var box = new ViewList2BoxCatalogData(true, 1, 2, 3, 4, 5, 6, 7,
        [new("g1", give1), new("g2", give2)], [new("c", center)], [new("n", noGive)], [new("e", endNoGive)]);
    var view = new FakeView();
    var source = new FakeSource(box, view.Events);
    view.Give.Add(new("stale", new object()));
    view.Center.Add(new("stale", new object()));
    view.NoGive.Add(new("stale", new object()));
    view.EndNoGive.Add(new("stale", new object()));
    view.GiveSelection = view.CenterSelection = view.NoGiveSelection = view.EndNoGiveSelection = 0;
    var catalog = new ViewList2BoxCatalog(source, view);

    catalog.RefBoxList(9001);

    string[] prefix = { "clear:give", "clear:center", "clear:noGive", "clear:endNoGive", "find:9001" };
    Check(view.Events.Take(prefix.Length).SequenceEqual(prefix), "four clears precede Find in source order");
    string[] settingCalls = { "set:next:true", "set:gold:1", "set:gameGold:2", "set:addGold:3", "set:addGameGold:4", "set:endGold:5", "set:endGameGold:6", "set:count:7" };
    Check(view.Events.Skip(prefix.Length).Take(settingCalls.Length).SequenceEqual(settingCalls), "scalar control assignment order");
    Check(view.Events.Skip(prefix.Length + settingCalls.Length).SequenceEqual(new[] { "add:give:g1", "add:give:g2", "add:center:c", "add:noGive:n", "add:endNoGive:e" }), "four item lists populate in source order");
    Check(view.Give.Select(x => x.Name).SequenceEqual(new[] { "g1", "g2" }) && ReferenceEquals(view.Give[0].Identity, give1) && ReferenceEquals(view.Give[1].Identity, give2), "Give rows and object identities");
    Check(view.Center.Single().Name == "c" && ReferenceEquals(view.Center.Single().Identity, center), "Center row identity");
    Check(view.NoGive.Single().Name == "n" && ReferenceEquals(view.NoGive.Single().Identity, noGive), "NoGive row identity");
    Check(view.EndNoGive.Single().Name == "e" && ReferenceEquals(view.EndNoGive.Single().Identity, endNoGive), "EndNoGive row identity");
    Check(view.GiveSelection == -1 && view.CenterSelection == -1 && view.NoGiveSelection == -1 && view.EndNoGiveSelection == -1, "Clear has no source selection restore");
    Check(view.UpdateDepth == 0, "source method does not open update bracket");
}

static void VerifyMissingBoxStopsAfterClears()
{
    var source = new FakeSource(null, new List<string>());
    var view = new FakeView
    {
        Next = false, Gold = 11, GameGold = 12, AddGold = 13, AddGameGold = 14, EndGold = 15, EndGameGold = 16, Count = 17
    };
    source.Events = view.Events;
    var catalog = new ViewList2BoxCatalog(source, view);
    catalog.RefBoxList(-1);
    Check(view.Events.SequenceEqual(new[] { "clear:give", "clear:center", "clear:noGive", "clear:endNoGive", "find:-1" }), "missing box clears and finds only");
    Check(view.Next == false && view.Gold == 11 && view.GameGold == 12 && view.AddGold == 13 && view.AddGameGold == 14 && view.EndGold == 15 && view.EndGameGold == 16 && view.Count == 17, "missing box leaves controls unchanged");
}

static void VerifyExceptionsExposeSourcePartialState()
{
    var afterFind = new FakeView { FailOn = "set:gold:2" };
    var source = new FakeSource(new ViewList2BoxCatalogData(false, 2, 2, 3, 4, 5, 6, 7, [], [], [], []), afterFind.Events);
    ExpectFailure(() => new ViewList2BoxCatalog(source, afterFind).RefBoxList(1), "set:gold:2");
    Check(afterFind.Events.Take(7).SequenceEqual(new[] { "clear:give", "clear:center", "clear:noGive", "clear:endNoGive", "find:1", "set:next:false", "set:gold:2" }), "setting failure follows source clear/find/control order");
    Check(afterFind.UpdateDepth == 0, "exception does not invent update bracket cleanup");

    var duringRows = new FakeView { FailOn = "add:center:c" };
    var rowSource = new FakeSource(new ViewList2BoxCatalogData(false, 0, 0, 0, 0, 0, 0, 0,
        [new("g", new object())], [new("c", new object())], [new("n", new object())], []), duringRows.Events);
    ExpectFailure(() => new ViewList2BoxCatalog(rowSource, duringRows).RefBoxList(2), "add:center:c");
    Check(duringRows.Give.Count == 1 && duringRows.Center.Count == 0 && duringRows.NoGive.Count == 0, "mid-population exception leaves source-order partial rows");
}

static void ExpectFailure(Action action, string message)
{
    try { action(); throw new InvalidOperationException("expected failure: " + message); }
    catch (InvalidOperationException ex) when (ex.Message == message) { }
}
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class FakeSource(ViewList2BoxCatalogData? box, List<string> events) : IViewList2BoxCatalogSource
{
    public List<string> Events { get; set; } = events;
    public ViewList2BoxCatalogData? FindBox(int source)
    {
        Events.Add("find:" + source);
        return box;
    }
}

sealed class FakeView : IViewList2BoxCatalogView
{
    public List<string> Events { get; } = [];
    public List<(string Name, object Identity)> Give { get; } = [];
    public List<(string Name, object Identity)> Center { get; } = [];
    public List<(string Name, object Identity)> NoGive { get; } = [];
    public List<(string Name, object Identity)> EndNoGive { get; } = [];
    public int GiveSelection { get; set; } = -1;
    public int CenterSelection { get; set; } = -1;
    public int NoGiveSelection { get; set; } = -1;
    public int EndNoGiveSelection { get; set; } = -1;
    public bool Next { get; set; }
    public int Gold { get; set; }
    public int GameGold { get; set; }
    public int AddGold { get; set; }
    public int AddGameGold { get; set; }
    public int EndGold { get; set; }
    public int EndGameGold { get; set; }
    public int Count { get; set; }
    public int UpdateDepth { get; private set; }
    public string? FailOn { get; init; }

    private void Call(string name)
    {
        Events.Add(name);
        if (FailOn == name) throw new InvalidOperationException(name);
    }
    public void ClearGiveItems() { Call("clear:give"); Give.Clear(); GiveSelection = -1; }
    public void ClearCenterItems() { Call("clear:center"); Center.Clear(); CenterSelection = -1; }
    public void ClearNoGiveItems() { Call("clear:noGive"); NoGive.Clear(); NoGiveSelection = -1; }
    public void ClearEndNoGiveItems() { Call("clear:endNoGive"); EndNoGive.Clear(); EndNoGiveSelection = -1; }
    public void SetNextChecked(bool value) { Call("set:next:" + value.ToString().ToLowerInvariant()); Next = value; }
    public void SetGold(int value) { Call("set:gold:" + value); Gold = value; }
    public void SetGameGold(int value) { Call("set:gameGold:" + value); GameGold = value; }
    public void SetAddGold(int value) { Call("set:addGold:" + value); AddGold = value; }
    public void SetAddGameGold(int value) { Call("set:addGameGold:" + value); AddGameGold = value; }
    public void SetEndGold(int value) { Call("set:endGold:" + value); EndGold = value; }
    public void SetEndGameGold(int value) { Call("set:endGameGold:" + value); EndGameGold = value; }
    public void SetCount(int value) { Call("set:count:" + value); Count = value; }
    public void AddGiveItem(string itemName, object sourceIdentity) { Call("add:give:" + itemName); Give.Add((itemName, sourceIdentity)); }
    public void AddCenterItem(string itemName, object sourceIdentity) { Call("add:center:" + itemName); Center.Add((itemName, sourceIdentity)); }
    public void AddNoGiveItem(string itemName, object sourceIdentity) { Call("add:noGive:" + itemName); NoGive.Add((itemName, sourceIdentity)); }
    public void AddEndNoGiveItem(string itemName, object sourceIdentity) { Call("add:endNoGive:" + itemName); EndNoGive.Add((itemName, sourceIdentity)); }
}
