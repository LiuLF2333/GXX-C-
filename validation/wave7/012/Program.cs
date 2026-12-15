using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

object node = new();

// The method overwrites the caller's var parameter on every branch.
foreach (int column in new[] { int.MinValue, -1, 0, 1, 2, 4, int.MaxValue })
{
    bool allowed = true;
    Wave7_012_PakEditingPolicy.Apply(node, column, ref allowed);
    Check(!allowed, $"non-password column {column} must be denied even when Allowed starts true");
}

bool cleartextAllowed = false;
Wave7_012_PakEditingPolicy.Apply(node, 3, ref cleartextAllowed);
Check(cleartextAllowed, "column 3 is editable for a non-null node");

bool nilNodeDenied = true;
Wave7_012_PakEditingPolicy.Apply(null, 3, ref nilNodeDenied);
Check(!nilNodeDenied, "nil node is denied even in column 3");

bool nilNodeOtherColumnDenied = true;
Wave7_012_PakEditingPolicy.Apply(null, 2, ref nilNodeOtherColumnDenied);
Check(!nilNodeOtherColumnDenied, "nil node is denied for every column");

Console.WriteLine("Wave7_012 Pak editing checks passed.");
