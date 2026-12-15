using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var record = new object();
var host = new DeleteRangeHost(record);
IpSectionDeletePolicy.DeleteSelected(host);
Check(host.Events.SequenceEqual(new[] { "index", "index", "count", "index", "get-object", "index", "delete-ui", "lock", "count-ranges", "get:1", "get:0", "delete-range:0", "free", "unlock", "save" }), "IP section delete order");
host = new DeleteRangeHost(record) { Index = -1 };
IpSectionDeletePolicy.DeleteSelected(host);
Check(host.Events.SequenceEqual(new[] { "index", "save" }), "invalid selection still saves");
Console.WriteLine("Wave7/051 IP section delete checks passed.");
static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class DeleteRangeHost(object record) : IIpSectionDeleteHost
{
    public readonly List<string> Events = new();
    public int Index;
    public IIpSectionStrings Strings => new StringView(this, record);
    public IIpSectionRangeList SafeRanges => new Ranges(this, record);
    public void FreeRangeRecord(object? value) => Events.Add("free");
    public void SaveIpSectionList() => Events.Add("save");
    private sealed class StringView(DeleteRangeHost owner, object record) : IIpSectionStrings
    {
        public int ItemIndex { get { owner.Events.Add("index"); return owner.Index; } }
        public int Count { get { owner.Events.Add("count"); return 1; } }
        public object? GetObject(int index) { owner.Events.Add("get-object"); return record; }
        public void Delete(int index) => owner.Events.Add("delete-ui");
    }
    private sealed class Ranges(DeleteRangeHost owner, object record) : IIpSectionRangeList
    {
        public int Count { get { owner.Events.Add("count-ranges"); return 2; } }
        public object? Get(int index) { owner.Events.Add($"get:{index}"); return index == 0 ? record : new object(); }
        public void Delete(int index) => owner.Events.Add($"delete-range:{index}");
        public void Lock() => owner.Events.Add("lock");
        public void Unlock() => owner.Events.Add("unlock");
    }
}
