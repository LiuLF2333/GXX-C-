using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var ordinary = Wave8_096_FilterListTokenPolicy.ParseFilterLine("  bad\tgood\textra");
Check(ordinary.Message == "  bad" && ordinary.Replacement == "good", "normal tab fields and ignored extra fields");

var leadingDelimiters = Wave8_096_FilterListTokenPolicy.ParseFilterLine("\t\tword\t\treplacement");
Check(leadingDelimiters.Message == "word" && leadingDelimiters.Replacement == "replacement", "leading delimiters are skipped");

var allSeparators = Wave8_096_FilterListTokenPolicy.ParseFilterLine("\t\t");
Check(allSeparators.Message == "\t\t" && allSeparators.Replacement == string.Empty,
    "Delphi GetValidStr3 retains the entire source when it contains only delimiters");

var onlyReplacementSeparators = Wave8_096_FilterListTokenPolicy.ParseFilterLine("word\t\t");
Check(onlyReplacementSeparators.Message == "word" && onlyReplacementSeparators.Replacement == "\t",
    "second GetValidStr3 retains an all-delimiter suffix");

var empty = Wave8_096_FilterListTokenPolicy.ParseFilterLine(string.Empty);
Check(empty.Message == string.Empty && empty.Replacement == string.Empty, "empty line fields");

Console.WriteLine("Wave8/096 FilterTexts token compatibility checks passed.");
