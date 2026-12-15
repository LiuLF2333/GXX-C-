using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new MoveHost();
Wave7_045_BlockAddToTemp.OnClick(null, host);
Check(host.Events.SequenceEqual(new[] { "index", "index", "count", "index", "get:1", "index", "delete:1", "lock", "copy", "remove:1.2.3.4", "unlock", "temp:1.2.3.4", "lock", "copy", "add:1.2.3.4", "unlock", "save" }), "selected block moves in source order");
host = new MoveHost { Index = -1 };
Wave7_045_BlockAddToTemp.OnClick(null, host);
Check(host.Events.SequenceEqual(new[] { "index" }), "negative selection exits after first index read");
Console.WriteLine("Wave7/045 block-to-temp checks passed.");

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class MoveHost : IWave7BlockAddToTempHost
{
    public readonly List<string> Events = new();
    public int Index = 1;
    public int ReadBlockItemIndex() { Events.Add("index"); return Index; }
    public int ReadBlockItemCount() { Events.Add("count"); return 3; }
    public string ReadBlockItem(int index) { Events.Add($"get:{index}"); return "1.2.3.4"; }
    public void DeleteBlockItem(int index) => Events.Add($"delete:{index}");
    public void LockGlobalAddressList() => Events.Add("lock");
    public string CopyAddressString(string value) { Events.Add("copy"); return value; }
    public void RemoveGlobalAddress(string value) => Events.Add($"remove:{value}");
    public void AddTempItem(string value) => Events.Add($"temp:{value}");
    public void AddGlobalAddress(string value) => Events.Add($"add:{value}");
    public void UnlockGlobalAddressList() => Events.Add("unlock");
    public void SavePermanentFilter() => Events.Add("save");
}
