using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var primary = new ImprisonRangeTarget { X = 10, Y = 20 };
var inside = new ImprisonRangeTarget { X = 12, Y = 18 };
var edgeExcluded = new ImprisonRangeTarget { X = 13, Y = 20 };
var dead = new ImprisonRangeTarget { X = 10, Y = 20, IsDead = true };
var ghost = new ImprisonRangeTarget { X = 10, Y = 20, IsGhost = true };
var immune = new ImprisonRangeTarget { X = 10, Y = 20, IsImmune = true };
var host = new TestHost();
ImprisonRangePolicy.Apply(primary, 5, 2, [null, inside, edgeExcluded, dead, ghost, immune], host);
Check(host.Events.Take(2).SequenceEqual(["create-event:5000", "register-event"]), "event is registered before the target loop");
Check(inside.IsImprisoned && inside.ImprisonX == 10 && inside.ImprisonY == 20 && inside.ImprisonRange == 2,
    "eligible square-near target is imprisoned relative to primary position");
Check(!primary.IsImprisoned && !edgeExcluded.IsImprisoned && !dead.IsImprisoned && !ghost.IsImprisoned && !immune.IsImprisoned,
    "nonempty list does not implicitly add primary and filters nil/dead/ghost/immune/out-of-square");
Check(host.EventObject.Targets.SequenceEqual([inside]), "only matching object appended to event list");
var expectedRing = new List<string>();
for (var x = 8; x <= 12; x++)
for (var y = 18; y <= 22; y++)
    if (x == 12 || y == 22 || (x < 12 && y == 18) || (y < 22 && x == 8)) expectedRing.Add($"curtain:{x},{y}");
Check(host.Events.Where(e => e.StartsWith("curtain:", StringComparison.Ordinal)).SequenceEqual(expectedRing),
    "positive range lays out border in source x-major/y-minor order");
Check(host.EventObject.Curtains.Count == 16, "range-2 perimeter has sixteen curtain events");

var specialPrimary = new ImprisonRangeTarget { X = 4, Y = 9 };
var specialHost = new TestHost();
ImprisonRangePolicy.Apply(specialPrimary, 3, 0, [], specialHost);
Check(specialPrimary.IsImprisoned && specialPrimary.ImprisonX == 4 && specialPrimary.ImprisonY == 9,
    "zero-range path imprisons valid primary");
Check(specialHost.Events.Where(e => e.StartsWith("curtain:", StringComparison.Ordinal)).SequenceEqual(
    ["curtain:3,9", "curtain:5,9", "curtain:4,8", "curtain:4,10"]), "zero-range cardinal curtain ordering");
Check(specialHost.EventObject.Curtains.Count == 4, "zero-range path creates four curtains");

var invalid = new ImprisonRangeTarget { X = 0, Y = 0, IsDead = true };
var invalidHost = new TestHost();
ImprisonRangePolicy.Apply(invalid, 1, 0, [], invalidHost);
Check(invalidHost.Events.Count == 0, "invalid primary at zero range creates no event");

var noListPrimary = new ImprisonRangeTarget { X = 7, Y = 8, IsDead = true, IsGhost = true, IsImmune = true };
var noListHost = new TestHost();
ImprisonRangePolicy.Apply(noListPrimary, 2, 1, [], noListHost);
Check(noListPrimary.IsImprisoned && noListHost.EventObject.Targets.SequenceEqual([noListPrimary]),
    "nonzero empty-list branch applies to primary without eligibility checks");
Check(noListHost.EventObject.Targets.Count == 1 && noListHost.EventObject.Curtains.Count == 8,
    "range-1 empty-list branch adds primary and eight perimeter curtains");

var stuck = new ImprisonRangeTarget { IsImprisoned = true };
var stuckHost = new TestHost();
ImprisonRangePolicy.Apply(stuck, 1, 1, [], stuckHost);
Check(stuckHost.Events.Count == 0, "already-imprisoned primary short-circuits before event creation");

var invertedPrimary = new ImprisonRangeTarget { X = 5, Y = 5 };
var invertedHost = new TestHost();
ImprisonRangePolicy.Apply(invertedPrimary, 1, -1, [], invertedHost);
Check(invertedPrimary.IsImprisoned && invertedHost.EventObject.Targets.Count == 1,
    "negative nonzero range still runs the empty-list primary mutation");
Check(invertedHost.EventObject.Curtains.Count == 0, "inverted negative-range bounds yield no curtains");

var overflowPrimary = new ImprisonRangeTarget { X = 1, Y = 1 };
var overflowHost = new TestHost { Tick = 17 };
ImprisonRangePolicy.Apply(overflowPrimary, int.MaxValue, 0, [], overflowHost);
Check(overflowHost.EventObject.Duration == unchecked(int.MaxValue * 1000) &&
      overflowPrimary.ImprisonMilliseconds == unchecked(int.MaxValue * 1000),
    "duration milliseconds preserve Delphi 32-bit wrap");

var failurePrimary = new ImprisonRangeTarget { X = 1, Y = 1 };
var failureHost = new TestHost { FailAt = "register-curtain" };
bool failed = false;
try { ImprisonRangePolicy.Apply(failurePrimary, 1, 0, [], failureHost); }
catch (InvalidOperationException ex) { failed = ex.Message == "register-curtain"; }
Check(failed && failurePrimary.IsImprisoned && failureHost.EventObject.Targets.Contains(failurePrimary) &&
      failureHost.Events.Last() == "register-curtain",
    "curtain error propagates after target and event-list mutations");

Console.WriteLine("ImprisonRangePolicy checks passed.");

sealed class TestHost : IImprisonRangeHost
{
    public uint Tick { get; set; } = 100;
    public uint TickCount { get { Tick++; return Tick; } }
    public string? FailAt { get; init; }
    public List<string> Events { get; } = [];
    public Event EventObject { get; private set; } = null!;

    public IImprisonRangeEvent CreateMagicEvent(bool formNpc, uint startTick, int durationMilliseconds)
    {
        if (!formNpc) throw new InvalidOperationException("event is marked FormNPC");
        Events.Add($"create-event:{durationMilliseconds}");
        EventObject = new Event(this, durationMilliseconds);
        return EventObject;
    }
    public void RegisterMagicEvent(IImprisonRangeEvent magicEvent) { Events.Add("register-event"); MaybeFail(); }
    public IImprisonCurtain CreateCurtain(int x, int y, int durationMilliseconds)
    {
        Events.Add($"curtain:{x},{y}");
        return new Curtain(x, y, durationMilliseconds);
    }
    public void RegisterCurtain(IImprisonCurtain curtain) { Events.Add("register-curtain"); MaybeFail(); }
    private void MaybeFail()
    {
        if (FailAt == Events[^1]) throw new InvalidOperationException(FailAt);
    }

    public sealed class Event(TestHost owner, int duration) : IImprisonRangeEvent
    {
        public int Duration { get; } = duration;
        public List<ImprisonRangeTarget> Targets { get; } = [];
        public List<IImprisonCurtain> Curtains { get; } = [];
        public void AddTarget(ImprisonRangeTarget target) { Targets.Add(target); owner.Events.Add("add-target"); }
        public void AddCurtain(IImprisonCurtain curtain) { Curtains.Add(curtain); owner.Events.Add("add-curtain"); }
    }

    public sealed record Curtain(int X, int Y, int Duration) : IImprisonCurtain;
}
