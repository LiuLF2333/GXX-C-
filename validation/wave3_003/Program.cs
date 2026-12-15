using GameOfGeeM2.CSharp.M2Engine;

var tokens = SynSampleHighlighter.TokenizeLine("act SAY BREAK call delaygoto unknown_1 [@header] <arg> ;comment#1tail").ToArray();
var actualWords = tokens.Where(t => !string.IsNullOrWhiteSpace(t.Text) && t.Kind != SampleTokenKind.Comment).ToArray();
var expectedWordKinds = new[]
{
    SampleTokenKind.Key, SampleTokenKind.Key, SampleTokenKind.Jump, SampleTokenKind.Jump,
    SampleTokenKind.Jump, SampleTokenKind.Identifier, SampleTokenKind.Paragraph,
    SampleTokenKind.ParameterLabels, SampleTokenKind.Identifier
};
Assert(actualWords.Select(t => t.Kind).SequenceEqual(expectedWordKinds),
    "keyword, identifier, paragraph and labels token classes");
Assert(actualWords[6].Text == "[@header]", "paragraph token includes delimiters");
Assert(actualWords[7].Text == "<arg>", "parameter-label token includes delimiters");
Assert(tokens[^2].Text == ";comment#1", "line comment ends after #1 and includes the terminator");
Assert(actualWords[0].Attribute == SynSampleHighlighter.KeyAttribute, "reserved word style");
Assert(SynSampleHighlighter.JumpAttribute.Style == (SampleTextStyle.Underline | SampleTextStyle.Italic), "jump style");
Assert(SynSampleHighlighter.GetSampleSource() == "Sample source for: \r\nSyntax Parser/Highlighter", "sample source metadata");
Assert(SynSampleHighlighter.IsIdentChar('8') && SynSampleHighlighter.IsIdentChar('_') && !SynSampleHighlighter.IsIdentChar('-'), "identifier character set");

var scanner = new SynSampleHighlighter();
scanner.SetLine(";comment without terminator");
var first = scanner.Next();
Assert(first.Kind == SampleTokenKind.Comment && scanner.GetRange() == SampleRangeState.Line, "open line-comment range");
scanner.SetLine("act");
Assert(scanner.Next().Kind == SampleTokenKind.Key, "Delphi Next does not dispatch carried range on next line");
Assert(scanner.GetRange() == SampleRangeState.Line, "range metadata remains until an explicit close/reset");
scanner.ResetRange();
Assert(scanner.GetRange() == SampleRangeState.Unknown, "ResetRange");

var customRange = new SynSampleHighlighter();
customRange.SetRange(SampleRangeState.Paragraph);
Assert(customRange.GetRange() == SampleRangeState.Paragraph, "SetRange/GetRange roundtrip");
Assert(SynSampleHighlighter.GetKeyWords(0) == "ACT,BREAK,CALL,DEFINE,DELAYCALL,DELAYGOTO,ELSEACT,ELSESAY,GOTO,IF,OR,SAY", "keyword metadata");
Console.WriteLine("SynSampleHighlighter behavior checks passed.");

static void Assert(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException("Failed: " + label);
}
