using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var normal = new List<string>();
SearchHighlightFontLifetimePolicy.PaintAndRelease(
    () => normal.Add("paint"),
    () => normal.Add("restore"),
    () => normal.Add("release"));
Check(normal.SequenceEqual(["paint", "restore", "release"]),
    "successful paint restores the canvas font before releasing its snapshot");

var paintFailure = new List<string>();
var expectedPaintError = new InvalidOperationException("paint");
try
{
    SearchHighlightFontLifetimePolicy.PaintAndRelease(
        () => { paintFailure.Add("paint"); throw expectedPaintError; },
        () => paintFailure.Add("restore"),
        () => paintFailure.Add("release"));
    throw new InvalidOperationException("paint failure should propagate");
}
catch (InvalidOperationException ex) when (ReferenceEquals(ex, expectedPaintError)) { }
Check(paintFailure.SequenceEqual(["paint", "release"]),
    "a painting exception skips the source's success-only restore but still frees the snapshot");

var restoreFailure = new List<string>();
var expectedRestoreError = new InvalidOperationException("restore");
try
{
    SearchHighlightFontLifetimePolicy.PaintAndRelease(
        () => restoreFailure.Add("paint"),
        () => { restoreFailure.Add("restore"); throw expectedRestoreError; },
        () => restoreFailure.Add("release"));
    throw new InvalidOperationException("restore failure should propagate");
}
catch (InvalidOperationException ex) when (ReferenceEquals(ex, expectedRestoreError)) { }
Check(restoreFailure.SequenceEqual(["paint", "restore", "release"]),
    "a restore exception propagates after releasing the saved font");

Console.WriteLine("Search highlight font lifetime checks passed.");
