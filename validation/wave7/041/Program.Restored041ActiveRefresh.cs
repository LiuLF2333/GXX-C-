using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new RefreshHost();
Wave7_041_ActiveRefreshPolicy.Refresh(host);
Check(host.Events.SequenceEqual(new[] { "clear", "create", "copy", "read:b", "add:b", "read:a", "add:a", "free" }), "reverse snapshot order and lifecycle");

host = new RefreshHost { ThrowOnRead = true };
try { Wave7_041_ActiveRefreshPolicy.Refresh(host); throw new Exception("Expected callback failure."); }
catch (TestException) { }
Check(!host.Events.Contains("free"), "Delphi path skips explicit free after callback failure");
Console.WriteLine("Wave7/041 active refresh checks passed.");

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class TestException : Exception;

sealed class RefreshHost : IActiveRefreshHost
{
    public readonly List<string> Events = new();
    public bool ThrowOnRead;
    private readonly Snapshot _snapshot = new();
    public void ClearActiveList() => Events.Add("clear");
    public IActiveContextSnapshot CreateContextList() { Events.Add("create"); return _snapshot; }
    public void CopyOnlineContextsInto(IActiveContextSnapshot destination) => Events.Add("copy");
    public string ReadContextStringAtOffset88(object context)
    {
        string value = (string)context;
        Events.Add($"read:{value}");
        if (ThrowOnRead) throw new TestException();
        return value;
    }
    public void AddActiveObject(string ip, object context) => Events.Add($"add:{ip}");
    public void FreeContextList(IActiveContextSnapshot snapshot) => Events.Add("free");
    private sealed class Snapshot : IActiveContextSnapshot
    {
        private readonly object[] _items = ["a", "b"];
        public int Count => _items.Length;
        public object Get(int index) => _items[index];
    }
}
