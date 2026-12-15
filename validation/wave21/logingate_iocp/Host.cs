using System.Text;
using GameOfGeeM2.CSharp.LoginGate;

sealed class Host : ILoginGateClientThreadHost
{
    public Encoding LegacyEncoding => Encoding.ASCII;
    public bool IsLogEnabled(int level) => false;
    public void Log(int level, string message) { }
    public void ClientConnected(TClientThread client, bool connected) { }
    public void ClientClosed(TClientThread client) { }
    public void SetSocketStatus(TClientThread client, ClientSocketThreadStatus status) { }
}
