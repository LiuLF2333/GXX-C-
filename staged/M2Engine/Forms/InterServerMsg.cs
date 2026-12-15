using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>The WinSock surface consumed by TFrmSrvMsg.</summary>
public interface IServerMessageSocket
{
    bool Connected { get; }
    int Index { get; set; }
    string ReceiveText();
    void SendText(string text);
    void Close();
}

/// <summary>Host operations owned by the Delphi application and JSocket.</summary>
public interface IInterServerMsgHost
{
    string MessageServerAddress { get; }
    int MessageServerPort { get; }
    void SetMessageServerActive(bool active);
    void SetMessageServerEndpoint(string address, int port);
    void MainOutMessage(string message);
    bool IsDebuggerPresent { get; }
    void TerminateApplication();
}

public sealed record ServerMsgSlot(IServerMessageSocket? Socket, string BufferedText);

/// <summary>
/// Managed port of M2Engine/Forms/InterServerMsg.pas. The source's DecodeSocStr
/// and MsgGetUserServerChange procedures are empty, so received text is buffered
/// verbatim and no implicit parsing or dispatch is added here.
/// </summary>
public sealed class TFrmSrvMsg : Form
{
    private const int SlotCount = 10;
    private readonly IInterServerMsgHost _host;
    private readonly IServerMessageSocket?[] _sockets = new IServerMessageSocket?[SlotCount];
    private readonly string[] _buffers = new string[SlotCount];

    public TFrmSrvMsg(IInterServerMsgHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(177, 81); // DFM Width/Height 193 x 120 include non-client frame.
        Text = "FrmSrvMsg";
        BackColor = SystemColors.Control;
        ForeColor = SystemColors.WindowText;
        Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point, 134);
        StartPosition = FormStartPosition.Manual;
        SetStyle(ControlStyles.Selectable, false);
        for (int i = 0; i < SlotCount; i++) _buffers[i] = string.Empty;
    }

    public IReadOnlyList<ServerMsgSlot> Slots => Enumerable.Range(0, SlotCount)
        .Select(i => new ServerMsgSlot(_sockets[i], _buffers[i])).ToArray();

    public void StartMsgServer()
    {
        try
        {
            _host.SetMessageServerActive(false);
            _host.SetMessageServerEndpoint(_host.MessageServerAddress, _host.MessageServerPort);
            _host.SetMessageServerActive(true);
        }
        catch (Exception ex)
        {
            _host.MainOutMessage("[Exception] TFrmSrvMsg.StartMsgServer");
            _host.MainOutMessage(ex.Message);
        }
    }

    public void Run()
    {
        if (_host.IsDebuggerPresent) _host.TerminateApplication();
    }

    /// <summary>
    /// Mirrors the Delphi loop literally: it does not break after assigning a slot.
    /// Therefore one connection is written into every slot that was empty when
    /// the callback began, and its Index ends at the last such slot.
    /// </summary>
    public void MsgServerClientConnect(IServerMessageSocket socket)
    {
        ArgumentNullException.ThrowIfNull(socket);
        for (int i = 0; i < SlotCount; i++)
        {
            if (_sockets[i] is null)
            {
                _sockets[i] = socket;
                _buffers[i] = string.Empty;
                socket.Index = i;
            }
        }
    }

    public void MsgServerClientDisconnect(IServerMessageSocket socket)
    {
        ArgumentNullException.ThrowIfNull(socket);
        for (int i = 0; i < SlotCount; i++)
        {
            if (ReferenceEquals(_sockets[i], socket))
            {
                _sockets[i] = null;
                _buffers[i] = string.Empty;
            }
        }
    }

    public void MsgServerClientError(IServerMessageSocket socket, ref int errorCode)
    {
        ArgumentNullException.ThrowIfNull(socket);
        socket.Close();
        errorCode = 0;
    }

    public void MsgServerClientRead(IServerMessageSocket socket)
    {
        ArgumentNullException.ThrowIfNull(socket);
        int index = socket.Index;
        // Delphi only checked index <= High(SrvArray), not the lower bound.
        // Preserve the resulting range failure for a negative nIndex.
        if (index <= SlotCount - 1 && ReferenceEquals(_sockets[index], socket))
            _buffers[index] += socket.ReceiveText();
    }

    public void SendSocketMsg(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        for (int i = 0; i < SlotCount; i++)
        {
            IServerMessageSocket? socket = _sockets[i];
            if (socket is not null) SendSocket(socket, message);
        }
    }

    private static void SendSocket(IServerMessageSocket socket, string message)
    {
        if (socket.Connected) socket.SendText("(" + message + ")");
    }

    // Both routines are deliberately empty in the Delphi source.
    public void DecodeSocStr() { }
    public void MsgGetUserServerChange() { }
}
