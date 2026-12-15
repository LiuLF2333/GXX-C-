using GameOfGeeM2.CSharp.RunGate;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

Check(Wave8_069_MagicIntervalTrimPolicy.TrimDelphi(null) == string.Empty, "nil Pascal string maps to empty");
Check(Wave8_069_MagicIntervalTrimPolicy.TrimDelphi(string.Empty) == string.Empty, "empty input remains empty");
Check(Wave8_069_MagicIntervalTrimPolicy.TrimDelphi("\0\t 42\r\n") == "42", "ASCII control and space edges are trimmed");
Check(Wave8_069_MagicIntervalTrimPolicy.TrimDelphi("\u00A042\u00A0") == "\u00A042\u00A0", "NBSP is retained and makes the Delphi integer field invalid");
Check(Wave8_069_MagicIntervalTrimPolicy.TrimDelphi("\u200342\u2003") == "\u200342\u2003", "em spaces are retained");
Check(Wave8_069_MagicIntervalTrimPolicy.TrimDelphi(" 4 2 ") == "4 2", "interior spaces are retained");
Check(Wave8_069_MagicIntervalTrimPolicy.TrimDelphi("\u002042\u0020") == "42", "ordinary space edges are trimmed");

Console.WriteLine("Wave8/069 MagicIntervalUtils trim checks passed.");
