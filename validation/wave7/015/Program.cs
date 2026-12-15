using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost();
object sender = new();
object node = new();

void Match(string file, string query, int expected, string caseName)
{
    host.FileName = file;
    int result = -99;
    Wave7_015_PakIncrementalSearch.Apply(sender, node, query, ref result, host);
    Check(result == expected, caseName + $" expected {expected}, got {result}");
    Check(host.Calls.SequenceEqual(new[] { "get", "lower" }), caseName + " callback order");
    host.Calls.Clear();
}

Match(@"C:\pak\Hero.PAK", "hero", 1, "path removed, extension removed, filename lowercased");
Match(@"C:\pak\Hero.PAK", "Hero", 0, "search query is not lowercased");
Match("folder.with.dot/name", "name", 1, "directory suffix is stripped before extension handling");
Match("name", "", 1, "empty query matches");
Match("archive.tar.gz", "tar", 1, "only final extension removed");
Match("archive.tar.gz", "gz", 0, "removed extension does not participate");

// Result is set before any host access; source exceptions propagate without resetting it.
host.ThrowOnGet = true;
int onReadFailure = -7;
try { Wave7_015_PakIncrementalSearch.Apply(sender, node, "x", ref onReadFailure, host); }
catch (InvalidOperationException ex) when (ex.Message == "node data failed") { }
Check(onReadFailure == 1, "result initializes before GetNodeData and remains 1 on exception");
host.ThrowOnGet = false;

host.ThrowOnLower = true;
int onLowerFailure = -7;
try { Wave7_015_PakIncrementalSearch.Apply(sender, node, "x", ref onLowerFailure, host); }
catch (InvalidOperationException ex) when (ex.Message == "lower failed") { }
Check(onLowerFailure == 1, "result remains initialized on lowercase exception");

Console.WriteLine("Wave7_015 incremental search checks passed.");

sealed class TestHost : IWave7PakIncrementalSearchHost
{
    public string FileName { get; set; } = string.Empty;
    public bool ThrowOnGet { get; set; }
    public bool ThrowOnLower { get; set; }
    public List<string> Calls { get; } = [];

    public string ReadNodeFileName(object sender, object node)
    {
        Calls.Add("get");
        if (ThrowOnGet) throw new InvalidOperationException("node data failed");
        return FileName;
    }

    public string LowerCase(string value)
    {
        Calls.Add("lower");
        if (ThrowOnLower) throw new InvalidOperationException("lower failed");
        return value.ToLowerInvariant();
    }
}


