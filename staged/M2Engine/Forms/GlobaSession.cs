using System.Globalization;
using System.Threading;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Managed view of Common/Grobal2.TGlobaSessionInfo. The original record is a
/// Delphi heap record (not a packed wire record): strings are managed Delphi
/// strings and the Boolean/date fields are ordinary record members.
/// </summary>
public sealed record TGlobaSessionInfo(
    string SAccount,
    string SIPaddr,
    int NSessionID,
    int N24,
    bool Bo28,
    bool BoLoadRcd,
    bool BoStartPlay,
    bool BoHeroLoadRcd,
    uint DwAddTick,
    DateTime DAddDate);

/// <summary>
/// Thread-safe ordered session list for adapters replacing IDSocCli.GlobaSessionList.
/// The Delphi source used a TList without an explicit lock; the managed adapter
/// protects all accesses and returns point-in-time snapshots so a timer paint
/// cannot observe a concurrent add/delete or a freed Delphi record.
/// Duplicate sessions are retained and insertion order is preserved, matching TList.
/// </summary>
public sealed class GlobaSessionList : IDisposable
{
    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.NoRecursion);
    private readonly List<TGlobaSessionInfo?> _items = new();
    private bool _disposed;

    public int Count
    {
        get
        {
            _lock.EnterReadLock();
            try { ThrowIfDisposed(); return _items.Count; }
            finally { _lock.ExitReadLock(); }
        }
    }

    public void Add(TGlobaSessionInfo? item)
    {
        _lock.EnterWriteLock();
        try { ThrowIfDisposed(); _items.Add(item); }
        finally { _lock.ExitWriteLock(); }
    }

    public bool RemoveAt(int index)
    {
        _lock.EnterWriteLock();
        try
        {
            ThrowIfDisposed();
            if ((uint)index >= (uint)_items.Count) return false;
            _items.RemoveAt(index);
            return true;
        }
        finally { _lock.ExitWriteLock(); }
    }

    public bool RemoveSession(string account, int sessionId)
    {
        ArgumentNullException.ThrowIfNull(account);
        _lock.EnterWriteLock();
        try
        {
            ThrowIfDisposed();
            for (int i = 0; i < _items.Count; i++)
            {
                TGlobaSessionInfo? item = _items[i];
                if (item is not null && item.NSessionID == sessionId &&
                    string.Equals(item.SAccount, account, StringComparison.OrdinalIgnoreCase))
                {
                    _items.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }
        finally { _lock.ExitWriteLock(); }
    }

    /// <summary>
    /// Applies a mutation while holding the write lock. The updater returns a
    /// replacement record (records are immutable snapshots) or null to leave the
    /// item unchanged, matching the source's in-place field updates atomically.
    /// </summary>
    public bool UpdateFirst(int sessionId, Func<TGlobaSessionInfo, TGlobaSessionInfo?> update)
    {
        ArgumentNullException.ThrowIfNull(update);
        _lock.EnterWriteLock();
        try
        {
            ThrowIfDisposed();
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i] is not { } current || current.NSessionID != sessionId) continue;
                _items[i] = update(current) ?? current;
                return true;
            }
            return false;
        }
        finally { _lock.ExitWriteLock(); }
    }

    /// <summary>Copies the complete ordered list while holding a read lock.</summary>
    public TGlobaSessionInfo?[] Snapshot()
    {
        _lock.EnterReadLock();
        try { ThrowIfDisposed(); return _items.ToArray(); }
        finally { _lock.ExitReadLock(); }
    }

    public void Dispose()
    {
        _lock.EnterWriteLock();
        try
        {
            if (_disposed) return;
            _items.Clear();
            _disposed = true;
        }
        finally { _lock.ExitWriteLock(); }
        // Keep the small lock object alive so repeated Dispose and concurrent
        // post-disposal reads fail through ThrowIfDisposed rather than racing
        // ReaderWriterLockSlim.Dispose.
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}

/// <summary>Services supplied by DBServer's IDSocCli / main form owner.</summary>
public interface IGlobaSessionHost
{
    IReadOnlyList<TGlobaSessionInfo?> ReadGlobaSessions();
}

/// <summary>
/// WinForms port of the Delphi global-session dialog. It keeps the four source
/// columns and refresh order, and obtains each display pass from one locked snapshot.
/// </summary>
public sealed class TfrmGlobaSession : Form
{
    private static readonly string[] ColumnCaptions = ["登录帐号", "IP地址", "会话ID", "登录时间"];
    private readonly IGlobaSessionHost _host;
    private readonly DataGridView _stringGrid;
    private readonly System.Windows.Forms.Timer _refTimer;

    public TfrmGlobaSession(IGlobaSessionHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "查看全局会话";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        ClientSize = new Size(536, 348);
        MinimizeBox = false;
        MaximizeBox = false;

        _stringGrid = new DataGridView
        {
            Left = 8,
            Top = 29,
            Width = 523,
            Height = 163,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            // Delphi TStringGrid stores the four captions in Cells[0, 0..3]
            // rather than using a separate header band; keep that extra row.
            ColumnHeadersVisible = false,
            RowTemplate = { Height = 18 },
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
        };
        for (int i = 0; i < ColumnCaptions.Length; i++)
            _stringGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = ColumnCaptions[i], Width = new[] { 69, 73, 70, 121 }[i], SortMode = DataGridViewColumnSortMode.NotSortable });
        // The DFM has five columns; the fifth column is left unlabeled.
        _stringGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = string.Empty, Width = 64, SortMode = DataGridViewColumnSortMode.NotSortable });
        Controls.Add(_stringGrid);

        _refTimer = new System.Windows.Forms.Timer { Enabled = false, Interval = 1000 };
        _refTimer.Tick += (_, _) => RefShow();
        FormClosed += (_, _) => _refTimer.Enabled = false;
    }

    public DataGridView StringGrid => _stringGrid;
    public System.Windows.Forms.Timer RefTimer => _refTimer;

    /// <summary>Enables refresh, performs an immediate refresh, then displays modally.</summary>
    public DialogResult ShowDlg(IWin32Window? owner = null)
    {
        _refTimer.Enabled = true;
        RefShow();
        try { return owner is null ? ShowDialog() : ShowDialog(owner); }
        finally { _refTimer.Enabled = false; }
    }

    public void RefTimerTimer() => RefShow();

    /// <summary>Replaces rows from a single host snapshot; no live list references escape.</summary>
    public void RefShow()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            if (IsHandleCreated) BeginInvoke((Action)RefShow);
            return;
        }

        IReadOnlyList<TGlobaSessionInfo?> sessions = _host.ReadGlobaSessions();
        _stringGrid.SuspendLayout();
        try
        {
            _stringGrid.Rows.Clear();
            _stringGrid.Rows.Add(ColumnCaptions[0], ColumnCaptions[1], ColumnCaptions[2], ColumnCaptions[3], string.Empty);
            // Delphi sets FixedRows to one only when at least one session data row exists.
            _stringGrid.Rows[0].Frozen = sessions.Count > 0;
            foreach (TGlobaSessionInfo? item in sessions)
            {
                // Delphi keeps RowCount at GlobaSessionList.Count + 1 and
                // leaves the row blank when the corresponding TList slot is nil.
                if (item is null)
                {
                    _stringGrid.Rows.Add(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
                    continue;
                }
                _stringGrid.Rows.Add(
                    item.SAccount,
                    item.SIPaddr,
                    item.NSessionID.ToString(CultureInfo.CurrentCulture),
                    item.DAddDate.ToString(CultureInfo.CurrentCulture),
                    string.Empty);
            }
        }
        finally { _stringGrid.ResumeLayout(); }
    }
}
