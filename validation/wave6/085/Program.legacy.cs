using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var stableCustom = new LookupHost(true, true, true);
var customResult = HeroMagicFileLookupPolicy.Resolve(42, stableCustom);
Check(customResult == new HeroMagicFileLookupResult(true, true), "known custom magic is found and flagged custom");
Sequence(["custom:42", "lookup-custom:42", "custom:42"], stableCustom.Events,
    "source performs lookup classification then repeats classification after success");

var reclassified = new LookupHost(false, true, true) { CustomClassificationResults = [false, true] };
var changedResult = HeroMagicFileLookupPolicy.Resolve(43, reclassified);
Check(changedResult == new HeroMagicFileLookupResult(true, true),
    "record classification uses second source result rather than cached database choice");
Sequence(["custom:43", "lookup-standard:43", "custom:43"], reclassified.Events,
    "standard lookup still precedes the second custom classification");

var missing = new LookupHost(false, false, false);
Check(HeroMagicFileLookupPolicy.Resolve(44, missing) == default, "missing magic is skipped");
Sequence(["custom:44", "lookup-standard:44"], missing.Events,
    "failed lookup does not call the second classifier");

var invalid = new LookupHost(true, true, true);
Check(HeroMagicFileLookupPolicy.Resolve(0, invalid) == default, "nonpositive MagicID is rejected");
Check(invalid.Events.Count == 0, "invalid ID does not query engine magic tables");

var throwing = new LookupHost(true, true, true) { ThrowOnLookup = true };
Expect<InvalidOperationException>(() => HeroMagicFileLookupPolicy.Resolve(45, throwing),
    "lookup exceptions propagate to the caller");
Sequence(["custom:45", "lookup-custom:45"], throwing.Events,
    "lookup error prevents the record-classification call");

Console.WriteLine("HeroMagicFileLookupPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"Failed: {message}; got [{string.Join(",", actual)}]");
}

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException("Failed: expected " + typeof(TException).Name + ": " + message);
}

sealed class LookupHost(bool firstCustom, bool customFound, bool standardFound) : IHeroMagicFileLookupHost
{
    private int classifyCalls;
    public List<string> Events { get; } = [];
    public bool[]? CustomClassificationResults { get; init; }
    public bool ThrowOnLookup { get; init; }

    public bool IsCustomMagic(int magicId)
    {
        Events.Add($"custom:{magicId}");
        int call = classifyCalls++;
        return CustomClassificationResults is { Length: > 0 } values
            ? values[Math.Min(call, values.Length - 1)]
            : call == 0 ? firstCustom : firstCustom;
    }

    public bool HasCustomHeroMagic(int magicId)
    {
        Events.Add($"lookup-custom:{magicId}");
        if (ThrowOnLookup) throw new InvalidOperationException("lookup");
        return customFound;
    }

    public bool HasStandardHeroMagic(int magicId)
    {
        Events.Add($"lookup-standard:{magicId}");
        if (ThrowOnLookup) throw new InvalidOperationException("lookup");
        return standardFound;
    }
}
