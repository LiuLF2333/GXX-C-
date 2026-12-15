using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>
/// Managed view of LSShare.TConnInfo fields. Strings in the original Delphi record are
/// managed strings (not inline ShortStrings); the viewer reads only the account, IP, server,
/// session id, and boPayCost fields. The remaining fields are retained for host-side adapters.
/// </summary>
public sealed record LoginSrvConnectionInfo(
    string Account,
    string IpAddress,
    string ServerName,
    int SessionId,
    bool PayCost,
    bool PayCostFlag11 = false,
    uint KickTick = 0,
    uint StartTick = 0,
    bool IsKicked = false,
    int LockCount = 0);

/// <summary>Source adapter for g_Config.SessionList. Lock/Unlock must use the same critical section as LoginSrv.</summary>
public interface ILoginSrvSessionList
{
    void Lock();
    void Unlock();
    int Count { get; }
    LoginSrvConnectionInfo GetItem(int index);
}

/// <summary>Managed host state used by the GrobalSession form.</summary>
public interface IGrobalSessionHost
{
    ILoginSrvSessionList SessionList { get; }
    string BoolToCStr(bool value);
}

/// <summary>
/// A synchronized session list for hosts that have not yet bound LoginSrv.LSShare.TGList.
/// Production integration should bind the existing g_Config.SessionList instead of creating
/// a second list.
/// </summary>
public sealed class LoginSrvSessionList : ILoginSrvSessionList
{
    private readonly object _gate = new();
    private readonly List<LoginSrvConnectionInfo> _items = new();

    public void Lock() => Monitor.Enter(_gate);
    public void Unlock() => Monitor.Exit(_gate);
    public int Count => _items.Count;
    public LoginSrvConnectionInfo GetItem(int index) => _items[index];

    public void Add(LoginSrvConnectionInfo session)
    {
        ArgumentNullException.ThrowIfNull(session);
        lock (_gate) _items.Add(session);
    }

    public bool RemoveBySessionId(int sessionId)
    {
        lock (_gate)
        {
            int index = _items.FindIndex(item => item.SessionId == sessionId && !item.IsKicked);
            if (index < 0) return false;
            _items.RemoveAt(index);
            return true;
        }
    }

    public void Update(int sessionId, string serverName, bool payCostFlag11)
    {
        lock (_gate)
        {
            int index = _items.FindIndex(item => item.SessionId == sessionId && !item.IsKicked);
            if (index >= 0) _items[index] = _items[index] with { ServerName = serverName, PayCostFlag11 = payCostFlag11 };
        }
    }
}

/// <summary>WinForms port of LoginSrv/GrobalSession.pas; this is separate from M2Engine's GlobalSession form.</summary>
public sealed class TfrmGrobalSession : Form
{
    private readonly IGrobalSessionHost _host;
    private readonly DataGridView GridSession;
    private readonly Panel PanelStatus;
    private readonly Label StatusCaption;
    private readonly Button ButtonRefGrid;

    public TfrmGrobalSession(IGrobalSessionHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "查看全局会话";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MinimizeBox = true;
        MaximizeBox = false;
        ClientSize = new Size(405, 208);

        PanelStatus = new Panel
        {
            Left = 4, Top = 8, Width = 393, Height = 161,
            BorderStyle = BorderStyle.FixedSingle
        };
        StatusCaption = new Label { Left = 4, Top = 2, AutoSize = true };

        GridSession = new DataGridView
        {
            Left = 0, Top = 0, Width = 393, Height = 161,
            ColumnCount = 6,
            RowHeadersVisible = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            RowTemplate = { Height = 18 }
        };
        string[] headers = { "序号", "登录帐号", "登录地址", "服务器名", "会话ID", "是否充值" };
        int[] widths = { 34, 83, 86, 56, 44, 58 };
        for (int i = 0; i < headers.Length; i++)
        {
            GridSession.Columns[i].Name = "Column" + i;
            GridSession.Columns[i].HeaderText = headers[i];
            GridSession.Columns[i].Width = widths[i];
            GridSession.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
        }
        PanelStatus.Controls.Add(StatusCaption);
        PanelStatus.Controls.Add(GridSession);

        ButtonRefGrid = new Button { Left = 8, Top = 176, Width = 73, Height = 25, Text = "刷新(&R)" };
        Controls.Add(PanelStatus);
        Controls.Add(ButtonRefGrid);
    }

    public void Open(IWin32Window? owner = null)
    {
        RefGridSession();
        if (owner is null) ShowDialog();
        else ShowDialog(owner);
    }

    /// <summary>Refreshes the grid while holding the session-list lock, as the source unit does.</summary>
    public void RefGridSession()
    {
        StatusCaption.Text = "正在取得数据...";
        GridSession.Visible = false;
        GridSession.Rows.Clear();
        ILoginSrvSessionList sessions = _host.SessionList;
        sessions.Lock();
        try
        {
            int count = sessions.Count;
            if (count <= 0)
            {
                GridSession.Rows.Add(); // Delphi keeps RowCount=2 (header + one blank row).
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    LoginSrvConnectionInfo conn = sessions.GetItem(i);
                    GridSession.Rows.Add(
                        i.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        conn.Account,
                        conn.IpAddress,
                        conn.ServerName,
                        conn.SessionId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        _host.BoolToCStr(conn.PayCost));
                }
            }
        }
        finally
        {
            sessions.Unlock();
        }
        GridSession.Visible = true;
    }
}

/// <summary>Convenience adapter using Delphi BoolToCStr's Chinese 是/否 strings.</summary>
public sealed class GrobalSessionHost : IGrobalSessionHost
{
    public GrobalSessionHost(ILoginSrvSessionList sessionList) => SessionList = sessionList ?? throw new ArgumentNullException(nameof(sessionList));
    public ILoginSrvSessionList SessionList { get; }
    public string BoolToCStr(bool value) => value ? "是" : "否";
}
