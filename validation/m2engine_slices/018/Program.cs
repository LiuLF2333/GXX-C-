using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var trace = new List<string>();
var source = new TestSettings([1, 20, 30, 35, 40], trace);
var sink = new TestOptions(trace);
FunctionConfigOpenPolicy.PopulateHeroBagItemCountOptions(source, sink);

Assert(trace.SequenceEqual(new[]
{
    "clear", "get:0", "add:10格:1", "get:1", "add:20格:20",
    "get:2", "add:30格:30", "get:3", "add:35格:35", "get:4", "add:40格:40"
}), "DoOpen must clear first, then read and append in array order");
Assert(sink.Items.SequenceEqual(new[]
{
    new Option("10格", 1), new Option("20格", 20), new Option("30格", 30),
    new Option("35格", 35), new Option("40格", 40)
}), "caption/value projection and defaults");

var partialTrace = new List<string>();
var partialSource = new TestSettings([11, 22, 33, 44, 55], partialTrace) { ThrowOnIndex = 2 };
var partialSink = new TestOptions(partialTrace);
try
{
    FunctionConfigOpenPolicy.PopulateHeroBagItemCountOptions(partialSource, partialSink);
    throw new InvalidOperationException("source error should propagate");
}
catch (IOException exception) when (exception.Message == "read failed")
{
}
Assert(partialSink.Items.SequenceEqual(new[] { new Option("10格", 11), new Option("20格", 22) }),
    "a failure during array traversal leaves only prior options populated");
Assert(partialTrace.SequenceEqual(new[]
{
    "clear", "get:0", "add:10格:11", "get:1", "add:20格:22", "get:2"
}), "failure must occur at the matching read after prior additions");

Console.WriteLine("FunctionConfig DoOpen projection checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed record Option(string Caption, int Value);

sealed class TestSettings(int[] values, List<string> trace) : IHeroBagItemCountSettings
{
    public int? ThrowOnIndex { get; init; }
    public int GetValue(int index)
    {
        trace.Add($"get:{index}");
        if (ThrowOnIndex == index) throw new IOException("read failed");
        return values[index];
    }
}

sealed class TestOptions(List<string> trace) : IHeroBagItemCountOptionSink
{
    public List<Option> Items { get; } = [new Option("stale", -1)];
    public void Clear() { trace.Add("clear"); Items.Clear(); }
    public void AddObject(string caption, int objectValue)
    {
        trace.Add($"add:{caption}:{objectValue}");
        Items.Add(new Option(caption, objectValue));
    }
}
