using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool ok, string msg) { if (!ok) throw new InvalidOperationException(msg); }
var host = new Host { HasSelf = true, Decoded = "gold\rpoint\rgold2\rdiamond\rgird\rtail" };
ClMainMoneyMessagePolicy.ProcessGameGoldName(new(9, -1, 2, "encoded"), host);
Check(host.Events.SequenceEqual(new[] { "decode:encoded", "names:gold,point,gold2,diamond,gird", "shop", "self:9,196607", "ability", "refresh" }), "game gold order and MakeLong");
Check(host.Decoded == "gold\rpoint\rgold2\rdiamond\rgird\rtail", "decode source retained");
host = new Host { HasSelf = false, Decoded = "D\rG\rC" };
ClMainMoneyMessagePolicy.ProcessNewGamePointName(new(7, 0xFFFF, 1, "x"), host);
Check(host.Events.SequenceEqual(new[] { "decode:x", "newnames:D,G,C", "values:7,131071", "ability", "refresh" }), "new point order");
host = new Host { HasSelf = false, Decoded = "unused" };
ClMainMoneyMessagePolicy.ProcessGameGoldName(new(3, 1, 2, ""), host);
Check(host.Events.SequenceEqual(new[] { "ability", "refresh" }), "empty data skips decode and names");
Console.WriteLine("ClMainWave6_101 checks passed.");
sealed class Host : IClientMoneyMessageHost
{
    public bool HasSelf { get; set; }
    public string Decoded { get; set; } = "";
    public List<string> Events { get; } = [];
    string IClientMoneyMessageHost.Decode(string encoded) { Events.Add("decode:" + encoded); return Decoded; }
    public void SetMoneyNames(string a,string b,string c,string d,string e)=>Events.Add($"names:{a},{b},{c},{d},{e}");
    public void SetNewPointNames(string a,string b,string c)=>Events.Add($"newnames:{a},{b},{c}");
    public void SetSelfBalances(int a,int b)=>Events.Add($"self:{a},{b}");
    public void SetDiamondAndGird(int a,int b)=>Events.Add($"values:{a},{b}");
    public void UpdateShopMoneyInfo()=>Events.Add("shop");
    public void MySelfAbilityChanged()=>Events.Add("ability");
    public void RefreshAbilityPanel()=>Events.Add("refresh");
}

