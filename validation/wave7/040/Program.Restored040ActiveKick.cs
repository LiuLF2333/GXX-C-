using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var context = new object();
var host = new KickHost(context) { Confirm = true };
Wave7_040_ActiveKickClick.Execute(host, "sender");
Check(host.Events.SequenceEqual(new[] { "index", "index", "count", "index", "item:0", "confirm", "index", "object:0", "disconnect", "refresh:sender" }), "confirmed disconnect order");
Check(ReferenceEquals(host.Disconnected, context), "disconnects selected context");

host = new KickHost(context) { Confirm = false };
Wave7_040_ActiveKickClick.Execute(host, null);
Check(host.Events.SequenceEqual(new[] { "index", "index", "count", "index", "item:0", "confirm" }), "cancel stops before disconnect and refresh");

host = new KickHost(context) { Index = -1 };
Wave7_040_ActiveKickClick.Execute(host, null);
Check(host.Events.SequenceEqual(new[] { "index" }), "invalid selection exits before count");
Console.WriteLine("Wave7/040 active kick checks passed.");

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }

sealed class KickHost(object context) : IActiveKickHost
{
    public readonly List<string> Events = new();
    public int Index = 0;
    public bool Confirm;
    public object? Disconnected;
    public IActiveKickList ActiveList => new KickList(this, context);
    public bool ConfirmDisconnect(string message, string caption) { Events.Add("confirm"); return Confirm; }
    public void DisconnectContext(object? value) { Events.Add("disconnect"); Disconnected = value; }
    public void RefreshActiveList(object? sender) => Events.Add($"refresh:{sender ?? "null"}");
    private sealed class KickList(KickHost owner, object context) : IActiveKickList
    {
        public int ItemIndex { get { owner.Events.Add("index"); return owner.Index; } }
        public int Count { get { owner.Events.Add("count"); return 1; } }
        public string? GetItem(int index) { owner.Events.Add($"item:{index}"); return "192.0.2.1"; }
        public object? GetObject(int index) { owner.Events.Add($"object:{index}"); return context; }
    }
}
