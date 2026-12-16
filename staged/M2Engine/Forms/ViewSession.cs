using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Managed projection of M2Definition.TSessInfo's fields read by ViewSession.</summary>
public sealed record TSessInfo(
    string Account,
    string IpAddress,
    int SessionId,
    int Payment,
    int PaymentMode,
    int SessionStatus = 0,
    bool StartPlay = false,
    bool LoadRecord = false,
    uint StartTick = 0,
    uint ActiveTick = 0,
    int ReferenceCount = 0,
    bool Close = false,
    uint CloseTick = 0);

/// <summary>
/// Adapter for IdSrvClient.FrmIDSoc.m_SessionList. Lock and Unlock must acquire and
/// release the same lock used by session writers. The dialog intentionally reads
/// Count and each item while this lock is held, matching the Delphi code.
/// </summary>
public interface IViewSessionSource
{
    void Lock();
    void Unlock();
    int Count { get; }
    TSessInfo GetItem(int index);
}

/// <summary>WinForms port of M2Engine/Forms/ViewSession.pas and its DFM.</summary>
public sealed class TfrmViewSession : Form
{
    private static readonly string[] ColumnCaptions =
    ["序号", "登录帐号", "登录地址", "会话ID号", "充值", "充值模式"];
    private static readonly int[] ColumnWidths = [34, 83, 86, 56, 44, 58];

    private readonly IViewSessionSource _sessions;
    private readonly Panel _statusPanel;
    private readonly DataGridView _grid;
    private readonly Button _refreshButton;

    public TfrmViewSession(IViewSessionSource sessions)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        Text = "查看全局会话";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        ClientSize = new Size(406, 171);
        MinimizeBox = true;
        MaximizeBox = false;
        Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);

        _statusPanel = new Panel
        {
            Left = 8, Top = 8, Width = 393, Height = 129,
            BorderStyle = BorderStyle.FixedSingle,
            TabIndex = 1,
            Text = string.Empty
        };
        _grid = new DataGridView
        {
            Left = 0, Top = 0, Width = 393, Height = 129,
            ColumnCount = ColumnCaptions.Length,
            RowCount = 5, // TStringGrid's DFM default before the first refresh.
            RowHeadersVisible = false,
            ColumnHeadersVisible = false, // Delphi stores the captions in cells[*, 0].
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AllowUserToOrderColumns = false,
            MultiSelect = true,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            RowTemplate = { Height = 18 },
            DefaultCellStyle = { Padding = Padding.Empty }
        };
        for (int i = 0; i < ColumnCaptions.Length; i++)
        {
            _grid.Columns[i].Width = ColumnWidths[i];
            _grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
            _grid.Rows[0].Cells[i].Value = ColumnCaptions[i];
            _grid.Rows[0].Cells[i].ReadOnly = true;
        }
        _grid.Rows[0].DefaultCellStyle.BackColor = SystemColors.Control;
        _grid.Rows[0].DefaultCellStyle.Font = new Font(Font, FontStyle.Bold);
        _statusPanel.Controls.Add(_grid);

        _refreshButton = new Button
        {
            Left = 328, Top = 144, Width = 73, Height = 25, TabIndex = 0,
            Text = "刷新(&R)"
        };
        _refreshButton.Click += (_, _) => RefGridSession();
        Controls.Add(_statusPanel);
        Controls.Add(_refreshButton);
    }

    public DataGridView GridSession => _grid;
    public string StatusCaption => _statusPanel.Text;

    /// <summary>Refresh then show modally, as TfrmViewSession.Open does.</summary>
    public DialogResult Open(IWin32Window? owner = null)
    {
        RefGridSession();
        return owner is null ? ShowDialog() : ShowDialog(owner);
    }

    public void RefGridSession()
    {
        _statusPanel.Text = "正在取得数据...";
        _grid.Visible = false;

        // The Delphi method explicitly clears only its first data row before it
        // resizes. Rows retained behind a closed-session entry therefore remain
        // untouched, so preserve those stale cells instead of clearing the table.
        for (int column = 0; column < ColumnCaptions.Length; column++)
            _grid.Rows[1].Cells[column].Value = string.Empty;

        _sessions.Lock();
        try
        {
            int count = _sessions.Count;
            SetRowCount(count <= 0 ? 2 : count + 1);
            for (int i = 0; i < count; i++)
            {
                TSessInfo session = _sessions.GetItem(i);
                if (session.Close) continue;

                int row = i + 1;
                _grid.Rows[row].Cells[0].Value = i.ToString(CultureInfo.InvariantCulture);
                _grid.Rows[row].Cells[1].Value = session.Account;
                _grid.Rows[row].Cells[2].Value = session.IpAddress;
                _grid.Rows[row].Cells[3].Value = session.SessionId.ToString(CultureInfo.InvariantCulture);
                _grid.Rows[row].Cells[4].Value = session.Payment.ToString(CultureInfo.InvariantCulture);
                _grid.Rows[row].Cells[5].Value = session.PaymentMode.ToString(CultureInfo.InvariantCulture);
            }
        }
        finally
        {
            _sessions.Unlock();
        }
        // Delphi restores visibility only after the locked refresh completed;
        // a read or unlock exception leaves the grid hidden.
        _grid.Visible = true;
    }

    private void SetRowCount(int rowCount)
    {
        while (_grid.Rows.Count > rowCount) _grid.Rows.RemoveAt(_grid.Rows.Count - 1);
        while (_grid.Rows.Count < rowCount) _grid.Rows.Add();
    }
}
