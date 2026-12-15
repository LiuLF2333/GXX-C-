using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

VerifySuccessRestoresThenReleases();
VerifyPaintFailureSkipsRestoreButReleases();
VerifyRestoreFailureStillReleases();
VerifySaveFailureDoesNotRunPaintOrRelease();
Console.WriteLine("Search highlighter font lifecycle checks passed.");

static void VerifySuccessRestoresThenReleases()
{
    var events = new List<string>();
    var font = new FakeFont();
    SearchHighlightFontLifecyclePolicy.PaintWithTemporaryFont(
        () => { events.Add("save"); return font; },
        value => { Equal(font, value, "restore receives saved font"); events.Add("restore"); },
        value => { Equal(font, value, "release receives saved font"); events.Add("release"); },
        () => events.Add("paint"));
    Sequence(["save", "paint", "restore", "release"], events, "normal path follows Delphi order");
}

static void VerifyPaintFailureSkipsRestoreButReleases()
{
    var events = new List<string>();
    var font = new FakeFont();
    var expected = new InvalidOperationException("paint failure");
    var actual = Throws<InvalidOperationException>(() =>
        SearchHighlightFontLifecyclePolicy.PaintWithTemporaryFont(
            () => { events.Add("save"); return font; },
            _ => events.Add("restore"),
            value => { Equal(font, value, "release receives saved font"); events.Add("release"); },
            () => { events.Add("paint"); throw expected; }));
    Equal(expected, actual, "paint exception propagates unchanged");
    Sequence(["save", "paint", "release"], events, "Delphi finally frees font but exception skips restore");
}

static void VerifyRestoreFailureStillReleases()
{
    var events = new List<string>();
    var expected = new InvalidOperationException("restore failure");
    var actual = Throws<InvalidOperationException>(() =>
        SearchHighlightFontLifecyclePolicy.PaintWithTemporaryFont(
            () => { events.Add("save"); return new FakeFont(); },
            _ => { events.Add("restore"); throw expected; },
            _ => events.Add("release"),
            () => events.Add("paint")));
    Equal(expected, actual, "restore exception propagates unchanged");
    Sequence(["save", "paint", "restore", "release"], events, "finally releases after restore fails");
}

static void VerifySaveFailureDoesNotRunPaintOrRelease()
{
    var events = new List<string>();
    var expected = new InvalidOperationException("font allocation failure");
    var actual = Throws<InvalidOperationException>(() =>
        SearchHighlightFontLifecyclePolicy.PaintWithTemporaryFont<FakeFont>(
            () => { events.Add("save"); throw expected; },
            _ => events.Add("restore"),
            _ => events.Add("release"),
            () => events.Add("paint")));
    Equal(expected, actual, "font allocation exception propagates unchanged");
    Sequence(["save"], events, "failed allocation leaves no resource or paint callback");
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static TException Throws<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException exception) { return exception; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

sealed class FakeFont;
