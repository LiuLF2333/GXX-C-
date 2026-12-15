using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static class Program
{
    private sealed class Host : IItemHintEditingHost
    {
        public object ItemHintTreeIdentity { get; } = new();
    }

    private static void Check(bool expected, bool actual, string message)
    {
        if (expected != actual)
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
    }

    public static void Main()
    {
        var host = new Host();
        object otherTree = new();

        // Verify every column around and across the permitted ranges. The handler
        // must overwrite the incoming var parameter even when it starts true.
        for (int column = -1; column <= 9; column++)
        {
            bool primary = true;
            TfrmGUI_vstItemHintEditing.Handle(host, host.ItemHintTreeIdentity, (nint)1, column, ref primary);
            Check(column is >= 3 and <= 5 or 7, primary, $"primary tree column {column}");

            bool secondary = true;
            TfrmGUI_vstItemHintEditing.Handle(host, otherTree, (nint)1, column, ref secondary);
            Check(column is 3 or 4, secondary, $"other tree column {column}");
        }

        foreach (object? sender in new object?[] { host.ItemHintTreeIdentity, otherTree, null })
        {
            for (int column = 0; column <= 9; column++)
            {
                bool allowed = true;
                TfrmGUI_vstItemHintEditing.Handle(host, sender, 0, column, ref allowed);
                Check(false, allowed, $"nil node rejects editing (sender/null column {column})");
            }
        }

        bool allowedWithNullSender = true;
        TfrmGUI_vstItemHintEditing.Handle(host, null, (nint)1, 3, ref allowedWithNullSender);
        Check(true, allowedWithNullSender, "non-primary sender uses secondary-tree columns");

        Console.WriteLine("Fragment 042 item-hint editing checks passed.");
    }
}
