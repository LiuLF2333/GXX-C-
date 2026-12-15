// C# port of GameOfGeeM2/LogDataServer/LogManage.pas.
// The form uses WinForms controls in place of RzDateTimeEdit and VirtualTreeView.
// Log records retain the original .nlf binary layout (little-endian integers,
// byte-counted ANSI strings and an 8-byte Delphi TDateTime/OA date).

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LogDataServer;

public enum LogActorType : byte
{
    None = 0,
    Human = 1,
    DummyHuman = 2,
    Hero = 3,
    DummyHero = 4,
    PlayMonster = 5,
    Monster = 6
}

public sealed record LogAction(byte Id, string Text);

/// <summary>Small SysUtils text-conversion compatibility helpers used by LogManage.</summary>
internal static class DelphiLogText
{
    // Delphi SysUtils.Trim removes leading/trailing characters U+0000..U+0020;
    // .NET string.Trim removes a broader Unicode whitespace set.
    public static string Trim(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= ' ') start++;
        while (end >= start && value[end] <= ' ') end--;
        return start == 0 && end == value.Length - 1 ? value : value.Substring(start, end - start + 1);
    }

    // SysUtils.StrToIntDef accepts a leading '$' hexadecimal integer as well as
    // signed decimal input. The standard signed-hex parse preserves Delphi's
    // 32-bit Integer bit pattern, including values above Int32.MaxValue.
    public static bool TryParseInteger(string? value, out int result)
    {
        string trimmed = Trim(value);
        if (trimmed.StartsWith('$'))
            return int.TryParse(trimmed.AsSpan(1), NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out result);
        return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }
}

public sealed record LogEntry(
    int Index,
    int ServerNumber,
    int ServerIndex,
    uint Action,
    string MapName,
    int X,
    int Y,
    string ObjectName,
    LogActorType ObjectType,
    string ItemName,
    int ItemIndex,
    string ActionObjectName,
    int Data1,
    int Data2,
    string Description,
    DateTime Timestamp);

/// <summary>Options matching the original form's date, action and text filters.</summary>
public sealed class LogSearchOptions
{
    public DateTime StartDate { get; init; } = DateTime.Today;
    public DateTime EndDate { get; init; } = DateTime.Today;
    public bool FilterObjectName { get; init; }
    public string ObjectName { get; init; } = string.Empty;
    public bool FilterObjectType { get; init; }
    public LogActorType ObjectType { get; init; }
    public bool FilterActionObjectName { get; init; }
    public string ActionObjectName { get; init; } = string.Empty;
    public bool FilterItemName { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public bool FilterItemId { get; init; }
    public int ItemId { get; init; }
    public IReadOnlySet<byte> Actions { get; init; } = new HashSet<byte>(
        Enumerable.Range(1, 27).Select(x => (byte)x)
            .Concat(Enumerable.Range(50, 9).Select(x => (byte)x))
            .Concat(new byte[] { 60, 61, 70, 71, 72, 73 }));
}

/// <summary>
/// Log search and export window. Call <see cref="ShowLogManage(IWin32Window?)"/>
/// from the host in place of showing the Delphi global FrmLogManage.
/// </summary>
[DesignerCategory("Form")]
public sealed partial class LogManageForm : Form
{
    private static readonly string[] ActorTypeNames = ["-", "人物", "假人", "英雄", "假人英雄", "人形怪", "怪物"];
    /// <summary>Use the same Windows ANSI code page as the Delphi process when it differs from current culture.</summary>
    public static Encoding LegacyEncoding { get; set; } = CreateLegacyEncoding();
    private DateTimePicker _begin = null!;
    private DateTimePicker _end = null!;
    private CheckBox _filterObject = null!;
    private TextBox _objectName = null!;
    private CheckBox _filterType = null!;
    private ComboBox _objectType = null!;
    private CheckBox _filterActionObject = null!;
    private TextBox _actionObjectName = null!;
    private CheckBox _filterItem = null!;
    private TextBox _itemName = null!;
    private CheckBox _filterItemId = null!;
    private TextBox _itemId = null!;
    private CheckedListBox _actions = null!;
    private DataGridView _grid = null!;
    private Button _start = null!;
    private ToolStripStatusLabel _fileStatus = null!;
    private ToolStripStatusLabel _resultStatus = null!;
    private ToolStripStatusLabel _taskStatus = null!;
    private ContextMenuStrip _menu = null!;
    private readonly string _baseDirectory;
    private IReadOnlyList<LogEntry> _entries = Array.Empty<LogEntry>();
    private CancellationTokenSource? _searchCancellation;
    private bool _closing;

    public LogManageForm() : this(null) { }

    public LogManageForm(string? baseDirectory)
    {
        _baseDirectory = string.IsNullOrWhiteSpace(baseDirectory) ? @".\BaseDir" : baseDirectory;
        InitializeComponent();
        PopulateActions();
        foreach (var pair in Enum.GetValues<LogActorType>().Select((value, index) => (value, index)))
            _objectType.Items.Add(ActorTypeNames[pair.index]);
        _objectType.SelectedIndex = 0;
        _begin.ValueChanged += (_, _) => { if (_begin.Value.Date > _end.Value.Date) _end.Value = _begin.Value.Date; };
        _end.ValueChanged += (_, _) => { if (_end.Value.Date < _begin.Value.Date) _end.Value = _begin.Value.Date; };
        _start.Click += async (_, _) => await StartOrCancelSearchAsync();
        _copyCell.Click += (_, _) => CopyFocusedCell();
        _copyRows.Click += (_, _) => CopySelectedRows();
        _exportRows.Click += (_, _) => ExportEntries(SelectedEntries());
        _exportAll.Click += (_, _) => ExportEntries(VisibleEntries());
        _grid.CellDoubleClick += (_, _) => CopyFocusedCell();
        _grid.KeyDown += GridKeyDown;
        _grid.CellFormatting += GridCellFormatting;
        _menu.Opening += (_, _) => UpdateMenuItems();
        FormClosing += (_, _) => { _closing = true; _searchCancellation?.Cancel(); };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }

    public IReadOnlyList<LogEntry> Entries => _entries;

    public static void ShowLogManage(IWin32Window? owner = null, string? baseDirectory = null)
    {
        using var form = new LogManageForm(baseDirectory);
        if (owner is null) form.ShowDialog(); else form.ShowDialog(owner);
    }

    public async Task<IReadOnlyList<LogEntry>> SearchAsync(LogSearchOptions options, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.EndDate.Date < options.StartDate.Date)
            throw new ArgumentException("结束日期不能早于开始日期。", nameof(options));
        if (options.FilterItemId && options.ItemId <= 0)
            throw new ArgumentException("物品ID必须是正整数。", nameof(options));

        var files = FindLogFiles(_baseDirectory, options.StartDate.Date, options.EndDate.Date);
        var results = new ConcurrentBag<(long SortKey, LogEntry Entry)>();
        var completed = 0;
        await Parallel.ForEachAsync(files.Select((path, index) => (path, index)),
            new ParallelOptions { CancellationToken = cancellationToken, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) },
            (work, token) =>
            {
                progress?.Report(work.path);
                foreach (var (recordIndex, entry) in ReadLogFile(work.path, work.index, token))
                {
                    if (Matches(entry, options))
                        results.Add(((long)work.index * 1_000_000L + recordIndex, entry));
                }
                Interlocked.Increment(ref completed);
                progress?.Report($"{completed}/{files.Count} 个文件");
                return ValueTask.CompletedTask;
            });

        return results.OrderBy(x => x.SortKey)
            .Select((x, index) => x.Entry with { Index = index })
            .ToArray();
    }

    public static IReadOnlyList<string> FindLogFiles(string baseDirectory, DateTime startDate, DateTime endDate)
    {
        var files = new List<string>();
        for (var day = startDate.Date; day <= endDate.Date; day = day.AddDays(1))
        {
            var directory = Path.Combine(baseDirectory, $"{day.Year}-{day.Month:00}-{day.Day:00}");
            if (!Directory.Exists(directory)) continue;
            files.AddRange(Directory.EnumerateFiles(directory, "*.nlf", SearchOption.TopDirectoryOnly)
                .Where(path => Path.GetFileName(path).StartsWith("log-", StringComparison.OrdinalIgnoreCase)));
        }
        return files;
    }

    public static IReadOnlyList<string> FindLogFiles(DateTime startDate, DateTime endDate, string? baseDirectory = null) =>
        FindLogFiles(baseDirectory ?? @".\BaseDir", startDate, endDate);

    public static IEnumerable<(int RecordIndex, LogEntry Entry)> ReadLogFile(string path, int taskId = 0, CancellationToken cancellationToken = default)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new BinaryReader(stream, LegacyEncoding, leaveOpen: false);
        var recordIndex = 0;
        while (stream.Position < stream.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!TryReadEntry(reader, taskId * 1_000_000 + recordIndex + 1, out var entry)) yield break;
            recordIndex++;
            yield return (recordIndex, entry);
        }
    }

    private static bool TryReadEntry(BinaryReader reader, int index, out LogEntry entry)
    {
        entry = default!;
        try
        {
            var serverNumber = reader.ReadInt32();
            var serverIndex = reader.ReadInt32();
            var action = reader.ReadUInt32();
            var mapName = ReadLengthPrefixedAnsi(reader);
            var x = reader.ReadInt32();
            var y = reader.ReadInt32();
            var objectName = ReadLengthPrefixedAnsi(reader);
            var actorRaw = reader.ReadByte();
            var actor = actorRaw <= (byte)LogActorType.Monster ? (LogActorType)actorRaw : LogActorType.None;
            var itemName = ReadLengthPrefixedAnsi(reader);
            var itemIndex = reader.ReadInt32();
            var actionObjectName = ReadLengthPrefixedAnsi(reader);
            var data1 = reader.ReadInt32();
            var data2 = reader.ReadInt32();
            var description = ReadLengthPrefixedAnsi(reader);
            var timestamp = DateTime.FromOADate(reader.ReadDouble());
            entry = new LogEntry(index, serverNumber, serverIndex, action, mapName, x, y, objectName, actor,
                itemName, itemIndex, actionObjectName, data1, data2, description, timestamp);
            return true;
        }
        catch (EndOfStreamException) { return false; } // Delphi search stops on a truncated trailing record.
        catch (ArgumentOutOfRangeException) { return false; } // Corrupt Delphi TDateTime value.
        catch (IOException) { return false; }
    }

    public static string GetActionText(uint action)
    {
        var id = (byte)(action & 0xff);
        return ActionCatalog.FirstOrDefault(x => x.Id == id)?.Text ?? "无法分析";
    }

    public static string FormatExportLine(LogEntry entry) => string.Join('\t',
        entry.Index.ToString(CultureInfo.InvariantCulture), GetActionText(entry.Action), entry.MapName,
        entry.X.ToString(CultureInfo.InvariantCulture), entry.Y.ToString(CultureInfo.InvariantCulture),
        entry.ObjectName, ActorTypeNames[(int)entry.ObjectType], entry.ItemName,
        entry.ItemIndex.ToString(CultureInfo.InvariantCulture), entry.ActionObjectName,
        entry.Data1.ToString(CultureInfo.InvariantCulture), entry.Data2.ToString(CultureInfo.InvariantCulture),
        entry.Description, entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));

    private static bool Matches(LogEntry entry, LogSearchOptions options) =>
        (options.Actions.Contains((byte)(entry.Action & 0xff)) ||
            options.Actions.Contains((byte)((entry.Action >> 8) & 0xff))) &&
        (!options.FilterObjectName || entry.ObjectName.Contains(options.ObjectName, StringComparison.CurrentCultureIgnoreCase)) &&
        (!options.FilterObjectType || entry.ObjectType == options.ObjectType) &&
        (!options.FilterActionObjectName || entry.ActionObjectName.Contains(options.ActionObjectName, StringComparison.CurrentCultureIgnoreCase)) &&
        (!options.FilterItemName || entry.ItemName.Contains(options.ItemName, StringComparison.CurrentCultureIgnoreCase)) &&
        (!options.FilterItemId || entry.ItemIndex == options.ItemId);

    private static string ReadLengthPrefixedAnsi(BinaryReader reader)
    {
        var byteLength = reader.ReadInt32();
        if (byteLength <= 0) return string.Empty;
        if (byteLength > 16 * 1024 * 1024)
            throw new IOException($"Invalid .nlf string length: {byteLength}.");
        var bytes = reader.ReadBytes(byteLength);
        if (bytes.Length != byteLength) throw new EndOfStreamException();
        return LegacyEncoding.GetString(bytes);
    }

    private static Encoding CreateLegacyEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // Delphi's AnsiString/TStringList and the .nlf reader use the process
        // Windows ACP (GetACP), not the current .NET thread culture's ANSI
        // code page.  A user may switch CultureInfo after process startup;
        // that must not change how legacy log bytes are decoded.
        try
        {
            int codePage = GetACP();
            return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        catch { return Encoding.Latin1; }
    }

    [DllImport("kernel32.dll")]
    private static extern int GetACP();

    private void PopulateActions()
    {
        foreach (var action in ActionCatalog)
            _actions.Items.Add(action, true);
        _actions.DisplayMember = nameof(LogAction.Text);
    }

    private async Task StartOrCancelSearchAsync()
    {
        if (_searchCancellation is not null)
        {
            _searchCancellation.Cancel();
            _start.Enabled = false;
            _taskStatus.Text = "正在停止…";
            return;
        }

        var objectName = DelphiLogText.Trim(_objectName.Text);
        var actionObjectName = DelphiLogText.Trim(_actionObjectName.Text);
        var itemName = DelphiLogText.Trim(_itemName.Text);
        var itemIdText = DelphiLogText.Trim(_itemId.Text);
        if (_filterObject.Checked && objectName.Length == 0) { Warn("请输入查询的人物名称 ！！！", _objectName); return; }
        if (_filterActionObject.Checked && actionObjectName.Length == 0) { Warn("请输入查询的交易对象 ！！！", _actionObjectName); return; }
        if (_filterItem.Checked && itemName.Length == 0) { Warn("请输入查询的物品名称 ！！！", _itemName); return; }
        if (_filterItemId.Checked && itemIdText.Length == 0) { Warn("请输入查询的物品ID ！！！", _itemId); return; }
        var itemId = DelphiLogText.TryParseInteger(itemIdText, out var parsedId) ? parsedId : 0;
        if (_filterItemId.Checked && itemId <= 0) { Warn("物品ID必须是正整数 ！！！", _itemId); return; }

        var options = new LogSearchOptions
        {
            StartDate = _begin.Value.Date,
            EndDate = _end.Value.Date,
            FilterObjectName = _filterObject.Checked,
            ObjectName = objectName,
            FilterObjectType = _filterType.Checked,
            ObjectType = (LogActorType)_objectType.SelectedIndex,
            FilterActionObjectName = _filterActionObject.Checked,
            ActionObjectName = actionObjectName,
            FilterItemName = _filterItem.Checked,
            ItemName = itemName,
            FilterItemId = _filterItemId.Checked,
            ItemId = itemId,
            Actions = _actions.CheckedItems.Cast<LogAction>().Select(a => a.Id).ToHashSet()
        };

        _entries = Array.Empty<LogEntry>();
        _grid.DataSource = null;
        _resultStatus.Text = string.Empty;
        _fileStatus.Text = string.Empty;
        var files = FindLogFiles(_baseDirectory, options.StartDate, options.EndDate);
        if (files.Count == 0)
        {
            _taskStatus.Text = "查询已完成";
            return;
        }

        _searchCancellation = new CancellationTokenSource();
        _start.Text = "停止查询";
        _start.Enabled = true;
        var progress = new Progress<string>(s =>
        {
            if (s.Contains("/", StringComparison.Ordinal)) _taskStatus.Text = s;
            else _fileStatus.Text = s;
        });
        try
        {
            _entries = await SearchAsync(options, progress, _searchCancellation.Token);
            if (!_closing)
            {
                _grid.DataSource = _entries.Select(ToDisplay).ToList();
                _taskStatus.Text = "查询已完成";
                _resultStatus.Text = $"共 {_entries.Count} 条";
            }
        }
        catch (OperationCanceledException)
        {
            _taskStatus.Text = "查询已停止";
        }
        catch (Exception ex)
        {
            _taskStatus.Text = "查询失败";
            MessageBox.Show(this, ex.Message, "日志查询", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _searchCancellation.Dispose();
            _searchCancellation = null;
            _start.Text = "开始查询";
            _start.Enabled = true;
            _fileStatus.Text = string.Empty;
        }
    }

    private static DisplayEntry ToDisplay(LogEntry entry) => new(entry);

    private void Warn(string message, Control focus)
    {
        MessageBox.Show(this, message, "提示信息", MessageBoxButtons.OK, MessageBoxIcon.Question);
        focus.Focus();
    }

    private void GridKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.C)
        {
            if (_grid.SelectedRows.Count > 1) CopySelectedRows(); else CopyFocusedCell();
            e.Handled = true;
        }
    }

    private void CopyFocusedCell()
    {
        if (_grid.CurrentCell is { } cell && cell.Value is not null)
            Clipboard.SetText(Convert.ToString(cell.Value, CultureInfo.CurrentCulture) ?? string.Empty);
    }

    private void CopySelectedRows()
    {
        var text = string.Join(Environment.NewLine, SelectedEntries().Select(FormatExportLine));
        if (text.Length > 0) Clipboard.SetText(text);
    }

    private void UpdateMenuItems()
    {
        if (_menu.Items.Count < 4) return;
        _menu.Items[0].Enabled = _grid.CurrentCell is not null;
        _menu.Items[1].Enabled = _grid.SelectedRows.Count > 0;
        _menu.Items[3].Enabled = _grid.SelectedRows.Count > 0;
        if (_grid.CurrentCell is { } cell)
            _menu.Items[0].Text = $"复制 \"{cell.Value}\"";
        _menu.Items[4].Enabled = _grid.Rows.Count > 0;
    }

    private IEnumerable<LogEntry> SelectedEntries() => _grid.SelectedRows.Cast<DataGridViewRow>()
        .OrderBy(row => row.Index).Select(row => row.DataBoundItem).OfType<DisplayEntry>().Select(x => x.Source);

    private IEnumerable<LogEntry> VisibleEntries() => _grid.Rows.Cast<DataGridViewRow>()
        .Select(row => row.DataBoundItem).OfType<DisplayEntry>().Select(x => x.Source);

    private void ExportEntries(IEnumerable<LogEntry> entries)
    {
        var lines = entries.Select(FormatExportLine).ToArray();
        if (lines.Length == 0) return;
        using var dialog = new SaveFileDialog { Filter = "文本文件(*.txt)|*.txt", Title = "导出日志数据", DefaultExt = "txt", AddExtension = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var path = Path.ChangeExtension(dialog.FileName, ".txt");
        // Delphi TStringList.SaveToFile wrote the system ANSI encoding without a UTF-8 BOM.
        File.WriteAllLines(path, lines, LegacyEncoding);
    }

    private void GridCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex >= 0 && e.RowIndex % 2 != 0)
            _grid.Rows[e.RowIndex].DefaultCellStyle.BackColor = System.Drawing.Color.FromArgb(247, 251, 255);
    }

    protected override void WndProc(ref Message m)
    {
        const int WmSysCommand = 0x0112;
        const int ScMinimize = 0xF020;
        if (m.Msg == WmSysCommand && (m.WParam.ToInt64() & 0xFFF0) == ScMinimize)
        {
            Hide(); // Mirrors the Delphi WM_SYSCOMMAND handler.
            return;
        }
        base.WndProc(ref m);
    }

    private void SortByColumn(int column)
    {
        if (column < 0 || column >= _grid.Columns.Count || _grid.DataSource is not List<DisplayEntry> rows) return;
        var direction = _grid.Columns[column].HeaderCell.SortGlyphDirection == SortOrder.Ascending ? SortOrder.Descending : SortOrder.Ascending;
        var sorted = direction == SortOrder.Ascending ? rows.OrderBy(x => x.Value(column)).ToList() : rows.OrderByDescending(x => x.Value(column)).ToList();
        foreach (DataGridViewColumn col in _grid.Columns) col.HeaderCell.SortGlyphDirection = SortOrder.None;
        _grid.Columns[column].HeaderCell.SortGlyphDirection = direction;
        _grid.DataSource = sorted;
    }

    private sealed class DisplayEntry(LogEntry source)
    {
        public LogEntry Source { get; } = source;
        public int Index => Source.Index;
        public string Action => GetActionText(Source.Action);
        public string MapName => Source.MapName;
        public int X => Source.X;
        public int Y => Source.Y;
        public string ObjectName => Source.ObjectName;
        public string ObjectType => ActorTypeNames[(int)Source.ObjectType];
        public string ItemName => Source.ItemName;
        public int ItemIndex => Source.ItemIndex;
        public string ActionObjectName => Source.ActionObjectName;
        public int Data1 => Source.Data1;
        public int Data2 => Source.Data2;
        public string Description => Source.Description;
        public DateTime Timestamp => Source.Timestamp;
        public object Value(int column) => column switch
        {
            0 => Index, 1 => Action, 2 => MapName, 3 => X, 4 => Y, 5 => ObjectName, 6 => ObjectType,
            7 => ItemName, 8 => ItemIndex, 9 => ActionObjectName, 10 => Data1, 11 => Data2, 12 => Description, _ => Timestamp
        };
    }

    private static readonly LogAction[] ActionCatalog = [
        new(1,"炼制物品"), new(2,"制造物品"), new(3,"NPC给予"), new(4,"NPC回收"), new(5,"捡取物品"), new(6,"丢弃物品"), new(7,"挖到物品"),
        new(8,"掉落物品"), new(9,"物品消失"), new(10,"卖出物品"), new(11,"买入物品"), new(22,"卖出费用"), new(23,"买入费用"),
        new(12,"镶嵌物品"), new(13,"拆开镶嵌"), new(14,"物品升级"), new(15,"交易物品"), new(16,"挑战物品"), new(17,"放入物品"),
        new(18,"取回物品"), new(19,"移动物品"), new(20,"拆分物品"), new(21,"叠加物品"), new(24,"物品更新"), new(25,"穿戴装备"),
        new(26,"脱下装备"), new(27,"命令爆出"), new(60,"城堡存钱"), new(61,"城堡取钱"), new(50,"金币改变"), new(51,"元宝改变"),
        new(52,"游戏点改变"), new(53,"金刚石改变"), new(54,"灵符改变"), new(55,"声望改变"), new(56,"荣誉值改变"), new(57,"等级改变"),
        new(58,"属性点改变"), new(70,"人物死亡"), new(71,"人物上线"), new(72,"人物下线"), new(73,"角色交易")
    ];
}
