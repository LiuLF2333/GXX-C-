using GameOfGeeM2.CSharp.ClientHge;

string[] sourceLines =
[
    " \t",
    "  tip with preserved padding  ",
    "\u00A0",
    "\u2003",
    "\u0000",
    "\u0020\u001F"
];

string[] kept = DelphiProgressTipsPolicy.KeepNonBlankLines(sourceLines);
Check(kept.SequenceEqual(new[] { "  tip with preserved padding  ", "\u00A0", "\u2003" }),
    "Delphi Trim removes only code units <= U+0020 and keeps the original retained line.");
Check(DelphiProgressTipsPolicy.KeepNonBlankLines(Array.Empty<string>()).Length == 0,
    "An empty tips list remains empty.");
CheckThrows<ArgumentNullException>(() => DelphiProgressTipsPolicy.KeepNonBlankLines(null!),
    "A nil list is rejected at the policy boundary.");

Console.WriteLine("Wave8/047 Delphi progress tip filtering checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void CheckThrows<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }

    throw new InvalidOperationException(message);
}
