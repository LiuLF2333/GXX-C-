using System.Reflection;
using GameOfGeeM2.CSharp.M2Engine.Forms;

var host = new Host();
using var client = new IdSrvClient(host);
MethodInfo addSession = typeof(IdSrvClient).GetMethod("NewSession", BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("NewSession was not found.");

// Distinct incoming account names can collapse to one Delphi short-string account.
addSession.Invoke(client, ["1234567890", "10.0.0.1", 7, 0, 0]);
client.SendHumanLogOutMsg("1234567890", 7);
addSession.Invoke(client, ["1234567890x", "10.0.0.2", 7, 2, 1]);

IdSessionInfo? admission = client.GetAdmission("1234567890", "ignored", 7, out int mode, out int payment);
if (admission is null || admission.Close || mode != 1 || payment != 3)
    throw new InvalidOperationException("GetAdmission must continue past a closed duplicate and return the active match.");

Console.WriteLine("IdSrvClient closed duplicate admission check passed.");

sealed class Host : IIdSrvClientHost
{
    public bool IsTestServer => false;
    public bool ViewAdmissionFailure => false;
    public string ServerName => "test";
    public int ServerIndex => 0;
    public int TotalHumanCount { private get; set; }
    public void SetConnected(bool connected) { }
    public void WriteLog(string message) { }
    public void KickUser(string account, int sessionId) { }
    public void HumanExpire(string account) { }
    public void SetServerLoad(int currentMonthly, int lastMonthly, int totalUsage, int grossTotal, int grossReset) { }
    public IIdSrvPlayer? GetPlayObjectByUserName(string userName) => null;
    public IIdSrvPlayer? ResolvePlayObject(long nativeToken) => null;
    public IIdSrvNpc? ResolveNpc(long nativeToken) => null;
}
