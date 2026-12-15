using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

sealed class OwnerProbe : IWin32Window { public IntPtr Handle => IntPtr.Zero; }
sealed class Host : ITestSelGateHost
{
    public string Last = ""; public int Calls; public IWin32Window? RouteOwner;
    public string GateRouteIP(string selectGateIp, out int gameGatePort) { Last = selectGateIp; Calls++; gameGatePort = 7200; return "10.0.0.2"; }
    public void OpenRouteManage(IWin32Window? owner) => RouteOwner = owner;
}
static class Program
{
    static void Main()
    {
        var owner = new OwnerProbe(); var host = new Host(); int forms = 0;
        var adapter = new DbServerSelectGateDialogAdapter(() => host, (form, passed) =>
        {
            if (!ReferenceEquals(passed, owner)) throw new Exception("owner was not forwarded");
            forms++; var dialog = (TfrmTestSelGate)form; dialog.EditSelGate.Text = "  127.0.0.1\u00A0"; dialog.ButtonTestClick(null, EventArgs.Empty);
            if (host.Last != "127.0.0.1\u00A0" || dialog.EditGameGate.Text != "10.0.0.2:7200") throw new Exception("route test mismatch");
            dialog.Button1Click(null, EventArgs.Empty); if (!ReferenceEquals(host.RouteOwner, dialog)) throw new Exception("route owner mismatch");
        });
        adapter.Show(owner);
        if (forms != 1 || host.Calls != 1) throw new Exception("modal composition mismatch");
        Console.WriteLine("DBServer select-gate dialog checks passed");
    }
}
