// Port of M2Engine/plgSearchHighlighter.pas.
// Search semantics and editor/canvas primitives are host contracts: this file
// does not emulate SynEdit, but performs the original match-to-pixel painting.

namespace GameOfGeeM2.CSharp.M2Engine;

public readonly record struct SearchBufferCoord(int X, int Y);
public readonly record struct SearchPixelPoint(int X, int Y);
public readonly record struct SearchPixelRect(int Left, int Top, int Right, int Bottom);
public readonly record struct SearchHighlightMatch(int StartColumn, int Length);

/// <summary>Colors are nullable; null represents Delphi clNone.</summary>
public sealed class SearchHighlightAttribute : IDisposable
{
    public string Name => "SearchText";
    public string FriendlyName => "Search Text Highlighter";
    public int? Foreground { get; set; }
    public int? Background { get; set; }
    public void Dispose() { }
}

public interface ITextSearchEngine
{
    string Pattern { get; }

    /// <summary>
    /// Returns all matches using Delphi SynEdit's one-based buffer columns and
    /// the corresponding result lengths, in the engine's own search order.
    /// </summary>
    IReadOnlyList<SearchHighlightMatch> FindAll(string lineText);
}

public interface ISearchHighlightEditor
{
    ITextSearchEngine? SearchEngine { get; }
    SearchBufferCoord BlockBegin { get; }
    string GetLine(int zeroBasedLineIndex);
    SearchBufferCoord BufferToDisplayPos(SearchBufferCoord bufferCoord);
    SearchPixelPoint RowColumnToPixels(SearchBufferCoord displayCoord);
    int CharWidth { get; }
    int LineHeight { get; }
}

public interface ISearchHighlightCanvas
{
    /// <summary>Capture the font state that the source handler restores after successful painting.</summary>
    IDisposable SaveFont();
    void RestoreFont(IDisposable savedFont);
    void SetBrush(int? color, bool solid);
    void SetPen(int? color, bool solid);
    void FillRectangle(SearchPixelRect rectangle);
    void DrawText(string text, SearchPixelRect clipRectangle, int x, int y);
}

/// <summary>
/// Search result painter corresponding to TSynEditPlugin.AfterPaint. It relies on
/// the host's search engine for case/options/regex semantics and on the editor for
/// wrapped-line coordinate conversion.
/// </summary>
public sealed class TSearchTextHightlighterSynEditPlugin : IDisposable
{
    private bool _disposed;
    private readonly Func<string, int> _legacyAnsiLength;

    /// <param name="legacyAnsiLength">
    /// Returns Delphi AnsiString.Length for rendered text. Supply the active Delphi
    /// ANSI code-page byte count when non-ASCII width must match; the default counts
    /// UTF-16 code units, which is suitable for ASCII and Unicode-aware hosts.
    /// </param>
    public TSearchTextHightlighterSynEditPlugin(ISearchHighlightEditor editor, Func<string, int>? legacyAnsiLength = null)
    {
        Editor = editor ?? throw new ArgumentNullException(nameof(editor));
        _legacyAnsiLength = legacyAnsiLength ?? (text => text.Length);
        Attribute = new SearchHighlightAttribute();
    }

    public ISearchHighlightEditor Editor { get; }
    public SearchHighlightAttribute Attribute { get; set; }

    /// <summary>Paints the visible editor lines in inclusive, one-based SynEdit coordinates.</summary>
    public void AfterPaint(ISearchHighlightCanvas canvas, SearchPixelRect clip, int firstLine, int lastLine)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(canvas);

        var search = Editor.SearchEngine;
        if (search is null || string.IsNullOrEmpty(search.Pattern))
            return;

        var oldFont = canvas.SaveFont();
        try
        {
            var attribute = Attribute ?? throw new InvalidOperationException("Search highlight attributes are unavailable.");
            canvas.SetBrush(attribute.Background, solid: attribute.Background.HasValue);
            canvas.SetPen(attribute.Foreground, solid: attribute.Foreground.HasValue);

            for (var lineNumber = firstLine; lineNumber <= lastLine; lineNumber++)
            {
                var lineText = Editor.GetLine(lineNumber - 1);
                var matches = search.FindAll(lineText);
                foreach (var match in matches)
                {
                    var currentCoord = new SearchBufferCoord(match.StartColumn, lineNumber);
                    // Preserve the source's special case for the match at BlockBegin.
                    if (currentCoord == Editor.BlockBegin)
                        continue;

                    var resultText = CopyDelphiSubstring(lineText, match.StartColumn, match.Length);
                    var displayCoord = Editor.BufferToDisplayPos(currentCoord);
                    var point = Editor.RowColumnToPixels(displayCoord);
                    var width = unchecked(Editor.CharWidth * _legacyAnsiLength(resultText));
                    var rectangle = new SearchPixelRect(point.X, point.Y,
                        unchecked(point.X + width), unchecked(point.Y + Editor.LineHeight));
                    canvas.FillRectangle(rectangle);
                    canvas.DrawText(resultText, rectangle, point.X, point.Y);
                }
            }

            // The Delphi handler restores the font after a successful paint body.
            // If painting throws, it skips this restore and only frees the snapshot.
            canvas.RestoreFont(oldFont);
        }
        finally
        {
            oldFont.Dispose();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Attribute?.Dispose();
    }

    private static string CopyDelphiSubstring(string line, int oneBasedStart, int length)
    {
        if (oneBasedStart < 1 || length <= 0 || oneBasedStart > line.Length)
            return string.Empty;
        return line.Substring(oneBasedStart - 1, Math.Min(length, line.Length - oneBasedStart + 1));
    }
}
