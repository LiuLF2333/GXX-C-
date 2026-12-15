using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var events = new List<string>();
var item = new Item("amulet", events);
var host = new Host(item, events, configured: true);
Check(GuardPatrolPickPolicy.TryPickCurrentItem(host), "configured visible item is picked");
Check(events.SequenceEqual(new[] { "get", "lookup:amulet", "ghost", "hide" }), "source call order is preserved");
Check(item.Ghosted, "picked item becomes ghost before hide message");

foreach (var test in new[]
{
    (Item: (IGuardPatrolPickItem?)null, Configured: true, Name: "null"),
    (Item: (IGuardPatrolPickItem?)new Item("ghost", new List<string>(), ghost: true), Configured: true, Name: "ghost"),
    (Item: (IGuardPatrolPickItem?)new Item("other", new List<string>()), Configured: false, Name: "unconfigured")
})
{
    var noOpEvents = new List<string>();
    var noOpItem = test.Item is null ? null : new Item(test.Name, noOpEvents, test.Item.IsGhost);
    Check(!GuardPatrolPickPolicy.TryPickCurrentItem(new Host(noOpItem, noOpEvents, test.Configured)), $"{test.Name} is skipped");
    Check(!noOpEvents.Contains("ghost") && !noOpEvents.Contains("hide"), $"{test.Name} has no ghost/hide side effect");
}

var throwing = new Host(new Item("x", new List<string>()), new List<string>(), configured: true) { ThrowOnHide = true };
try { GuardPatrolPickPolicy.TryPickCurrentItem(throwing); }
catch (InvalidOperationException ex) when (ex.Message == "hide") { }
Check(throwing.Item.Ghosted, "hide exception retains prior ghost mutation");

Console.WriteLine("GuardPatrolPickPolicy checks passed.");

sealed class Item(string name, List<string> events, bool ghost = false) : IGuardPatrolPickItem
{
    public string Name { get; } = name;
    public bool IsGhost => ghost || Ghosted;
    public bool Ghosted { get; private set; }
    public void MakeGhost() { events.Add("ghost"); Ghosted = true; }
}

sealed class Host(IGuardPatrolPickItem? item, List<string> events, bool configured) : IGuardPatrolPickHost
{
    public bool ThrowOnHide { get; init; }
    public Item Item => (Item)item!;
    public IGuardPatrolPickItem? GetItemAtCurrentPosition() { events.Add("get"); return item; }
    public bool IsConfiguredName(string name) { events.Add("lookup:" + name); return configured; }
    public void HideItem(IGuardPatrolPickItem item) { events.Add("hide"); if (ThrowOnHide) throw new InvalidOperationException("hide"); }
}
