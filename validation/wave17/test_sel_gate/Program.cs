using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

ApplicationConfiguration.Initialize();
using var form = new TfrmTestSelGate(new TestHost());
Check(form.AcceptButton is null,
    "the Delphi TestSelGate DFM does not mark ButtonTest as the default button");
Console.WriteLine("TestSelGate default-button parity check passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

internal sealed class TestHost : ITestSelGateHost
{
    public string GateRouteIP(string selectGateIp, out int gameGatePort)
    {
        gameGatePort = 0;
        return string.Empty;
    }

    public void OpenRouteManage(IWin32Window? owner) { }
}
