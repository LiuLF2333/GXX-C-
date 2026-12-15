using GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

var calls = new List<string>();
int storedFiles = 99;
int count = Wave8_061_ClientPlugEnumerationOrder.ProcessNextResult(
    findNextCount: 98,
    processMessages: () => calls.Add("pump"),
    processFile: () =>
    {
        calls.Add("file");
        storedFiles++;
    });
Equal(99, count, "non-boundary FindNext count");
SequenceEqual(["file"], calls, "no pump before the 100th successful FindNext");
Equal(100, storedFiles, "file added once");

calls.Clear();
storedFiles = 99;
count = Wave8_061_ClientPlugEnumerationOrder.ProcessNextResult(
    findNextCount: 99,
    processMessages: () =>
    {
        calls.Add("pump");
        Equal(99, storedFiles, "Delphi pumps before hashing/adding the 100th FindNext result");
    },
    processFile: () =>
    {
        calls.Add("file");
        storedFiles++;
    });
Equal(100, count, "100th successful FindNext count");
SequenceEqual(["pump", "file"], calls, "100th-result callback order");
Equal(100, storedFiles, "100th result added after message pump");

calls.Clear();
var pumpFailure = new InvalidOperationException("message pump failure");
Exception observed = Capture(() => Wave8_061_ClientPlugEnumerationOrder.ProcessNextResult(
    99,
    () => throw pumpFailure,
    () => calls.Add("file")));
Same(pumpFailure, observed, "message-pump exception identity");
Equal(0, calls.Count, "pump failure skips file hashing/addition");

Console.WriteLine("Wave8/061 Delphi plug enumeration ordering checks passed.");

static Exception Capture(Action action)
{
    try { action(); }
    catch (Exception exception) { return exception; }
    throw new InvalidOperationException("Expected an exception.");
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static void Same(object expected, object actual, string message)
{
    if (!ReferenceEquals(expected, actual))
        throw new InvalidOperationException(message);
}

static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}
