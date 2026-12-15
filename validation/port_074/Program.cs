using GameOfGeeM2.CSharp.M2Engine.Forms;

var host = new Host();
using var form = new TFrmSrvMsg(host);
Check(form.Slots.Count == 10 && form.Slots.All(s => s.Socket is null && s.BufferedText == ""), "ten zeroed slots");

var socket = new Socket { Incoming = "abc" };
form.MsgServerClientConnect(socket);
Check(socket.Index == 9, "source loop leaves connection index at final free slot");
Check(form.Slots.All(s => ReferenceEquals(s.Socket, socket)), "source connect loop assigns every empty slot");

form.MsgServerClientRead(socket);
Check(form.Slots[9].BufferedText == "abc", "read appends text to indexed buffer");
socket.Incoming = "def";
form.MsgServerClientRead(socket);
Check(form.Slots[9].BufferedText == "abcdef", "read preserves accumulated text");

form.SendSocketMsg("notice");
Check(socket.Sent.Count == 10 && socket.Sent.All(s => s == "(notice)"), "broadcast follows all ten slot entries");
socket.IsConnected = false;
form.SendSocketMsg("ignored");
Check(socket.Sent.Count == 10, "disconnected socket is not sent to");

int errorCode = 10054;
form.MsgServerClientError(socket, ref errorCode);
Check(socket.Closed && errorCode == 0, "error callback closes socket and clears error");
form.MsgServerClientDisconnect(socket);
Check(form.Slots.All(s => s.Socket is null && s.BufferedText == ""), "disconnect clears all matching slots");

form.StartMsgServer();
Check(host.Active.SequenceEqual(new[] { false, true }) && host.Endpoint == ("127.0.0.1", 7000), "server configured and enabled");
host.ThrowOnActive = true;
form.StartMsgServer();
Check(host.Log.SequenceEqual(new[] { "[Exception] TFrmSrvMsg.StartMsgServer", "bind failed" }), "start errors are logged in order");

host.Debugger = true;
form.Run();
Check(host.Terminated, "Run terminates under debugger");
Console.WriteLine("InterServerMsg compatibility checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class Socket : IServerMessageSocket
{
    public bool IsConnected { get; set; } = true;
    public bool Connected => IsConnected;
    public int Index { get; set; }
    public string Incoming { get; set; } = "";
    public bool Closed { get; private set; }
    public List<string> Sent { get; } = new();
    public string ReceiveText() { var value = Incoming; Incoming = ""; return value; }
    public void SendText(string text) => Sent.Add(text);
    public void Close() => Closed = true;
}

sealed class Host : IInterServerMsgHost
{
    public string MessageServerAddress => "127.0.0.1";
    public int MessageServerPort => 7000;
    public List<bool> Active { get; } = new();
    public (string, int)? Endpoint { get; private set; }
    public List<string> Log { get; } = new();
    public bool IsDebuggerPresent => Debugger;
    public bool Debugger { get; set; }
    public bool Terminated { get; private set; }
    public bool ThrowOnActive { get; set; }
    public void SetMessageServerActive(bool active)
    {
        Active.Add(active);
        if (active && ThrowOnActive) throw new InvalidOperationException("bind failed");
    }
    public void SetMessageServerEndpoint(string address, int port) => Endpoint = (address, port);
    public void MainOutMessage(string message) => Log.Add(message);
    public void TerminateApplication() => Terminated = true;
}
