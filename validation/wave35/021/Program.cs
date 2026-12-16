using GameOfGeeM2.CSharp.M2Engine.Forms;

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "InterServerMsg.pas"));
string compilerFlags = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
int connectStart = source.IndexOf("procedure TFrmSrvMsg.MsgServerClientConnect", StringComparison.Ordinal);
int disconnectStart = source.IndexOf("procedure TFrmSrvMsg.MsgServerClientDisconnect", StringComparison.Ordinal);
int readStart = source.IndexOf("procedure TFrmSrvMsg.MsgServerClientRead", StringComparison.Ordinal);
Check(connectStart >= 0 && disconnectStart > connectStart && readStart > disconnectStart,
    "Delphi connection callbacks are present in source order");
string connect = source[connectStart..disconnectStart];
Check(connect.Contains("ServerMsgInfo.Socket := Socket", StringComparison.Ordinal) &&
      connect.Contains("Socket.nIndex := I", StringComparison.Ordinal) &&
      !connect.Contains("Break", StringComparison.OrdinalIgnoreCase),
    "Delphi connect callback assigns every empty slot and leaves the last assigned index");
string read = source[readStart..];
Check(read.Contains("(nC <= High(SrvArray)) and (SrvArray[nC].Socket = Socket)", StringComparison.Ordinal),
    "Delphi read callback only checks the upper index bound");
Check(compilerFlags.Contains("-$R-", StringComparison.OrdinalIgnoreCase),
    "M2Server disables Delphi range checking for the negative-index boundary");
int decodeStart = source.IndexOf("procedure TFrmSrvMsg.DecodeSocStr", StringComparison.Ordinal);
int decodeEnd = source.IndexOf("procedure TFrmSrvMsg.MsgGetUserServerChange", decodeStart, StringComparison.Ordinal);
Check(decodeStart >= 0 && decodeEnd > decodeStart &&
      source[decodeStart..decodeEnd].Contains("begin\r\n\r\nend;", StringComparison.Ordinal),
    "Delphi decoder remains an empty stub");

using var form = new TFrmSrvMsg(new Host());
var socket = new FakeSocket();
form.MsgServerClientConnect(socket);
Check(form.Slots.Count == 10 && form.Slots.All(slot => ReferenceEquals(slot.Socket, socket)) && socket.Index == 9,
    "managed slice retains the ten-slot Delphi connect-loop behavior");

socket.Index = -1;
bool negativeIndexFailsFast = false;
try { form.MsgServerClientRead(socket); }
catch (IndexOutOfRangeException) { negativeIndexFailsFast = true; }
Check(negativeIndexFailsFast,
    "managed adapter fails fast for a negative socket index instead of emulating unchecked native memory access");

form.MsgServerClientDisconnect(socket);
Check(form.Slots.All(slot => slot.Socket is null && slot.BufferedText.Length == 0),
    "disconnect clears every slot containing the same socket");
Console.WriteLine("InterServerMsg source-boundary checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeSocket : IServerMessageSocket
{
    public bool Connected => true;
    public int Index { get; set; }
    public string ReceiveText() => "";
    public void SendText(string text) { }
    public void Close() { }
}

sealed class Host : IInterServerMsgHost
{
    public string MessageServerAddress => "127.0.0.1";
    public int MessageServerPort => 0;
    public void SetMessageServerActive(bool active) { }
    public void SetMessageServerEndpoint(string address, int port) { }
    public void MainOutMessage(string message) { }
    public bool IsDebuggerPresent => false;
    public void TerminateApplication() { }
}
