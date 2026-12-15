using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new SortHost();
BlockListSortClickPolicy.Apply(new object(), host);
Check(host.Value && host.Sets == 1, "sorted set once and sender ignored");
Console.WriteLine("Wave7/049 block sort checks passed.");
static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class SortHost : IBlockListSortHost
{
    private bool _value;
    public int Sets;
    public bool Value => _value;
    public bool BlockListSorted { set { Sets++; _value = value; } }
}
