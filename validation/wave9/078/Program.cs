using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static SampleToken[] Scan(string? line) => SynSampleHighlighter.TokenizeLine(line).ToArray();

static void CheckToken(SampleToken token, int start, string text, SampleTokenKind kind,
    SampleTokenAttribute? attribute, string context)
{
    Check(token.Start == start, $"{context}: start {token.Start} != {start}");
    Check(token.Length == text.Length, $"{context}: length {token.Length} != {text.Length}");
    Check(token.Text == text, $"{context}: text '{token.Text}' != '{text}'");
    Check(token.Kind == kind, $"{context}: kind {token.Kind} != {kind}");
    Check(ReferenceEquals(token.Attribute, attribute), $"{context}: attribute mapping");
}

// Every generated keyword has a fixed token class, and matching is case-insensitive.
var words = new (string Word, SampleTokenKind Kind, SampleTokenAttribute Attribute)[]
{
    ("act", SampleTokenKind.Key, SynSampleHighlighter.KeyAttribute),
    ("break", SampleTokenKind.Jump, SynSampleHighlighter.JumpAttribute),
    ("call", SampleTokenKind.Jump, SynSampleHighlighter.JumpAttribute),
    ("define", SampleTokenKind.Key, SynSampleHighlighter.KeyAttribute),
    ("delaycall", SampleTokenKind.Jump, SynSampleHighlighter.JumpAttribute),
    ("delaygoto", SampleTokenKind.Jump, SynSampleHighlighter.JumpAttribute),
    ("elseact", SampleTokenKind.Key, SynSampleHighlighter.KeyAttribute),
    ("elsesay", SampleTokenKind.Key, SynSampleHighlighter.KeyAttribute),
    ("goto", SampleTokenKind.Jump, SynSampleHighlighter.JumpAttribute),
    ("if", SampleTokenKind.Key, SynSampleHighlighter.KeyAttribute),
    ("or", SampleTokenKind.Key, SynSampleHighlighter.KeyAttribute),
    ("say", SampleTokenKind.Key, SynSampleHighlighter.KeyAttribute)
};
var keywordLine = string.Join(' ', words.Select(w => w.Word.ToUpperInvariant()));
var keywordTokens = Scan(keywordLine);
Check(keywordTokens.Length == words.Length * 2 - 1, "all twelve keywords produce alternating words and spaces");
var cursor = 0;
var keywordOffset = 0;
for (var i = 0; i < words.Length; i++)
{
    var (word, kind, attribute) = words[i];
    CheckToken(keywordTokens[cursor++], keywordOffset, word.ToUpperInvariant(), kind, attribute, $"keyword {word}");
    keywordOffset += word.Length;
    if (i < words.Length - 1)
    {
        CheckToken(keywordTokens[cursor++], keywordOffset, " ", SampleTokenKind.Unknown,
            SynSampleHighlighter.IdentifierAttribute, "keyword separator");
        keywordOffset++;
    }
}
Check(SynSampleHighlighter.GetKeyWords(0) == "ACT,BREAK,CALL,DEFINE,DELAYCALL,DELAYGOTO,ELSEACT,ELSESAY,GOTO,IF,OR,SAY",
    "keyword metadata retains generated order");
Check(SynSampleHighlighter.GetKeyWords(-1) == SynSampleHighlighter.GetKeyWords(99),
    "keyword metadata does not depend on token kind");
Check(SynSampleHighlighter.LanguageName == "Delphi/C++ Builder Form Definitions" &&
    SynSampleHighlighter.FriendlyLanguageName == SynSampleHighlighter.LanguageName &&
    SynSampleHighlighter.DefaultFilter == "All files (*.*)|*.*", "language and filter metadata");

// Identifier continuation includes digits, while a digit cannot start an identifier.
var identifiers = Scan("_alpha9 123abc x-y");
Check(identifiers.Length == 10, "identifier and punctuation scan emits every exact token");
CheckToken(identifiers[0], 0, "_alpha9", SampleTokenKind.Identifier, SynSampleHighlighter.IdentifierAttribute, "identifier");
CheckToken(identifiers[1], 7, " ", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "space");
CheckToken(identifiers[2], 8, "1", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "digit start 1");
CheckToken(identifiers[3], 9, "2", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "digit start 2");
CheckToken(identifiers[4], 10, "3", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "digit start 3");
CheckToken(identifiers[5], 11, "abc", SampleTokenKind.Identifier, SynSampleHighlighter.IdentifierAttribute, "identifier after digits");
CheckToken(identifiers[6], 14, " ", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "second space");
CheckToken(identifiers[7], 15, "x", SampleTokenKind.Identifier, SynSampleHighlighter.IdentifierAttribute, "identifier before punctuation");
CheckToken(identifiers[8], 16, "-", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "unknown punctuation");
CheckToken(identifiers[9], 17, "y", SampleTokenKind.Identifier, SynSampleHighlighter.IdentifierAttribute, "identifier after punctuation");

// Delimiter scanners include their closing marker when present, stop at the first
// marker, and retain range state when the marker is absent from the line.
var delimited = Scan("[@a]tail <x>rest ;comment#1after");
Check(delimited.Length == 8, "paragraph, labels, and comment leave exact trailing tokens");
CheckToken(delimited[0], 0, "[@a]", SampleTokenKind.Paragraph, SynSampleHighlighter.ParagraphAttribute, "paragraph");
CheckToken(delimited[1], 4, "tail", SampleTokenKind.Identifier, SynSampleHighlighter.IdentifierAttribute, "paragraph trailing text");
CheckToken(delimited[2], 8, " ", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "paragraph separator");
CheckToken(delimited[3], 9, "<x>", SampleTokenKind.ParameterLabels, SynSampleHighlighter.ParameterLabelsAttribute, "parameter labels");
CheckToken(delimited[4], 12, "rest", SampleTokenKind.Identifier, SynSampleHighlighter.IdentifierAttribute, "labels trailing text");
CheckToken(delimited[5], 16, " ", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "comment separator");
CheckToken(delimited[6], 17, ";comment#1", SampleTokenKind.Comment, SynSampleHighlighter.CommentAttribute, "delimited comment");
CheckToken(delimited[7], 27, "after", SampleTokenKind.Identifier, SynSampleHighlighter.IdentifierAttribute, "comment trailing text");

var comment = Scan(";comment#1after");
Check(comment.Length == 2, "comment leaves text after its terminator");
CheckToken(comment[0], 0, ";comment#1", SampleTokenKind.Comment, SynSampleHighlighter.CommentAttribute, "comment including terminator");
CheckToken(comment[1], 10, "after", SampleTokenKind.Identifier, SynSampleHighlighter.IdentifierAttribute, "comment trailing text");
Check(Scan("[plain")[0] is { Text: "[", Kind: SampleTokenKind.Identifier, Attribute: not null },
    "plain opening bracket emits the generated identifier token");
Check(Scan("[@unfinished")[0] is { Text: "[@unfinished", Kind: SampleTokenKind.Paragraph },
    "unterminated paragraph consumes to end of line");
Check(Scan("<unfinished")[0] is { Text: "<unfinished", Kind: SampleTokenKind.ParameterLabels },
    "unterminated labels consume to end of line");
Check(Scan(";unfinished")[0] is { Text: ";unfinished", Kind: SampleTokenKind.Comment },
    "unterminated comment consumes to end of line");

// CRLF is one unknown token; LF and CR are unknown tokens individually.
var endings = Scan("a\r\nb\nc\rd");
Check(endings.Length == 7, "line endings preserve token boundaries");
CheckToken(endings[1], 1, "\r\n", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "CRLF");
CheckToken(endings[3], 4, "\n", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "LF");
CheckToken(endings[5], 6, "\r", SampleTokenKind.Unknown, SynSampleHighlighter.IdentifierAttribute, "CR");

// Range is metadata: Next dispatches from the current line's first character,
// while in-line closing markers alone return it to Unknown.
var scanner = new SynSampleHighlighter();
Check(scanner.GetRange() == SampleRangeState.Unknown, "range starts as Unknown");
scanner.SetLine(";unterminated");
Check(scanner.CurrentToken is { Start: 0, Length: 0, Text: "", Kind: SampleTokenKind.Null, Attribute: null },
    "SetLine resets the current token");
Check(scanner.Next() is { Kind: SampleTokenKind.Comment, Start: 0, Length: 13 }, "unterminated comment token");
Check(scanner.GetRange() == SampleRangeState.Line, "comment opens line range");
scanner.SetLine("#1 act");
Check(scanner.CurrentToken is { Start: 0, Length: 0, Kind: SampleTokenKind.Null }, "SetLine resets the current token after a scan");
Check(scanner.Next() is { Kind: SampleTokenKind.Unknown, Text: "#" }, "carried line range does not consume next line");
Check(scanner.GetRange() == SampleRangeState.Line, "range persists across SetLine");
scanner.SetLine(";x#1tail");
Check(scanner.Next() is { Kind: SampleTokenKind.Comment, Text: ";x#1" }, "comment terminator closes within the line");
Check(scanner.GetRange() == SampleRangeState.Unknown, "comment terminator clears range");
scanner.SetLine("[@open");
Check(scanner.Next().Kind == SampleTokenKind.Paragraph, "paragraph token");
Check(scanner.GetRange() == SampleRangeState.Paragraph, "unterminated paragraph opens range");
scanner.SetLine("[@close]");
scanner.Next();
Check(scanner.GetRange() == SampleRangeState.Unknown, "paragraph terminator clears range");
scanner.SetLine("<open");
Check(scanner.Next().Kind == SampleTokenKind.ParameterLabels, "labels token");
Check(scanner.GetRange() == SampleRangeState.ParameterLabels, "unterminated labels open range");
scanner.SetLine("<close>");
scanner.Next();
Check(scanner.GetRange() == SampleRangeState.Unknown, "labels terminator clears range");
scanner.SetRange(SampleRangeState.Line);
Check(scanner.GetRange() == SampleRangeState.Line, "SetRange/GetRange roundtrip");
scanner.ResetRange();
Check(scanner.GetRange() == SampleRangeState.Unknown, "ResetRange returns to Unknown");

Check(SynSampleHighlighter.CommentAttribute is { Name: "Comment", Style: SampleTextStyle.Italic, Foreground: "Green" },
    "comment attribute metadata");
Check(SynSampleHighlighter.IdentifierAttribute is { Name: "Identifier", Style: SampleTextStyle.None },
    "identifier attribute metadata");
Check(SynSampleHighlighter.JumpAttribute is
    { Name: "Jump", Style: SampleTextStyle.Underline | SampleTextStyle.Italic, Foreground: "Blue", Background: "Silver" },
    "jump attribute metadata");
Check(SynSampleHighlighter.KeyAttribute is { Name: "ReservedWord", Foreground: "Blue" }, "key attribute metadata");
Check(SynSampleHighlighter.ParagraphAttribute is { Name: "Paragraph", Foreground: "#008000FF" }, "paragraph attribute metadata");
Check(SynSampleHighlighter.ParameterLabelsAttribute is { Name: "ParameterLabels", Foreground: "Teal" },
    "parameter-label attribute metadata");
Check(SynSampleHighlighter.GetSampleSource() == "Sample source for: \r\nSyntax Parser/Highlighter", "sample source metadata");
foreach (char value in "_0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ")
    Check(SynSampleHighlighter.IsIdentChar(value), $"identifier continuation accepts '{value}'");
foreach (char value in "- .;[]<>\t")
    Check(!SynSampleHighlighter.IsIdentChar(value), $"identifier continuation rejects '{value}'");

var empty = new SynSampleHighlighter();
empty.SetLine(string.Empty);
Check(empty.GetEol(), "empty line is at EOL");
Check(empty.Next() is { Start: 0, Length: 0, Text: "", Kind: SampleTokenKind.Null, Attribute: null },
    "Next exposes terminal null token");
Check(empty.GetEol(), "terminal null does not move beyond EOL");
empty.SetLine("x");
Check(!empty.GetEol(), "nonempty line starts before EOL");
Check(empty.Next() is { Text: "x", Kind: SampleTokenKind.Identifier }, "nonempty token");
Check(empty.GetEol(), "scanner reaches EOL after final token");
Check(!SynSampleHighlighter.TokenizeLine(null).Any(), "nil input maps to an empty token sequence");

Console.WriteLine("Wave9/078 SynSampleHighlighter strict compatibility checks passed.");
