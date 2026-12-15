using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

var store = new RecordingStore(10, 10, 20);
ChangeFaceRegistryPolicy.AddChangeFace(30, store);
Check(store.Values.SequenceEqual(new long[] { 10, 10, 20, 30 }), "append preserves order and duplicates");
Check(ChangeFaceRegistryPolicy.IsChangingFace(10, store), "first duplicate is found");
Check(!ChangeFaceRegistryPolicy.IsChangingFace(99, store), "missing id is false");

store.Events.Clear();
ChangeFaceRegistryPolicy.DelChangeFace(10, store);
Check(store.Values.SequenceEqual(new long[] { 10, 20, 30 }), "delete removes only first matching entry");
Check(store.Events.SequenceEqual(new[] { "dispose:0", "delete:0" }), "dispose occurs before delete");

store.Events.Clear();
ChangeFaceRegistryPolicy.DelChangeFace(999, store);
Check(store.Events.Count == 0, "missing delete has no side effect");
ChangeFaceRegistryPolicy.DelChangeFace(10, store);
Check(store.Values.SequenceEqual(new long[] { 20, 30 }), "second duplicate is removed on next call");

Expect<ArgumentNullException>(() => ChangeFaceRegistryPolicy.AddChangeFace(1, null!), "null add store");
Expect<ArgumentNullException>(() => ChangeFaceRegistryPolicy.DelChangeFace(1, null!), "null delete store");
Expect<ArgumentNullException>(() => ChangeFaceRegistryPolicy.IsChangingFace(1, null!), "null lookup store");
Console.WriteLine("ChangeFaceRegistryPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); } catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class RecordingStore(params long[] values) : IChangeFaceRegistry
{
    public List<long> Values { get; } = [.. values];
    public List<string> Events { get; } = [];
    public int Count => Values.Count;
    public long Get(int index) => Values[index];
    public void Add(long recognitionId) { Events.Add("add:" + recognitionId); Values.Add(recognitionId); }
    public void DisposeAt(int index) => Events.Add("dispose:" + index);
    public void DeleteAt(int index) { Events.Add("delete:" + index); Values.RemoveAt(index); }
}
