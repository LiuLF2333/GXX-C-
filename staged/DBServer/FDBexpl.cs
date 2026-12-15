using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

public sealed record HumItem(ushort Index, int MakeIndex);

/// <summary>Mutable character record projection required by the recovered DB explorer.</summary>
public sealed class HumDataInfo
{
    public string Name { get; set; } = string.Empty;
    public DateTime CreateDate { get; set; }
    public ushort Level { get; set; }
    public string CharacterName { get; set; } = string.Empty;
    public IList<HumItem> HumItems { get; } = new List<HumItem>();
    public IList<HumItem> HumAddItems { get; } = new List<HumItem>();
    public IList<HumItem> BagItems { get; } = new List<HumItem>();
    public IList<HumItem> StorageItems { get; } = new List<HumItem>();
}

public interface IHumDataExplorerDatabase
{
    int Count { get; }
    bool Open();
    bool OpenEx();
    void Close();
    IReadOnlyList<(string Name, int RecordIndex)> Find(string characterName);
    int Get(int index, out HumDataInfo record);
    void Delete(int index);
    void Update(int index, HumDataInfo record);
    void Rebuild();
}

public readonly record struct HumAutoCleanLimit(bool Enabled, ushort Months, ushort Days, ushort Level);
public readonly record struct HumCopyRequest(string SourceName, string DestinationName, string UserId);

/// <summary>Database-server global state and VCL modal/UI services consumed by FDBexpl.</summary>
public interface IFDBexplHost
{
    IHumDataExplorerDatabase HumDataDB { get; }
    int TimerInterval { get; }
    bool AutoClearEnabled { get; set; }
    IReadOnlyList<HumAutoCleanLimit> AutoCleanLimits { get; }
    bool IsClearMakeIndex(int makeIndex);
    bool Confirm(string message);
    void ShowInformation(string message);
    string? RequestNewCharacterName();
    HumCopyRequest? RequestCopyRecord();
    void DeleteOnlineCharacter(string characterName);
    bool NewCharacterData(string name, int a, int b, int c, bool flag);
    bool CopyHumanData(string sourceName, string destinationName, string userId);
    List<string> ReadClearItemLog();
    void SaveClearItemLog(IReadOnlyList<string> newestFirstLines);
    DateTime Now { get; }
}

/// <summary>
/// WinForms port of DBServer/FDBexpl.pas. Database records and global server actions
/// are supplied by <see cref="IFDBexplHost"/>; event ordering and the legacy scan,
/// deletion, and clear-log behavior remain in this form.
/// </summary>
public sealed class TFrmFDBExplore : Form
{
    private readonly IFDBexplHost _host;
    private readonly ListBox _listBox1 = new() { Name = "ListBox1" };
    private readonly TextBox _edFind = new() { Name = "EdFind" };
    private readonly ListBox _listBox2 = new() { Name = "ListBox2" };
    private readonly Button _btnAdd = new() { Name = "BtnAdd", Text = "创建人物" };
    private readonly Button _btnDel = new() { Name = "BtnDel", Text = "删除人物" };
    private readonly Button _btnRebuild = new() { Name = "BtnRebuild", Text = "重建数据库" };
    private readonly Button _btnBlankCount = new() { Name = "BtnBlankCount", Text = "清空(C)" };
    private readonly Button _btnAutoClean = new() { Name = "BtnAutoClean", Text = "自动清理" };
    private readonly Button _btnCopyRcd = new() { Name = "BtnCopyRcd", Text = "复制记录" };
    private readonly Button _btnCopyNew = new() { Name = "BtnCopyNew", Text = "复制新人物" };
    private readonly CheckBox _ckLv1 = new() { Name = "CkLv1", Text = "1个月以前(1级)" };
    private readonly CheckBox _ckLv7 = new() { Name = "CkLv7", Text = "7个月以前(1级以上)" };
    private readonly CheckBox _ckLv14 = new() { Name = "CkLv14", Text = "14个月以前(4级以上)" };
    private readonly System.Windows.Forms.Timer _timer = new();
    private int _clearIndex;
    private int _clearCount;
    private int _clearItemCount;
    private int _clearRecordCount;
    private bool _created;

    public TFrmFDBExplore(IFDBexplHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeForm();
        _edFind.KeyPress += EdFindKeyPress;
        _btnAdd.Click += BtnAddClick;
        _btnDel.Click += BtnDelClick;
        _btnRebuild.Click += BtnRebuildClick;
        _btnBlankCount.Click += BtnBlankCountClick;
        _btnAutoClean.Click += BtnAutoCleanClick;
        _btnCopyRcd.Click += BtnCopyRcdClick;
        _btnCopyNew.Click += BtnCopyNewClick;
        _timer.Tick += Timer1Timer;
        FormCreate();
        FormClosed += (_, _) => FormDestroy();
    }

    public ListBox ListBox1 => _listBox1;
    public ListBox ListBox2 => _listBox2;
    public TextBox EdFind => _edFind;
    public CheckBox CkLv1 => _ckLv1;
    public CheckBox CkLv7 => _ckLv7;
    public CheckBox CkLv14 => _ckLv14;
    public Button BtnAutoClean => _btnAutoClean;
    public System.Windows.Forms.Timer Timer1 => _timer;
    public int ClearIndex => _clearIndex;
    public int ClearCount => _clearCount;
    public int ClearItemIndexCount => _clearItemCount;
    public int ClearRecordCount => _clearRecordCount;

    public void EdFindKeyPress(object? sender, KeyPressEventArgs e)
    {
        if (e.KeyChar != (char)Keys.Enter) return;
        e.Handled = true;
        SearchByName();
    }

    public void SearchByName()
    {
        var name = _edFind.Text.Trim();
        if (name.Length == 0) return;
        _listBox1.Items.Clear();
        _listBox2.Items.Clear();
        try
        {
            if (_host.HumDataDB.OpenEx())
            {
                foreach (var found in _host.HumDataDB.Find(name))
                {
                    _listBox1.Items.Add(new CharacterEntry(found.Name, found.RecordIndex));
                    _listBox2.Items.Add(found.RecordIndex.ToString(CultureInfo.InvariantCulture));
                }
            }
        }
        finally { _host.HumDataDB.Close(); }
    }

    public void BtnDelClick(object? sender = null, EventArgs? e = null)
    {
        if (_listBox1.SelectedIndex < 0) return;
        var index = ((CharacterEntry)_listBox1.SelectedItem!).RecordIndex;
        if (!_host.Confirm($"是否确认删除人物数据 {index} ？")) return;
        try { if (_host.HumDataDB.Open()) _host.HumDataDB.Delete(index); }
        finally { _host.HumDataDB.Close(); }
    }

    public void BtnRebuildClick(object? sender = null, EventArgs? e = null)
    {
        if (!_host.Confirm("在重建数据库过程中，数据库服务器将停止工作，是否确认继续？")) return;
        _host.HumDataDB.Rebuild();
        _host.ShowInformation("数据库重建完成！！！");
    }

    public void BtnBlankCountClick(object? sender = null, EventArgs? e = null)
    {
        _listBox1.Items.Clear();
        _listBox2.Items.Clear();
    }

    public void BtnAddClick(object? sender = null, EventArgs? e = null) => _host.RequestNewCharacterName();

    // The original BtnAddFromFileClick contains only commented disassembly and is a no-op.
    public void BtnAddFromFileClick() { }

    public void FormCreate()
    {
        if (_created) return;
        _timer.Interval = _host.TimerInterval;
        _timer.Enabled = true;
        _clearIndex = _clearCount = _clearItemCount = 0;
        _created = true;
    }

    public void BtnAutoCleanClick(object? sender = null, EventArgs? e = null)
    {
        _host.AutoClearEnabled = !_host.AutoClearEnabled;
        _btnAutoClean.Text = _host.AutoClearEnabled ? "自动清理" : "已停止清理";
    }

    public void Timer1Timer(object? sender = null, EventArgs? e = null)
    {
        if (!_host.AutoClearEnabled) return;
        var thresholds = new (ushort Months, ushort Days, ushort Level)[3];
        var source = _host.AutoCleanLimits;
        if (_ckLv1.Checked && source.Count > 0) thresholds[0] = (source[0].Months, source[0].Days, source[0].Level);
        if (_ckLv7.Checked && source.Count > 1) thresholds[1] = (source[1].Months, source[1].Days, source[1].Level);
        if (_ckLv14.Checked && source.Count > 2) thresholds[2] = (source[2].Months, source[2].Days, source[2].Level);

        var dates = Wave9_063_AutoCleanClockSamplingPolicy.CaptureThresholdDates(
            () => _host.Now, thresholds);
        _clearRecordCount = 0;
        var removedName = string.Empty;
        try
        {
            if (_host.HumDataDB.Open())
            {
                _clearRecordCount = _host.HumDataDB.Count;
                if (_clearIndex < _clearRecordCount)
                {
                    var result = _host.HumDataDB.Get(_clearIndex, out var record);
                    if (result >= 0)
                    {
                        var thresholdDates = new[] { dates.OneMonth, dates.SevenMonth, dates.FourteenMonth };
                        var expired = Enumerable.Range(0, 3).Any(i => record.CreateDate < thresholdDates[i] && record.Level <= thresholds[i].Level);
                        if (expired)
                        {
                            removedName = record.Name;
                            _host.HumDataDB.Delete(result);
                            _clearCount++;
                        }
                        else if (ClearHumanItem(record))
                        {
                            _host.HumDataDB.Update(_clearIndex, record);
                        }
                        // The source increments even on deletion. Since deletion compacts the DB,
                        // the following item is skipped until the next wrap.
                        _clearIndex++;
                    }
                }
                else _clearIndex = 0;
            }
        }
        finally { _host.HumDataDB.Close(); }
        if (removedName.Length > 0) _host.DeleteOnlineCharacter(removedName);
    }

    public bool ClearHumanItem(HumDataInfo record)
    {
        var cleared = new List<HumItem>();
        ClearItems(record.HumItems, cleared);
        ClearItems(record.HumAddItems, cleared);
        ClearItems(record.BagItems, cleared);
        ClearItems(record.StorageItems, cleared);
        if (cleared.Count == 0) return false;
        _clearItemCount += cleared.Count;

        // Source starts with the existing log and inserts each encounter at row 0.
        // Hence newly cleared items appear in reverse traversal order ahead of older rows.
        var current = _host.ReadClearItemLog();
        for (var i = 0; i < cleared.Count; i++)
        {
            var item = cleared[i];
            current.Insert(0, string.Concat(record.CharacterName, "\t", item.Index.ToString(CultureInfo.InvariantCulture), "\t", item.MakeIndex.ToString(CultureInfo.InvariantCulture)));
        }
        _host.SaveClearItemLog(current);
        return true;
    }

    private void ClearItems(IList<HumItem> items, List<HumItem> cleared)
    {
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.Index == 0 || !_host.IsClearMakeIndex(item.MakeIndex)) continue;
            cleared.Add(item);
            items[i] = item with { Index = 0 };
        }
    }

    public void BtnCopyRcdClick(object? sender = null, EventArgs? e = null)
    {
        var request = _host.RequestCopyRecord();
        if (request is null) return;
        var value = request.Value;
        if (_host.CopyHumanData(value.SourceName, value.DestinationName, value.UserId))
            _host.ShowInformation(value.SourceName + " -> " + value.DestinationName + " 复制成功！！！");
    }

    public void BtnCopyNewClick(object? sender = null, EventArgs? e = null)
    {
        var request = _host.RequestCopyRecord();
        if (request is null) return;
        var value = request.Value;
        if (_host.NewCharacterData(value.DestinationName, 0, 0, 0, false) &&
            _host.CopyHumanData(value.SourceName, value.DestinationName, value.UserId))
            _host.ShowInformation(value.SourceName + " -> " + value.DestinationName + " 复制成功！！！");
    }

    public void FormDestroy()
    {
        if (!_created) return;
        _timer.Stop();
        _created = false;
    }

    public static DateTime GetDateTime(DateTime now, ushort monthCount, ushort dayCount)
    {
        var year = unchecked((ushort)now.Year);
        var month = unchecked((ushort)now.Month);
        var day = unchecked((ushort)now.Day);
        for (var i = 0; i < monthCount; i++)
        {
            if (month > 1) month--;
            else { month = 12; year = unchecked((ushort)(year - 1)); }
        }
        for (var i = 0; i < dayCount; i++)
        {
            if (day > 1) day--;
            else
            {
                day = 28;
                if (month > 1) month--;
                else { month = 12; year = unchecked((ushort)(year - 1)); }
            }
        }
        return new DateTime(year, month, day); // EncodeDate raises for impossible day/month combinations.
    }

    private void InitializeForm()
    {
        SuspendLayout();
        Text = "人物数据库浏览器";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(585, 260);
        Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);
        _listBox1.SetBounds(16, 8, 345, 182);
        _listBox2.SetBounds(368, 8, 120, 182);
        _edFind.SetBounds(16, 198, 220, 22);
        _btnAdd.SetBounds(8, 8, 89, 25);
        _btnDel.SetBounds(8, 38, 89, 25);
        _btnRebuild.SetBounds(8, 68, 89, 25);
        _btnBlankCount.SetBounds(104, 68, 105, 25);
        _btnAutoClean.SetBounds(8, 98, 105, 25);
        _btnCopyRcd.SetBounds(8, 128, 89, 25);
        _btnCopyNew.SetBounds(8, 158, 89, 25);
        _ckLv1.SetBounds(216, 198, 130, 22);
        _ckLv7.SetBounds(346, 198, 135, 22);
        _ckLv14.SetBounds(480, 198, 100, 22);
        _ckLv1.Checked = _ckLv7.Checked = _ckLv14.Checked = true;
        Controls.AddRange([_listBox1, _listBox2, _edFind, _btnAdd, _btnDel, _btnRebuild, _btnBlankCount, _btnAutoClean, _btnCopyRcd, _btnCopyNew, _ckLv1, _ckLv7, _ckLv14]);
        ResumeLayout(false);
    }

    private sealed record CharacterEntry(string Name, int RecordIndex)
    {
        public override string ToString() => Name;
    }
}
