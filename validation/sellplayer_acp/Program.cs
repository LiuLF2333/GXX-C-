using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
int systemAcp = checked((int)GetACP());
Encoding acp = Encoding.GetEncoding(systemAcp, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
const string input = "中文ABCDE中文XYZ";
byte[] expectedBytes = acp.GetBytes(input);
if (expectedBytes.Length > SellPlayerList.ActorNameLength)
    expectedBytes = expectedBytes.AsSpan(0, SellPlayerList.ActorNameLength).ToArray();
string expected = acp.GetString(expectedBytes);

var host = new Host();
using var list = new SellPlayerList(host);
if (!list.AddSellPlayer("account", input, "owner", 0, 1, DateTime.UnixEpoch, false, string.Empty))
    throw new InvalidOperationException("default list insertion failed");
if (!string.Equals(list[0].Player, expected, StringComparison.Ordinal))
    throw new InvalidOperationException($"default ShortString encoding did not use Windows ACP {systemAcp}");

Console.WriteLine($"SellPlayer default Windows ACP check passed ({systemAcp}).");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();

sealed class Host : ISellPlayerHost
{
    public string EnvironmentDirectory => "";
    public bool FileExists(string path) => false;
    public ISellPlayerIni OpenIni(string path) => throw new NotSupportedException();
    public int ComparePlayerNames(string left, string right) => StringComparer.OrdinalIgnoreCase.Compare(left, right);
    public bool MultiThreadRun => false;
    public uint GetTickCount32() => 0;
    public void SetStartAutoLoadSellPlayer(bool value) { }
    public int PendingAutoLoadSellPlayerCount => 0;
    public void LockAutoLoadSellPlayerWrite(int timeoutMilliseconds) { }
    public void UnlockAutoLoadSellPlayerWrite() { }
    public void AddOfflineSaleLogin(SellPlayerOfflineLoadRequest request) { }
    public void MainOutMessage(string message) { }
}
