using GameOfGeeM2.CSharp.DBServer;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var host = new TestHost();
        host.Routes[0].SelectGateIP = "10.0.0.1";
        host.Routes[0].GateCount = 2;
        host.Routes[0].EnabledRunGate2List = true;
        host.Routes[0].GameGateDisconnectCount = 6;
        host.Routes[0].GameGateIP[0] = "10.0.1.1";
        host.Routes[0].GameGatePort[0] = 7000;
        host.Routes[0].GameGateIP[1] = "10.0.1.2";
        host.Routes[0].GameGatePort[1] = 7001;
        host.Routes[0].GameGateDBPort[0] = 5301;
        host.Routes[0].GameGateConnectTick[0] = 12345;
        host.Routes[1].SelectGateIP = "10.0.0.2";
        host.Routes[1].GateCount = 1;
        using var form = new TfrmRouteManage(host);
        form.RefreshRoutes();
        form.Show();
        Application.DoEvents();
        Assert(form.RouteList.Items.Count == 2, "visible prefix stops at first empty slot");
        Assert(form.RouteList.Items[0].SubItems[3].Text == " 10.0.1.1:7000  10.0.1.2:7001 ", "gate cell formatting");
        Assert(!form.EditButton.Enabled && !form.DeleteButton.Enabled, "initial selection disabled");
        form.RouteList.Items[1].Selected = true;
        form.EditSelectedRoute();
        Assert(host.LastEditedIndex == 1 && host.LastEditMode, "edit sends selected route and edit mode");
        form.RouteList.Items[1].Selected = false;
        form.RouteList.Items[0].Selected = true;
        form.DeleteSelectedRoute();
        Assert(host.Routes[0].GateCount == 0 && host.Routes[0].SelectGateIP == "", "delete clears active route fields");
        Assert(host.Routes[0].GameGatePort.All(p => p == 0), "delete clears connection ports");
        Assert(host.Routes[0].GameGateDBPort[0] == 5301 && host.Routes[0].GameGateConnectTick[0] == 12345, "delete preserves DB-port and tick arrays like Delphi");
        Assert(host.Routes[0].EnabledRunGate2List && host.Routes[0].GameGateDisconnectCount == 6, "delete preserves auxiliary settings");
        Assert(form.RouteList.Items.Count == 0, "refresh stops at newly empty first slot");
        form.AddRoute();
        Assert(host.LastEditedIndex == 0 && !host.LastEditMode, "add uses visible item count as first slot");
        Array.ForEach(host.Routes, r => r.GateCount = 1);
        form.RefreshRoutes();
        form.AddRoute();
        Assert(host.LimitMessages == 1 && host.EditCalls == 2, "20-slot route limit");
        Console.WriteLine("RouteManage boundary checks passed.");
    }

    private static void Assert(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    private sealed class TestHost : IRouteManageHost
    {
        public RouteInfo[] Routes { get; } = Enumerable.Range(0, 20).Select(_ => new RouteInfo()).ToArray();
        public int LastEditedIndex { get; private set; } = -1;
        public bool LastEditMode { get; private set; }
        public int LimitMessages { get; private set; }
        public int EditCalls { get; private set; }
        public bool ShowRouteEditor(RouteInfo route, bool isEdit, IWin32Window? owner)
        {
            EditCalls++;
            LastEditedIndex = Array.IndexOf(Routes, route);
            LastEditMode = isEdit;
            route.GateCount = 1;
            route.SelectGateIP = "127.0.0.1";
            return true;
        }
        public void ShowRouteLimitMessage(IWin32Window? owner) => LimitMessages++;
    }
}

