using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var source = new List<CastleGoldInfoEntry?>
{
    new("First", 100, 10),
    new("Second", -1, int.MaxValue)
};
var output = new List<string> { "existing" };
var calls = new List<string>();
CastleGoldInfoProjection.Append(source, output, "template", (template, name, total, today) =>
{
    calls.Add($"{template}:{name}:{total}:{today}");
    return $"[{name}|{total}|{today}]";
});
Check(output.SequenceEqual(new[] { "existing", "[First|100|10]", "[Second|-1|2147483647]" }),
    "rows append in castle-list order and preserve caller's existing rows");
Check(calls.SequenceEqual(new[] { "template:First:100:10", "template:Second:-1:2147483647" }),
    "each row uses the resource template and forwards values verbatim");

var emptyOutput = new List<string>();
CastleGoldInfoProjection.Append(Array.Empty<CastleGoldInfoEntry?>(), emptyOutput, "x",
    (template, name, total, today) => throw new InvalidOperationException("formatter must not run"));
Check(emptyOutput.Count == 0, "empty source performs no formatting or mutation");

var changingSource = new List<CastleGoldInfoEntry?> { new("Initial", 1, 2) };
var changingOutput = new List<string>();
CastleGoldInfoProjection.Append(changingSource, changingOutput, "x", (template, name, total, today) =>
{
    changingSource.Add(new CastleGoldInfoEntry("Added during format", 3, 4));
    return name;
});
Check(changingOutput.SequenceEqual(new[] { "Initial" }), "loop uses the initial Delphi for-loop upper bound");

var partialOutput = new List<string>();
int invocation = 0;
bool propagated = false;
try
{
    CastleGoldInfoProjection.Append(source, partialOutput, "x", (template, name, total, today) =>
    {
        if (++invocation == 2) throw new FormatException("format failed");
        return name;
    });
}
catch (FormatException ex) when (ex.Message == "format failed")
{
    propagated = true;
}
Check(propagated && partialOutput.SequenceEqual(new[] { "First" }),
    "formatter errors propagate after preserving already appended rows");

Console.WriteLine("CastleGoldInfoProjection checks passed.");
