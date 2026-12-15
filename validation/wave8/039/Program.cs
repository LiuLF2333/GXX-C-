using GameOfGeeM2.CSharp.M2Engine;

var order = new List<string>();
Wave8_039_SearchHighlighterFontLifecycle.PaintThenRestoreOnSuccess(
    () => order.Add("paint"),
    () => order.Add("restore"),
    () => order.Add("release"));
Assert(order.SequenceEqual(["paint", "restore", "release"]), "successful paint restores before freeing snapshot");

order.Clear();
var paintFailure = new ApplicationException("paint failed");
try
{
    Wave8_039_SearchHighlighterFontLifecycle.PaintThenRestoreOnSuccess(
        () => { order.Add("paint"); throw paintFailure; },
        () => order.Add("restore"),
        () => order.Add("release"));
    throw new InvalidOperationException("expected paint failure");
}
catch (ApplicationException exception) when (ReferenceEquals(exception, paintFailure))
{
}
Assert(order.SequenceEqual(["paint", "release"]), "failed paint frees snapshot without restoring font");

order.Clear();
var restoreFailure = new ApplicationException("restore failed");
try
{
    Wave8_039_SearchHighlighterFontLifecycle.PaintThenRestoreOnSuccess(
        () => order.Add("paint"),
        () => { order.Add("restore"); throw restoreFailure; },
        () => order.Add("release"));
    throw new InvalidOperationException("expected restoration failure");
}
catch (ApplicationException exception) when (ReferenceEquals(exception, restoreFailure))
{
}
Assert(order.SequenceEqual(["paint", "restore", "release"]), "snapshot is released when restoration fails");

Console.WriteLine("Wave8/039 font lifecycle checks passed.");

static void Assert(bool condition, string scenario)
{
    if (!condition) throw new InvalidOperationException(scenario);
}
