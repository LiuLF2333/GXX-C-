using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var bounds = new List<int>();
int value = FireDragonGuardDamagePolicy.Roll(10, 15, bound =>
{
    bounds.Add(bound);
    return 4;
});
Check(bounds.SequenceEqual([5]), "Delphi Random receives the exclusive DC difference");
Check(value == 15, "last legal Random result produces DC2 exactly");

value = FireDragonGuardDamagePolicy.Roll(10, 15, _ => 0);
Check(value == 11, "first legal Random result produces DC1 plus one");

// The source uses Random(DC2-DC1)+1+DC1 (without max(...,1)), so equal bounds
// still add one to DC1 after the Delphi Random(0) call.
value = FireDragonGuardDamagePolicy.Roll(17, 17, bound =>
{
    Check(bound == 0, "equal DC forwards zero bound without normalization");
    return 0;
});
Check(value == 18, "equal DC source expression yields DC1 plus one");

// Delphi LongInt arithmetic is unchecked in this unit; preserve subtraction and
// final addition wraparound instead of adding range guards to the extracted policy.
int wrappedBound = unchecked(int.MaxValue - int.MinValue);
value = FireDragonGuardDamagePolicy.Roll(int.MinValue, int.MaxValue, bound =>
{
    Check(bound == wrappedBound, "DC subtraction follows 32-bit wraparound");
    return int.MaxValue;
});
Check(value == unchecked(int.MaxValue + 1 + int.MinValue),
    "final damage addition follows 32-bit wraparound");

bool nullRandomRejected = false;
try { FireDragonGuardDamagePolicy.Roll(1, 2, null!); }
catch (ArgumentNullException ex) { nullRandomRejected = ex.ParamName == "random"; }
Check(nullRandomRejected, "random dependency must be explicit");

Console.WriteLine("FireDragonGuard damage policy checks passed.");
