using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var list = new TrackingList();
Check(list.Capacity == 0 && list.Count == 0, "empty defaults");
Check(list.Add(4) == 0 && list.Add(2) == 1 && list.Add(9) == 2 && list.Add(0) == 3, "add indexes");
Check(list.Capacity == 4 && list.Notifications.Count == 3, "capacity growth and nil notification");
list.Insert(1, 3);
Check(list[1] == 3 && list[2] == 2, "insert shifts");
list.Move(1, 3);
Check(list[3] == 3 && list.Notifications.All(n => n.Item2 != TListNotification.lnDeleted), "move suppresses delete notification");
list.Sort((a, b) => a.CompareTo(b));
Check(list.SequenceEqual(new nint[] { 0, 2, 3, 4, 9 }), "quicksort and nil handling");
Check(list.Extract(3) == 3 && list.IndexOf(3) == -1 && list.Notifications[^1] == (3, TListNotification.lnExtracted), "extract notification");
list.Pack();
Check(!list.Contains((nint)0), "pack removes nil");

using var a = new CList();
using var b = new CList();
foreach (nint v in new nint[] { 1, 2, 3, 4 }) a.Add(v);
foreach (nint v in new nint[] { 3, 4, 5 }) b.Add(v);
using var op = new CList(); op.Assign(a);
op.Assign(b, TListAssignOp.laAnd);
Check(op.SequenceEqual(new nint[] { 3, 4 }), "intersection");
op.Assign(a); op.Assign(b, TListAssignOp.laOr);
Check(op.SequenceEqual(new nint[] { 1, 2, 3, 4, 5 }), "union unique");
op.Assign(a); op.Assign(b, TListAssignOp.laXor);
Check(op.SequenceEqual(new nint[] { 1, 2, 5 }), "symmetric difference");
op.Assign(a); op.Assign(b, TListAssignOp.laSrcUnique);
Check(op.SequenceEqual(new nint[] { 1, 2 }), "source unique removes overlap from dest");
op.Assign(a); op.Assign(b, TListAssignOp.laDestUnique);
Check(op.SequenceEqual(new nint[] { 5 }), "dest unique source-only entries");

var target = new CList();
target.Assign(a, TListAssignOp.laOr, b);
Check(target.SequenceEqual(new nint[] { 1, 2, 3, 4, 5 }), "ListB overload legacy two-step semantics");

bool threw = false;
try { _ = list[-1]; } catch (EListError) { threw = true; }
Check(threw, "index validation");
var dispatchList = new DispatchList();
dispatchList.Dispose();
Check(dispatchList.ClearWasDispatched, "Dispose dispatches to an overridden Clear");
try { _ = dispatchList[-1]; }
catch (EListError) { }
Check(dispatchList.ErrorWasDispatched, "invalid indexes dispatch to an overridden Error");
Console.WriteLine("JClasses CList compatibility checks passed.");

sealed class TrackingList : CList
{
    public List<(nint, TListNotification)> Notifications { get; } = new();
    protected override void Notify(nint item, TListNotification action) => Notifications.Add((item, action));
}

sealed class DispatchList : CList
{
    public bool ClearWasDispatched { get; private set; }
    public bool ErrorWasDispatched { get; private set; }

    public override void Clear()
    {
        ClearWasDispatched = true;
        base.Clear();
    }

    public override void Error(string message, int data)
    {
        ErrorWasDispatched = true;
        base.Error(message, data);
    }
}
