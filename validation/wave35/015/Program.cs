using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "InterMsgClient.pas"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "InterMsgClient.cs"));
int pasStart = pascal.IndexOf("procedure TFrmMsgClient.DecodeSocStr", StringComparison.Ordinal);
int pasEnd = pascal.IndexOf("procedure TFrmMsgClient.SendSocket", pasStart, StringComparison.Ordinal);
Check(pasStart >= 0 && pasEnd > pasStart, "Delphi decoder source range exists");
string pasDecoder = pascal[pasStart..pasEnd];
int pasCopy = pasDecoder.IndexOf("sData := sRecvMsg", StringComparison.Ordinal);
int pasClear = pasDecoder.IndexOf("sRecvMsg := ''", StringComparison.Ordinal);
int pasParse = pasDecoder.IndexOf("sData := ArrestStringEx", StringComparison.Ordinal);
Check(pasCopy >= 0 && pasClear > pasCopy && pasParse > pasClear,
    "Delphi copies and clears the receive buffer before frame parsing");

int csStart = csharp.IndexOf("public void DecodeSocStr()", StringComparison.Ordinal);
int csEnd = csharp.IndexOf("public static IReadOnlyList<InterMsgDecodedFrame> ParseCompleteFrames", csStart, StringComparison.Ordinal);
Check(csStart >= 0 && csEnd > csStart, "C# decoder source range exists");
string csDecoder = csharp[csStart..csEnd];
int csCopy = csDecoder.IndexOf("string buffered = _receiveText", StringComparison.Ordinal);
int csClear = csDecoder.IndexOf("_receiveText = string.Empty", StringComparison.Ordinal);
int csParse = csDecoder.IndexOf("ParseCompleteFrames", StringComparison.Ordinal);
int csCatch = csDecoder.IndexOf("catch", StringComparison.Ordinal);
Check(csCopy >= 0 && csClear > csCopy && csParse > csClear && csCatch > csParse,
    "C# clears the consumed buffer before parsing inside the source-aligned catch boundary");

var host = new ThrowingHost();
var client = new InterMsgClient(host, new TestTransport());
client.OnRead("(200/60)");
client.DecodeSocStr();
Check(client.PendingText.Length == 0, "a decoder exception does not restore the consumed buffer");
Check(host.Logs.SequenceEqual(["[Exception] FrmIdSoc.DecodeSocStr"]),
    "a decoder exception logs the Delphi marker once");

Console.WriteLine("InterMsgClient receive-buffer failure boundary checks passed.");

sealed class ThrowingHost : IInterMsgClientHost
{
    public string MessageServerAddress => "127.0.0.1";
    public int MessageServerPort => 4900;
    public List<string> Logs { get; } = [];
    public uint GetTickCount() => 0;
    public bool IsDebuggerPresent => false;
    public void TerminateApplication() { }
    public string DecodeString(string encoded) => throw new InvalidDataException("fixture decoder failure");
    public void WriteLog(string message) => Logs.Add(message);
}

sealed class TestTransport : IInterMsgClientTransport
{
    public bool Connected { get; set; }
    public string Address { get; set; } = string.Empty;
    public int Port { get; set; }
    public bool Active { get; set; }
    public void SendText(string text) { }
    public void Close() { }
}
