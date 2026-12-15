using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Main LoginGate window and the byte-stream framing logic ported from AppMain.pas.
/// The source application depends on IOCPManager, the Delphi session manager,
/// configuration/logging units, and several protocol units. Those services are
/// explicit host contracts below so this file does not fabricate their behavior.
/// </summary>
public sealed partial class AppMain : Form, ILoginGateCallbacks
{
    private const int EmbeddedWindowMessage = 0x0400 + 123;
    private const int CopyDataMessage = 0x004A;
    private const int SystemCommandMessage = 0x0112;
    private const int SystemMinimizeCommand = 0xF020;
    private const int WindowStyleIndex = -16;
    private const int ExtendedStyleIndex = -20;
    private const int ToolWindowStyle = 0x00000080;
    private readonly ILoginGateHost host;
    private bool isEmbeddedGameCenter;
    private bool disposedHost;

    public AppMain(ILoginGateHost host)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        FormClosing += FormCloseQuery;
        Load += FormCreate;
        FormClosed += FormDestroy;
    }

    private void FormCreate(object? sender, EventArgs e)
    {
        try
        {
            if (host.StartupArguments.Count > 0)
                host.GameCenterWindowHandle = ParseInt(host.StartupArguments[0], 0);
            var x = host.StartupArguments.Count > 1 ? ParseInt(host.StartupArguments[1], -1) : -1;
            var y = host.StartupArguments.Count > 2 ? ParseInt(host.StartupArguments[2], -1) : -1;
            if (x >= 0 || y >= 0)
            {
                Left = x;
                Top = y;
            }

            isEmbeddedGameCenter = false;
            host.Initialize(this, Handle);
            socketGrid.Rows[0].Cells[0].Value = host.Text.SocketIp;
            socketGrid.Rows[0].Cells[1].Value = host.Text.SocketPort;
            socketGrid.Rows[0].Cells[2].Value = host.Text.ConnectionStatus;
            socketGrid.Rows[0].Cells[3].Value = host.Text.OnlineUsers;
            host.NotifyGameCenterFormHandle(Handle);
            host.LoadBlockedIpList();
            host.LoadBlockedIpAreaList();
            host.ScheduleStartServiceTimer(100);
        }
        catch (Exception ex)
        {
            host.Log(ex.Message);
        }
    }

    private void FormDestroy(object? sender, FormClosedEventArgs e)
    {
        if (disposedHost) return;
        disposedHost = true;
        host.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposedHost)
        {
            disposedHost = true;
            components?.Dispose();
            host.Dispose();
        }
        base.Dispose(disposing);
    }

    private void FormCloseQuery(object? sender, FormClosingEventArgs e)
    {
        if (host.CanClose) return;
        if (MessageBox.Show(this, "是否确认退出服务器？", "确认信息", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) == DialogResult.Yes)
        {
            if (host.ServiceStarted)
            {
                host.StopService();
                System.Threading.Thread.Sleep(20);
            }
            return;
        }
        e.Cancel = true;
    }

    private void GridSocketInfoDrawCell(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        e.PaintBackground(e.ClipBounds, true);
        TextRenderer.DrawText(e.Graphics!, Convert.ToString(e.FormattedValue, CultureInfo.CurrentCulture) ?? "",
            e.CellStyle!.Font ?? socketGrid.Font, e.CellBounds, e.CellStyle.ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        e.Handled = true;
    }

    private void MemoLogDblClick(object? sender, EventArgs e)
    {
        if (memoLog.Lines.Length == 0) return;
        if (MessageBox.Show(this, "是否确认清除显示的日志信息？", "确认信息", MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question) == DialogResult.OK)
            memoLog.Clear();
    }

    private void MENU_CONTROL_CLEAELOGClick(object? sender, EventArgs e) => MemoLogDblClick(sender, e);
    private void MENU_CONTROL_EXITClick(object? sender, EventArgs e) => Close();
    private void MENU_CONTROL_STARTClick(object? sender, EventArgs e) => host.StartService();
    private void MENU_CONTROL_STOPClick(object? sender, EventArgs e) => host.StopService();

    private void MENU_CONTROL_RELOADCONFIGClick(object? sender, EventArgs e)
    {
        host.ReloadConfiguration();
        Text = string.IsNullOrEmpty(host.ConfigurationTitle)
            ? "LoginGate"
            : $"LoginGate - [{host.ConfigurationTitle}]";
        host.LoadBlockedIpList();
        host.LoadBlockedIpAreaList();
        host.Log("重新加载配置完成...");
    }

    private void MENU_OPTION_GENERALClick(object? sender, EventArgs e) => host.ShowConfigurationDialog(ipFilter: false, this);
    private void MENU_OPTION_IPFILTERClick(object? sender, EventArgs e) => host.ShowConfigurationDialog(ipFilter: true, this);

    private void MENU_VIEW_HELP_ABOUTClick(object? sender, EventArgs e)
    {
        host.Log($"程序名称: {host.ProgramName}{(string.IsNullOrEmpty(host.RegistrationText) ? "" : $"【{host.RegistrationText}】")}");
        host.Log($"程序版本: {host.ProgramVersion}");
    }

    /// <summary>Sets the IOCP event handlers and starts the configured game-server listeners.</summary>
    public void InitIOCPServer() => host.InitializeIocp(this);

    /// <summary>
    /// Parses the legacy percent/dollar framed game-server stream. The source scans for '%',
    /// terminates at '$', interprets the leading decimal session id, and rewrites only the
    /// two password-failure responses whose recognition values are normalized to -6.
    /// </summary>
    public void CltOnRead(IGameServerConnection client, ReadOnlyMemory<byte> buffer)
    {
        var data = buffer.Span;
        var frameStart = 0;
        while (frameStart < data.Length)
        {
            if (data[frameStart] != (byte)'%') { frameStart++; continue; }
            if (data.Length - frameStart <= 2) break;

            var terminator = frameStart + 1;
            while (terminator < data.Length && data[terminator] != (byte)'$') terminator++;
            if (terminator >= data.Length) break;

            var bodyStart = frameStart + 1;
            var bodyLength = terminator - bodyStart;
            if (bodyLength >= 2)
            {
                var body = data.Slice(bodyStart, bodyLength);
                if (body[0] == (byte)'+')
                {
                    if (body.Length > 1 && body[1] == (byte)'-')
                    {
                        var socketId = ParseLegacyInteger(body[2..], out _);
                        var session = host.GetSession(socketId);
                        if (session is not null)
                        {
                            host.LogVerbose($"断开客户端连接: {session.IpAddress}");
                            host.DisconnectClient(session);
                        }
                    }
                    else
                    {
                        client.KeepAliveTick = unchecked((uint)Environment.TickCount);
                    }
                }
                else
                {
                    var socketId = ParseLegacyInteger(body, out var numberLength);
                    var session = host.GetSession(socketId);
                    if (session is not null && ReferenceEquals(session.GameServer, client))
                    {
                        var payloadOffset = numberLength + 1;
                        if (bodyLength - payloadOffset > host.DefBlockSize && payloadOffset <= bodyLength)
                        {
                            var sendMessage = body[payloadOffset..].ToArray();
                            var normalized = host.Protocol.ExtractMessage(sendMessage, (byte)'#', (byte)'!');
                            var command = host.Protocol.DecodeMessage(normalized);
                            if (command.Identifier == host.Protocol.SetSecondPassword)
                                session.CanSetSecondPassword = true;
                            else if (command.Identifier == host.Protocol.CheckSecondPassword)
                                session.CanCheckSecondPassword = true;
                            else if (command.Identifier == host.Protocol.SelectServerOk)
                                session.DelayClose(8000);
                            else if ((command.Identifier == host.Protocol.PasswordFailed) &&
                                     (command.Recognition == 0 || command.Recognition == -1))
                            {
                                var rewritten = command with { Recognition = -6 };
                                sendMessage = JoinFrame((byte)'#', host.Protocol.EncodeMessage(
                                    host.Protocol.MakeDefaultMessage(host.Protocol.PasswordFailed, rewritten)), (byte)'!');
                            }
                            session.ProcessServerData(client, sendMessage);
                        }
                    }
                }
            }

            frameStart = terminator + 1;
        }

        host.ServerReaderDone(client, frameStart);
    }

    /// <summary>Handles completion notifications for a disconnected game-server connection.</summary>
    public void CltOnClose(IGameServerConnection client)
    {
        host.LogVerbose($"服务器连接已关闭: {client.ServerIp}:{client.ServerPort}");
        host.BroadcastClientClosed(client, ClientClosed);
    }

    public void ClientClosed(ILoginGateSession session, IGameServerConnection closedConnection)
    {
        if (ReferenceEquals(session.GameServer, closedConnection))
            session.DeletePendingSendSocket();
    }

    public void UserEnterEvent(ILoginGateUser user)
    {
        var session = host.GetOrCreateSession(user);
        session.Recreate();
        session.Bind(user);
        session.UserEnter();
    }

    public void UserLeaveEvent(ILoginGateUser user)
    {
        var session = user.Session;
        if (session is null) return;
        session.UserLeave();
        session.GameServer = null;
    }

    /// <summary>
    /// Parses the legacy client '#...!' stream, retaining an incomplete trailing frame for
    /// the next IOCP read and enforcing the configured maximum messages per callback.
    /// </summary>
    public void UserReadBuffer(ILoginGateSession session, ReadOnlyMemory<byte> buffer,
        ref int bufferLength, ref bool succeed)
    {
        var data = buffer.Span[..Math.Min(bufferLength, buffer.Length)];
        var frameStart = 0;
        var messageCount = 0;
        var cdPacket = false;

        while (frameStart < data.Length)
        {
            if (data[frameStart] != (byte)'#') { frameStart++; continue; }
            if (data.Length - frameStart <= 2) break;
            var terminator = frameStart + 2;
            while (terminator < data.Length && data[terminator] != (byte)'!') terminator++;
            if (terminator >= data.Length) break;

            messageCount++;
            var payload = data.Slice(frameStart + 2, terminator - frameStart - 2);
            // Delphi advances pTRBuf past the two-byte frame marker before
            // invoking ProcessCltData.  If that call fails, the callback still
            // reports those two consumed bytes in BufLen; retain the same
            // partial-consumption behavior here.
            var failedFrameConsumed = frameStart + 2;
            succeed = session.ProcessClientData(payload, ref cdPacket);
            if (!succeed)
            {
                frameStart = failedFrameConsumed;
                break;
            }
            frameStart = terminator + 1;
            if (messageCount >= host.MaximumClientPacketCount)
            {
                host.KickUser(session.IpAddress);
                break;
            }
        }

        if (succeed) bufferLength = frameStart;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == EmbeddedWindowMessage)
        {
            if (m.WParam == (IntPtr)1)
            {
                SetParent(Handle, m.LParam);
                var style = GetWindowLong(Handle, ExtendedStyleIndex);
                SetWindowLong(Handle, ExtendedStyleIndex, style | ToolWindowStyle);
                isEmbeddedGameCenter = true;
                Hide();
                Show();
            }
            else
            {
                SetParent(Handle, IntPtr.Zero);
                var style = GetWindowLong(Handle, ExtendedStyleIndex);
                SetWindowLong(Handle, ExtendedStyleIndex, style & ~ToolWindowStyle);
                isEmbeddedGameCenter = false;
            }
            return;
        }

        if (m.Msg == SystemCommandMessage && isEmbeddedGameCenter &&
            ((int)m.WParam & 0xFFF0) == SystemMinimizeCommand)
        {
            base.WndProc(ref m);
            return;
        }

        if (m.Msg == CopyDataMessage)
        {
            host.HandleGameCenterCopyData(m.WParam, m.LParam);
            return;
        }

        base.WndProc(ref m);
    }

    private void TmrVerifyTimer(object? sender, EventArgs e) => host.OnVerifyTimer();

    private static int ParseInt(string value, int fallback) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : fallback;

    internal static int ParseLegacyInteger(ReadOnlySpan<byte> bytes, out int consumed)
    {
        consumed = 0;
        var value = 0;
        while (consumed < bytes.Length && bytes[consumed] is >= (byte)'0' and <= (byte)'9')
        {
            value = unchecked(value * 10 + bytes[consumed] - (byte)'0');
            consumed++;
        }
        return value;
    }

    private static byte[] JoinFrame(byte prefix, ReadOnlyMemory<byte> payload, byte suffix)
    {
        var result = new byte[payload.Length + 2];
        result[0] = prefix;
        payload.Span.CopyTo(result.AsSpan(1));
        result[^1] = suffix;
        return result;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetParent(IntPtr child, IntPtr newParent);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)] private static extern int SetWindowLong(IntPtr window, int index, int value);
}

/// <summary>IOCP/application boundary supplied by the host during integration.</summary>
public interface ILoginGateHost : IDisposable
{
    System.Collections.Generic.IReadOnlyList<string> StartupArguments { get; }
    long GameCenterWindowHandle { get; set; }
    bool CanClose { get; }
    bool ServiceStarted { get; }
    string ConfigurationTitle { get; }
    string ProgramName { get; }
    string ProgramVersion { get; }
    string RegistrationText { get; }
    int DefBlockSize { get; }
    int MaximumClientPacketCount { get; }
    LoginGateText Text { get; }
    ILoginGateProtocol Protocol { get; }
    void Initialize(ILoginGateCallbacks callbacks, IntPtr windowHandle);
    void InitializeIocp(ILoginGateCallbacks callbacks);
    void NotifyGameCenterFormHandle(IntPtr windowHandle);
    void ScheduleStartServiceTimer(int intervalMilliseconds);
    void LoadBlockedIpList();
    void LoadBlockedIpAreaList();
    void ReloadConfiguration();
    void StartService();
    void StopService();
    void ShowConfigurationDialog(bool ipFilter, IWin32Window owner);
    void Log(string message);
    void LogVerbose(string message);
    ILoginGateSession? GetSession(int socketId);
    ILoginGateSession GetOrCreateSession(ILoginGateUser user);
    void DisconnectClient(ILoginGateSession session);
    void ServerReaderDone(IGameServerConnection connection, int consumedBytes);
    void BroadcastClientClosed(IGameServerConnection connection, Action<ILoginGateSession, IGameServerConnection> callback);
    void KickUser(string ipAddress);
    void OnVerifyTimer();
    void HandleGameCenterCopyData(IntPtr wParam, IntPtr lParam);
}

public interface ILoginGateCallbacks
{
    void InitIOCPServer();
    void CltOnRead(IGameServerConnection client, ReadOnlyMemory<byte> buffer);
    void CltOnClose(IGameServerConnection client);
    void ClientClosed(ILoginGateSession session, IGameServerConnection closedConnection);
    void UserEnterEvent(ILoginGateUser user);
    void UserLeaveEvent(ILoginGateUser user);
    void UserReadBuffer(ILoginGateSession session, ReadOnlyMemory<byte> buffer, ref int bufferLength, ref bool succeed);
}

public interface IGameServerConnection
{
    string ServerIp { get; }
    int ServerPort { get; }
    bool Active { get; }
    uint KeepAliveTick { get; set; }
}

public interface ILoginGateUser { ILoginGateSession? Session { get; } }

public interface ILoginGateSession
{
    string IpAddress { get; }
    IGameServerConnection? GameServer { get; set; }
    bool CanSetSecondPassword { get; set; }
    bool CanCheckSecondPassword { get; set; }
    void ProcessServerData(IGameServerConnection source, ReadOnlyMemory<byte> data);
    bool ProcessClientData(ReadOnlySpan<byte> data, ref bool cdPacket);
    void DelayClose(int milliseconds);
    void DeletePendingSendSocket();
    void Recreate();
    void Bind(ILoginGateUser user);
    void UserEnter();
    void UserLeave();
}

public interface ILoginGateProtocol
{
    int SetSecondPassword { get; }
    int CheckSecondPassword { get; }
    int SelectServerOk { get; }
    int PasswordFailed { get; }
    ReadOnlyMemory<byte> ExtractMessage(ReadOnlyMemory<byte> framed, byte prefix, byte suffix);
    LoginGateCommand DecodeMessage(ReadOnlyMemory<byte> message);
    ReadOnlyMemory<byte> EncodeMessage(LoginGateCommand command);
    LoginGateCommand MakeDefaultMessage(int identifier, LoginGateCommand source);
}

public readonly record struct LoginGateCommand(int Identifier, long Recognition, int Param, int Tag, int Series);
public sealed record LoginGateText(string SocketIp, string SocketPort, string ConnectionStatus, string OnlineUsers);

/*
 * Porting boundary notes:
 * - Delphi IOCPManager, ClientThread, TUserManager, TSessionObj and ConfigManager are
 *   represented by host interfaces. Their synchronization, socket ownership and DB/IP-filter
 *   policies must be supplied by the C# integration project.
 * - The licensed VER_TYPE=1 branch (WinLicense registration, hardware ID, DES/RSA key loading,
 *   remote license verification, and countdown) is deliberately not implemented here. It must
 *   be ported against the actual WinLicense SDK and LockBox compatibility requirements; reporting
 *   a successful license without those checks would change the source security behavior.
 * - General/IP-filter dialogs are delegated to host UI because their form units and configuration
 *   models are separate Delphi units. Form menu actions and reload behavior are preserved.
 */
