using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static class Program
{
    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static string[] VisibleNames(ViewOnlineHumanForm form)
    {
        var grid = (DataGridView)typeof(ViewOnlineHumanForm)
            .GetField("_grid", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(form)!;
        return grid.Rows.Cast<DataGridViewRow>().Select(row => (string)row.Cells[1].Value!).ToArray();
    }

    private static void SelectSort(ViewOnlineHumanForm form, int index)
    {
        var sort = (ComboBox)typeof(ViewOnlineHumanForm)
            .GetField("_sort", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(form)!;
        sort.SelectedIndex = index;
    }

    [STAThread]
    public static void Main()
    {
        var master192 = new OnlineHumanEntry("master 192", OnlineHumanKind.Player, false, 0, 0, 1, "map", 0, 0,
            LoginIp: "192.0.2.4", LocalArea: "Area C");
        var master203 = new OnlineHumanEntry("master 203", OnlineHumanKind.Player, false, 0, 0, 1, "map", 0, 0,
            LoginIp: "203.0.113.2", LocalArea: "Area A");
        var heroes = new[]
        {
            new OnlineHumanEntry("hero 192", OnlineHumanKind.Hero, false, 0, 0, 1, "map", 0, 0, Master: master192),
            new OnlineHumanEntry("masterless after 192", OnlineHumanKind.Hero, true, 0, 0, 1, "map", 0, 0),
            new OnlineHumanEntry("hero 203", OnlineHumanKind.Hero, false, 0, 0, 1, "map", 0, 0, Master: master203),
            new OnlineHumanEntry("masterless after 203", OnlineHumanKind.Hero, true, 0, 0, 1, "map", 0, 0)
        };
        var players = new[]
        {
            new OnlineHumanEntry("player 10", OnlineHumanKind.Player, false, 0, 0, 1, "map", 0, 0,
                LoginIp: "10.0.0.1", LocalArea: "Area B")
        };

        var firstMasterless = new OnlineHumanEntry("first masterless", OnlineHumanKind.Hero, true, 0, 0, 1, "map", 0, 0);
        Check(Wave9_079_OnlineHumanSortKeyCarryPolicy.IpKeys([firstMasterless]).Single() == string.Empty,
            "the first masterless hero starts with an empty IP key for each sort pass");
        Check(Wave9_079_OnlineHumanSortKeyCarryPolicy.AreaKeys([firstMasterless]).Single() == string.Empty,
            "the first masterless hero starts with an empty area key for each sort pass");

        using var form = new ViewOnlineHumanForm(new TestHost(players, heroes));
        SelectSort(form, 6);
        string[] ipOrder = VisibleNames(form);
        Check(ipOrder[0] == "player 10", "IP sort uses each player IP as its row key");
        Check(new HashSet<string>(ipOrder.Skip(1).Take(2)).SetEquals(["hero 192", "masterless after 192"]),
            "IP sort gives a masterless hero the preceding hero's IP");
        Check(new HashSet<string>(ipOrder.Skip(3).Take(2)).SetEquals(["hero 203", "masterless after 203"]),
            "IP sort carries the most recent master IP through later masterless heroes");

        SelectSort(form, 8);
        string[] areaOrder = VisibleNames(form);
        Check(new HashSet<string>(areaOrder.Take(2)).SetEquals(["hero 203", "masterless after 203"]),
            "area sort gives a masterless hero the preceding hero's area");
        Check(areaOrder[2] == "player 10", "area sort uses each player's area as its row key");
        Check(new HashSet<string>(areaOrder.Skip(3).Take(2)).SetEquals(["hero 192", "masterless after 192"]),
            "area sort carries the master area through the hero list");

        string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ViewOnlineHuman.pas"));
        int ipBranch = pas.IndexOf("    6:\r\n", StringComparison.Ordinal);
        int ipAdd = pas.IndexOf("SortList.AddObject(sIPaddr, ViewList.Objects[I]);", ipBranch, StringComparison.Ordinal);
        int areaBranch = pas.IndexOf("    8:\r\n", StringComparison.Ordinal);
        int areaAdd = pas.IndexOf("SortList.AddObject(sIPLocal, ViewList.Objects[I]);", areaBranch, StringComparison.Ordinal);
        Check(ipBranch >= 0 && ipAdd > ipBranch && !pas[ipBranch..ipAdd].Contains("else\r\n            sIPaddr :=", StringComparison.Ordinal),
            "Delphi IP sort appends the local value without resetting it for masterless heroes");
        Check(areaBranch >= 0 && areaAdd > areaBranch && !pas[areaBranch..areaAdd].Contains("else\r\n            sIPLocal :=", StringComparison.Ordinal),
            "Delphi area sort appends the local value without resetting it for masterless heroes");

        Console.WriteLine("Wave9/079 online-human form sort-key carry checks passed.");
    }
}

sealed class TestHost(OnlineHumanEntry[] players, OnlineHumanEntry[] heroes) : IViewOnlineHumanHost
{
    public IReadOnlyList<OnlineHumanEntry> GetPlayersSnapshot() => players;
    public IReadOnlyList<OnlineHumanEntry> GetHeroesSnapshot() => heroes;
    public uint TickCount => 0;
    public string GameGoldName => "gold";
    public string GamePointName => "point";
    public string PaymentPointName => "payment";
    public string GameDiamondName => "diamond";
    public string GameGirdName => "gird";
    public int OnlineUserRefreshTime { get; set; }
    public void SaveOnlineUserRefreshTime(int index) { }
    public void MakeOfflinePlayersGhostExceptSellingPlayers() { }
    public void MakeDummyPlayersGhost() { }
    public void OpenHumanInfo(object? nativeObject, IWin32Window owner, int left, int top) { }
    public string GenderName(int value) => value.ToString();
    public string JobName(int value) => value.ToString();
    public void ShowMessage(string text, string caption, MessageBoxIcon icon) { }
}
