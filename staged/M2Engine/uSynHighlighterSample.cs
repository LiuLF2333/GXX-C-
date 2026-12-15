// C# port of the active SynGen script highlighter used by fTxtEditor.pas.
// It keeps the generated scanner's token boundaries and its existing range
// bookkeeping behavior, without depending on the third-party SynEdit control.

namespace GameOfGeeM2.CSharp.M2Engine;

public enum SampleTokenKind
{
    Comment,
    Identifier,
    Jump,
    Key,
    Null,
    Paragraph,
    ParameterLabels,
    Unknown
}

public enum SampleRangeState
{
    Unknown,
    Line,
    Paragraph,
    ParameterLabels
}

[Flags]
public enum SampleTextStyle
{
    None = 0,
    Italic = 1,
    Underline = 2
}

public sealed record SampleTokenAttribute(string Name, SampleTextStyle Style = SampleTextStyle.None,
    string? Foreground = null, string? Background = null);

public readonly record struct SampleToken(int Start, int Length, string Text, SampleTokenKind Kind,
    SampleTokenAttribute? Attribute);

/// <summary>
/// Tokenizes the custom game script syntax. Set one line at a time and call
/// <see cref="Next"/> until <see cref="GetEol"/> becomes true.
/// </summary>
public sealed class SynSampleHighlighter
{
    public const string LanguageName = "Delphi/C++ Builder Form Definitions";
    public const string FriendlyLanguageName = "Delphi/C++ Builder Form Definitions";
    public const string DefaultFilter = "All files (*.*)|*.*";
    public const string KeyWords = "ACT,BREAK,CALL,DEFINE,DELAYCALL,DELAYGOTO,ELSEACT,ELSESAY,GOTO,IF,OR,SAY";

    private static readonly HashSet<string> JumpWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "break", "call", "delaycall", "delaygoto", "goto"
    };
    private static readonly HashSet<string> KeyWordsSet = new(StringComparer.OrdinalIgnoreCase)
    {
        "act", "define", "elseact", "elsesay", "if", "or", "say"
    };

    public static SampleTokenAttribute CommentAttribute { get; } =
        new("Comment", SampleTextStyle.Italic, "Green");
    public static SampleTokenAttribute IdentifierAttribute { get; } = new("Identifier");
    public static SampleTokenAttribute JumpAttribute { get; } =
        new("Jump", SampleTextStyle.Underline | SampleTextStyle.Italic, "Blue", "Silver");
    public static SampleTokenAttribute KeyAttribute { get; } = new("ReservedWord", Foreground: "Blue");
    public static SampleTokenAttribute ParagraphAttribute { get; } = new("Paragraph", Foreground: "#008000FF");
    public static SampleTokenAttribute ParameterLabelsAttribute { get; } = new("ParameterLabels", Foreground: "Teal");

    private string _line = string.Empty;
    private int _position;

    public SampleRangeState Range { get; private set; }
    public SampleToken CurrentToken { get; private set; }

    public void SetLine(string? line)
    {
        _line = line ?? string.Empty;
        _position = 0;
        CurrentToken = new SampleToken(0, 0, string.Empty, SampleTokenKind.Null, null);
    }

    public void ResetRange() => Range = SampleRangeState.Unknown;
    public void SetRange(SampleRangeState state) => Range = state;
    public SampleRangeState GetRange() => Range;
    public bool GetEol() => _position >= _line.Length;

    public static bool IsIdentChar(char value) =>
        value is '_' or (>= '0' and <= '9') or (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');

    public static string GetSampleSource() => "Sample source for: \r\nSyntax Parser/Highlighter";
    public static string GetKeyWords(int tokenKind) => KeyWords;

    /// <summary>Advances one token, including a terminal Null token at EOL.</summary>
    public SampleToken Next()
    {
        var start = _position;
        if (_position >= _line.Length)
        {
            CurrentToken = new SampleToken(start, 0, string.Empty, SampleTokenKind.Null, null);
            return CurrentToken;
        }

        SampleTokenKind kind;
        var current = _line[_position];
        switch (current)
        {
            case '\r':
                _position++;
                if (_position < _line.Length && _line[_position] == '\n') _position++;
                kind = SampleTokenKind.Unknown;
                break;
            case '\n':
                _position++;
                kind = SampleTokenKind.Unknown;
                break;
            case ';':
                _position++;
                Range = SampleRangeState.Line;
                ScanUntilLineCommentEnd();
                kind = SampleTokenKind.Comment;
                break;
            case '[' when _position + 1 < _line.Length && _line[_position + 1] == '@':
                _position += 2;
                Range = SampleRangeState.Paragraph;
                ScanUntilParagraphEnd();
                kind = SampleTokenKind.Paragraph;
                break;
            case '[':
                _position++;
                kind = SampleTokenKind.Identifier; // ParagraphOpenProc's non-[@ branch.
                break;
            case '<':
                _position++;
                Range = SampleRangeState.ParameterLabels;
                ScanUntilParameterLabelsEnd();
                kind = SampleTokenKind.ParameterLabels;
                break;
            default:
                if (IsIdentStart(current))
                {
                    _position++;
                    while (_position < _line.Length && IsIdentChar(_line[_position])) _position++;
                    var word = _line[start.._position];
                    kind = JumpWords.Contains(word) ? SampleTokenKind.Jump :
                        KeyWordsSet.Contains(word) ? SampleTokenKind.Key : SampleTokenKind.Identifier;
                }
                else
                {
                    _position++;
                    kind = SampleTokenKind.Unknown;
                }
                break;
        }

        var text = _line[start.._position];
        CurrentToken = new SampleToken(start, _position - start, text, kind, GetAttribute(kind));
        return CurrentToken;
    }

    public static IEnumerable<SampleToken> TokenizeLine(string? line)
    {
        var lexer = new SynSampleHighlighter();
        lexer.SetLine(line);
        while (!lexer.GetEol()) yield return lexer.Next();
    }

    private void ScanUntilLineCommentEnd()
    {
        while (_position < _line.Length)
        {
            if (_line[_position] == '#' && _position + 1 < _line.Length && _line[_position + 1] == '1')
            {
                _position += 2;
                Range = SampleRangeState.Unknown;
                break;
            }
            _position++;
        }
    }

    private void ScanUntilParagraphEnd()
    {
        while (_position < _line.Length)
        {
            if (_line[_position] == ']')
            {
                _position++;
                Range = SampleRangeState.Unknown;
                break;
            }
            _position++;
        }
    }

    private void ScanUntilParameterLabelsEnd()
    {
        while (_position < _line.Length)
        {
            if (_line[_position] == '>')
            {
                _position++;
                Range = SampleRangeState.Unknown;
                break;
            }
            _position++;
        }
    }

    private static bool IsIdentStart(char value) =>
        value is '_' or (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');

    private static SampleTokenAttribute? GetAttribute(SampleTokenKind kind) => kind switch
    {
        SampleTokenKind.Comment => CommentAttribute,
        SampleTokenKind.Identifier or SampleTokenKind.Unknown => IdentifierAttribute,
        SampleTokenKind.Jump => JumpAttribute,
        SampleTokenKind.Key => KeyAttribute,
        SampleTokenKind.Paragraph => ParagraphAttribute,
        SampleTokenKind.ParameterLabels => ParameterLabelsAttribute,
        _ => null
    };
}
