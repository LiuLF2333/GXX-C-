using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

ApplicationConfiguration.Initialize();
var host = new FakeHost();
using var form = new TfrmTestSelGate(host);

if (form.EditSelGate.Text != "127.0.0.1") throw new InvalidOperationException("default select gate IP");
if (form.ClientSize.Width != 209 || form.ClientSize.Height != 120) throw new InvalidOperationException("form client size");

form.EditSelGate.Text = " 10.2.3.4 ";
host.Route = ("10.2.3.99", 5101);
form.ButtonTestClick(null, EventArgs.Empty);
if (host.LastSelectGate != "10.2.3.4") throw new InvalidOperationException("select gate trimming");
if (form.EditGameGate.Text != "10.2.3.99:5101") throw new InvalidOperationException("route display");

host.Route = (string.Empty, 0);
form.ButtonTestClick(null, EventArgs.Empty);
if (form.EditGameGate.Text != "无此网关设置") throw new InvalidOperationException("missing route message");

form.Button1Click(null, EventArgs.Empty);
if (host.OpenCount != 1 || !ReferenceEquals(host.LastOwner, form)) throw new InvalidOperationException("route manager callback");

Console.WriteLine("TestSelGate form behavior checks passed.");

sealed class FakeHost : ITestSelGateHost
{
    public (string GameGateIp, int Port) Route { get; set; }
    public string? LastSelectGate { get; private set; }
    public int OpenCount { get; private set; }
    public IWin32Window? LastOwner { get; private set; }
    public string GateRouteIP(string selectGateIp, out int gameGatePort)
    {
        LastSelectGate = selectGateIp;
        gameGatePort = Route.Port;
        return Route.GameGateIp;
    }
    public void OpenRouteManage(IWin32Window? owner)
    {
        OpenCount++;
        LastOwner = owner;
    }
}
