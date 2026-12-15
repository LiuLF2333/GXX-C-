using GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new Host();
ControlIpListPolicy.Add(false, null, "ips.txt", host);
Check(host.Events.Count == 0, "cancel has no effects");

ControlIpListPolicy.Add(true, "bad", "ips.txt", host);
Check(host.Events.SequenceEqual(new[] { "validate:bad", "error:输入的地址格式错误！" }),
    "invalid address reports error before returning");

host.Events.Clear();
ControlIpListPolicy.Add(true, "1.2.3.4", "ips.txt", host);
Check(host.Events.SequenceEqual(new[]
{
    "validate:1.2.3.4", "lock", "find:1.2.3.4", "add:1.2.3.4", "visual-add:1.2.3.4", "save:ips.txt", "unlock"
}), "add persists after both list mutations while lock is held");

host.Events.Clear();
ControlIpListPolicy.Add(true, "1.2.3.4", "ips.txt", host);
Check(host.Events.SequenceEqual(new[] { "validate:1.2.3.4", "lock", "find:1.2.3.4", "unlock" }),
    "duplicate add does not update or save");

host.Events.Clear();
host.SelectedVisualIndex = 0;
ControlIpListPolicy.DeleteSelected("ips.txt", host);
Check(host.Events.SequenceEqual(new[] { "lock", "delete:0", "unlock", "visual-delete:0", "save:ips.txt" }),
    "delete saves after unlock and visual deletion");

host.Events.Clear();
host.SelectedVisualIndex = 4;
ControlIpListPolicy.DeleteSelected("ips.txt", host);
Check(host.Events.Count == 0, "out-of-range selection has no effects");

host.Events.Clear();
ControlIpListPolicy.Clear("ips.txt", host);
Check(host.Events.SequenceEqual(new[] { "lock", "clear", "unlock", "visual-clear", "save:ips.txt" }),
    "clear saves after unlock and visual clearing");

host.Events.Clear();
host.SaveThrows = true;
try { ControlIpListPolicy.Add(true, "2.3.4.5", "ips.txt", host); throw new Exception("expected save exception"); }
catch (IOException) { }
Check(host.Events.TakeLast(3).SequenceEqual(new[] { "visual-add:2.3.4.5", "save:ips.txt", "unlock" }),
    "add save exception propagates but lock is released after list mutations");

host.Events.Clear();
host.SaveThrows = true;
try { ControlIpListPolicy.Clear("ips.txt", host); throw new Exception("expected clear save exception"); }
catch (IOException) { }
Check(host.Events.SequenceEqual(new[] { "lock", "clear", "unlock", "visual-clear", "save:ips.txt" }),
    "clear save exception propagates after unlocked list updates");

Console.WriteLine("ControlIpListPolicy checks passed.");

sealed class Host : IControlIpListHost
{
    private readonly List<string> _items = [];
    public List<string> Events { get; } = [];
    public int VisualItemCount => _items.Count;
    public int SelectedVisualIndex { get; set; } = -1;
    public bool SaveThrows { get; set; }
    public bool IsValidIpv4(string address) { Events.Add("validate:" + address); return address.Contains('.'); }
    public void ShowInvalidAddressMessage(string message) => Events.Add("error:" + message);
    public void EnterListLock() => Events.Add("lock");
    public void ExitListLock() => Events.Add("unlock");
    public int FindAddressIndex(string address) { Events.Add("find:" + address); return _items.FindIndex(x => x == address); }
    public void AddAddress(string address) { Events.Add("add:" + address); _items.Add(address); }
    public void DeleteAddress(int index) { Events.Add("delete:" + index); _items.RemoveAt(index); }
    public void ClearAddresses() { Events.Add("clear"); _items.Clear(); }
    public void AddVisualAddress(string address) { Events.Add("visual-add:" + address); }
    public void DeleteVisualAddress(int index) { Events.Add("visual-delete:" + index); }
    public void ClearVisualAddresses() => Events.Add("visual-clear");
    public void SaveAddressFile(string path) { Events.Add("save:" + path); if (SaveThrows) throw new IOException("save"); }
}
