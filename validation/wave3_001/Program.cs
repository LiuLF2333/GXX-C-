using GameOfGeeM2.CSharp.M2Engine;

internal static class Program
{
    private static void Main()
    {
        var engine = new FakeSearchEngine("needle", [new(2, 3), new(5, 3)]);
        var editor = new FakeEditor(engine, ["xneedley", "not searched"], new(2, 1));
        using var plugin = new TSearchTextHightlighterSynEditPlugin(editor)
        {
            Attribute = { Background = 0x00FFFF00, Foreground = 0x00000000 }
        };
        var canvas = new FakeCanvas();

        plugin.AfterPaint(canvas, new SearchPixelRect(0, 0, 100, 100), 1, 1);
        Assert(engine.FindCalls == 1, "only visible lines searched");
        Assert(canvas.Rectangles.SequenceEqual([new SearchPixelRect(50, 5, 74, 25)]), "block-begin match skipped");
        Assert(canvas.Texts.SequenceEqual([("dle", new SearchPixelRect(50, 5, 74, 25), 50, 5)]), "one-based substring and pixel draw");
        Assert(canvas.Brush == (0x00FFFF00, true) && canvas.Pen == (0x00000000, true), "attribute colors applied");
        Assert(canvas.SavedFonts == 1 && canvas.RestoredFonts == 1 && canvas.ReleasedFonts == 1, "font restored and snapshot released after successful paint");

        var byteMetricEditor = new FakeEditor(new FakeSearchEngine("你", [new(1, 1)]), ["你"], new(99, 99));
        using var ansiPlugin = new TSearchTextHightlighterSynEditPlugin(byteMetricEditor, _ => 2);
        var ansiCanvas = new FakeCanvas();
        ansiPlugin.AfterPaint(ansiCanvas, default, 1, 1);
        Assert(ansiCanvas.Rectangles.Single() == new SearchPixelRect(10, 5, 26, 25), "injected legacy byte width");

        var emptyEngine = new FakeSearchEngine("", []);
        var emptyCanvas = new FakeCanvas();
        using var emptyPlugin = new TSearchTextHightlighterSynEditPlugin(new FakeEditor(emptyEngine, ["line"], default));
        emptyPlugin.AfterPaint(emptyCanvas, default, 1, 1);
        Assert(emptyEngine.FindCalls == 0 && emptyCanvas.SavedFonts == 0, "empty pattern no-op");

        var noEngineCanvas = new FakeCanvas();
        using var noEnginePlugin = new TSearchTextHightlighterSynEditPlugin(new FakeEditor(null, ["line"], default));
        noEnginePlugin.AfterPaint(noEngineCanvas, default, 1, 1);
        Assert(noEngineCanvas.SavedFonts == 0, "missing engine no-op");

        var throwingEditor = new FakeEditor(new FakeSearchEngine("x", [new(1, 1)]), ["x"], default) { ThrowOnDisplay = true };
        var throwingCanvas = new FakeCanvas();
        using var throwingPlugin = new TSearchTextHightlighterSynEditPlugin(throwingEditor);
        try
        {
            throwingPlugin.AfterPaint(throwingCanvas, default, 1, 1);
            throw new InvalidOperationException("expected coordinate failure");
        }
        catch (ApplicationException) { }
        Assert(throwingCanvas.RestoredFonts == 0 && throwingCanvas.ReleasedFonts == 1,
            "paint exception skips font restoration but releases the saved-font snapshot");
        Console.WriteLine("search highlighter smoke checks passed");
    }

    private static void Assert(bool condition, string scenario)
    {
        if (!condition) throw new InvalidOperationException(scenario);
    }

    private sealed class FakeSearchEngine(string pattern, IReadOnlyList<SearchHighlightMatch> matches) : ITextSearchEngine
    {
        public string Pattern { get; } = pattern;
        public int FindCalls { get; private set; }
        public IReadOnlyList<SearchHighlightMatch> FindAll(string lineText) { FindCalls++; return matches; }
    }

    private sealed class FakeEditor(ITextSearchEngine? engine, IReadOnlyList<string> lines, SearchBufferCoord blockBegin) : ISearchHighlightEditor
    {
        public ITextSearchEngine? SearchEngine { get; } = engine;
        public SearchBufferCoord BlockBegin { get; } = blockBegin;
        public int CharWidth => 8;
        public int LineHeight => 20;
        public bool ThrowOnDisplay { get; init; }
        public string GetLine(int zeroBasedLineIndex) => lines[zeroBasedLineIndex];
        public SearchBufferCoord BufferToDisplayPos(SearchBufferCoord bufferCoord) => bufferCoord;
        public SearchPixelPoint RowColumnToPixels(SearchBufferCoord displayCoord)
        {
            if (ThrowOnDisplay) throw new ApplicationException("display conversion failed");
            return new SearchPixelPoint(displayCoord.X * 10, displayCoord.Y * 5);
        }
    }

    private sealed class FakeCanvas : ISearchHighlightCanvas
    {
        public int SavedFonts { get; private set; }
        public int RestoredFonts { get; private set; }
        public int ReleasedFonts { get; private set; }
        public (int? Color, bool Solid) Brush { get; private set; }
        public (int? Color, bool Solid) Pen { get; private set; }
        public List<SearchPixelRect> Rectangles { get; } = [];
        public List<(string Text, SearchPixelRect Rect, int X, int Y)> Texts { get; } = [];
        public IDisposable SaveFont() { SavedFonts++; return new FontSnapshot(() => ReleasedFonts++); }
        public void RestoreFont(IDisposable savedFont) => RestoredFonts++;
        public void SetBrush(int? color, bool solid) => Brush = (color, solid);
        public void SetPen(int? color, bool solid) => Pen = (color, solid);
        public void FillRectangle(SearchPixelRect rectangle) => Rectangles.Add(rectangle);
        public void DrawText(string text, SearchPixelRect clipRectangle, int x, int y) => Texts.Add((text, clipRectangle, x, y));

        private sealed class FontSnapshot(Action release) : IDisposable
        {
            public void Dispose() => release();
        }
    }
}
