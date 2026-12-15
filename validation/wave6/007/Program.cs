using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Expect(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Expect(!HumanInfoVariableEditPolicy.TryGetChangedIndex(0, 1, out int wrongColumn) && wrongColumn == -1,
    "non-value columns do not mark the variable dirty");
Expect(!HumanInfoVariableEditPolicy.TryGetChangedIndex(1, 0, out int headerRow) && headerRow == -1,
    "header row is rejected");
Expect(HumanInfoVariableEditPolicy.TryGetChangedIndex(1, 1, out int first) && first == 0,
    "first data row maps to zero-based variable 0");
Expect(HumanInfoVariableEditPolicy.TryGetChangedIndex(1, 500, out int last) && last == 499,
    "row 500 maps to the last changed flag");
Expect(!HumanInfoVariableEditPolicy.TryGetChangedIndex(1, 501, out int beyond) && beyond == -1,
    "row beyond the 500-element changed array is ignored");

Console.WriteLine("HumanInfo variable grid row mapping checks passed.");
