using System.Diagnostics;
using System.ComponentModel;
using System.Text;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Data contract for an NPC script entry. The original Delphi editor kept live TMerchant/TNormNpc
/// references from M2Engine; this model keeps the editor independent of those Delphi globals.
/// </summary>
public sealed class MerchantScriptEntry
{
    public string CharacterName { get; init; } = "";
    public string ScriptName { get; init; } = "";
    public string MapName { get; init; } = "";
    public int X { get; init; }
    public int Y { get; init; }
    public bool IsGlobalNpc { get; init; }
    public string EnvironmentMapName { get; init; } = "";
    public Action? ClearScript { get; init; }
    public Action? ReloadScript { get; init; }
    public override string ToString() => $"{ScriptName}-{MapName}({X}:{Y})";
}

/// <summary>
/// WinForms migration of Delphi unit fTxtEditor. SynEdit and Raize controls are represented by
/// RichTextBox, TreeView, CheckedListBox, and standard WinForms panels. Game-engine NPC reloads
/// are exposed as callbacks because their original M2Engine globals are not part of this unit.
/// </summary>
public sealed class TfrmTXTEditor : Form
{
    private const string HistoryFileName = "EditorHisory.txt"; // Retain the historical on-disk name.
    private readonly ToolStrip _toolStrip = new();
    private readonly RichTextBox _editor = new();
    private readonly ListBox _files = new();
    private readonly TreeView _directories = new();
    private readonly ListBox _history = new();
    private readonly CheckedListBox _npcs = new();
    private readonly TreeView _sections = new();
    private readonly TabControl _toolTabs = new();
    private readonly TextBox _toolSearch = new();
    private readonly StatusStrip _status = new();
    private readonly ToolStripStatusLabel _fileStatus = new();
    private readonly ToolStripStatusLabel _editorStatus = new();
    private readonly OpenFileDialog _openDialog = new();
    private readonly List<MerchantScriptEntry> _merchantEntries = new();
    private string _currentFile = "";
    private int _currentNpcIndex = -1;
    private int _searchIndex = -1;
    private bool _callModified;
    private bool _searchFromCaret;
    private bool _searchTextAtCaret = true;
    private string _searchText = "";
    private string _replaceText = "";
    private string _searchTextHistory = "";
    private string _replaceTextHistory = "";
    private bool _searchBackwards;
    private bool _searchCaseSensitive;
    private bool _searchSelectionOnly;
    private bool _searchWholeWords;
    private bool _searchRegex;
    private Encoding _fileEncoding = new UTF8Encoding(false);
    private bool _fileHasBom;

    [DllImport("kernel32.dll")]
    private static extern uint GetACP();

    public TfrmTXTEditor()
    {
        Text = "简易脚本编辑器";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new System.Drawing.Size(1284, 711);
        MinimumSize = new System.Drawing.Size(1000, 600);
        Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
        BuildUi();
        Load += (_, _) => InitializeEditor();
        FormClosing += HandleFormClosing;
        FormClosed += (_, _) => SaveHistory();
    }

    /// <summary>Root of Envir. Defaults to &lt;application directory&gt;\Envir.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string EnvirDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Envir");

    /// <summary>Called after one NPC script has been saved and marked for reload.</summary>
    public event Action<MerchantScriptEntry>? NpcReloadRequested;

    /// <summary>Called by the host application's equivalent of MENU_CONTROL_RELOAD_NPCClick.</summary>
    public event Action? AllNpcReloadRequested;

    public IReadOnlyList<MerchantScriptEntry> MerchantEntries => _merchantEntries;
    public string CurrentFile => _currentFile;
    public RichTextBox ScriptEditor => _editor;
    public CheckedListBox NpcList => _npcs;

    public void SetMerchantEntries(IEnumerable<MerchantScriptEntry> entries)
    {
        _merchantEntries.Clear();
        _merchantEntries.AddRange(entries.Where(e => !(e.MapName == "0" && e.X == 0 && e.Y == 0)));
        _npcs.Items.Clear();
        foreach (var entry in _merchantEntries)
            _npcs.Items.Add(entry);
    }

    private void BuildUi()
    {
        _toolStrip.Dock = DockStyle.Top;
        _toolStrip.GripStyle = ToolStripGripStyle.Hidden;
        AddToolButton("保存", SaveCurrentFile, Keys.Control | Keys.S);
        _toolStrip.Items.Add(new ToolStripSeparator());
        AddToolButton("查找", () => ShowSearchDialog(false), Keys.Control | Keys.F);
        AddToolButton("上一个", () => SearchNext(backwards: true));
        AddToolButton("下一个", () => SearchNext(backwards: false), Keys.F3);
        AddToolButton("替换", () => ShowSearchDialog(true), Keys.Control | Keys.H);
        _toolStrip.Items.Add(new ToolStripSeparator());
        AddToolButton("撤销", () => { if (_editor.CanUndo) _editor.Undo(); }, Keys.Control | Keys.Z);
        AddToolButton("重做", () => { if (_editor.CanRedo) _editor.Redo(); }, Keys.Control | Keys.Y);
        _toolStrip.Items.Add(new ToolStripSeparator());
        AddToolButton("整理格式", FormatScript);
        AddToolButton("帮助", () => OpenExternal("https://gxxm2.com/#/technical"));

        var root = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 220, FixedPanel = FixedPanel.Panel1 };
        var left = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 410 };
        _directories.Dock = DockStyle.Fill;
        _directories.AfterSelect += (_, e) => PopulateFiles(e.Node?.Tag as string);
        _files.Dock = DockStyle.Fill;
        _files.DoubleClick += (_, _) => { if (_files.SelectedItem is string file) LoadScriptTxt(file); };
        var browsePanel = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 205 };
        browsePanel.Panel1.Controls.Add(_directories);
        browsePanel.Panel2.Controls.Add(_files);
        left.Panel1.Controls.Add(browsePanel);
        var historyGroup = new GroupBox { Text = "历史打开脚本", Dock = DockStyle.Fill };
        _history.Dock = DockStyle.Fill;
        _history.DoubleClick += (_, _) => { if (_history.SelectedItem is HistoryEntry h) LoadScriptTxt(h.Path); };
        historyGroup.Controls.Add(_history);
        var clearHistory = new LinkLabel { Text = "清空历史", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new System.Drawing.Point(125, 2) };
        clearHistory.Click += (_, _) => _history.Items.Clear();
        historyGroup.Controls.Add(clearHistory);
        left.Panel2.Controls.Add(historyGroup);
        root.Panel1.Controls.Add(left);

        _editor.Dock = DockStyle.Fill;
        _editor.AcceptsTab = true;
        _editor.WordWrap = false;
        _editor.Font = new System.Drawing.Font("Courier New", 10F);
        _editor.BackColor = System.Drawing.Color.FromArgb(224, 224, 224);
        _editor.DetectUrls = false;
        _editor.HideSelection = false;
        _editor.ScrollBars = RichTextBoxScrollBars.Both;
        _editor.ContextMenuStrip = BuildEditorMenu();
        _editor.SelectionChanged += (_, _) => UpdateEditorStatus();
        var editorPanel = new Panel { Dock = DockStyle.Fill };
        _fileStatus.Spring = true;
        _fileStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        _status.Items.Add(_fileStatus);
        _status.Items.Add(_editorStatus);
        _status.Dock = DockStyle.Top;
        editorPanel.Controls.Add(_editor);
        editorPanel.Controls.Add(_status);
        root.Panel2.Controls.Add(editorPanel);

        var outer = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 1038, FixedPanel = FixedPanel.Panel2 };
        outer.Panel1.Controls.Add(root);
        var right = new Panel { Dock = DockStyle.Fill };
        var searchPanel = new Panel { Dock = DockStyle.Top, Height = 36 };
        searchPanel.Controls.Add(new Label { Text = "搜索：", AutoSize = true, Left = 5, Top = 10 });
        _toolSearch.SetBounds(48, 6, 104, 24);
        searchPanel.Controls.Add(_toolSearch);
        var searchButton = new Button { Text = "查找", Left = 155, Top = 5, Width = 50, Height = 26, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        searchButton.Click += (_, _) => SearchToolHandler(_toolSearch.Text);
        searchPanel.Controls.Add(searchButton);
        var loopButton = new Button { Text = "继续", Left = 207, Top = 5, Width = 50, Height = 26, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        loopButton.Click += (_, _) => { if (_searchIndex >= 0) SearchToolHandler(_toolSearch.Text, _searchIndex); };
        searchPanel.Controls.Add(loopButton);
        _toolTabs.Dock = DockStyle.Fill;
        var npcTab = new TabPage("版本NPC列表");
        _npcs.Dock = DockStyle.Fill;
        _npcs.CheckOnClick = true;
        _npcs.DoubleClick += (_, _) => OpenSelectedNpc();
        npcTab.Controls.Add(_npcs);
        var npcButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, FlowDirection = FlowDirection.RightToLeft };
        var reload = new Button { Text = "重载NPC脚本" };
        reload.Click += (_, _) => ReloadCheckedNpcs();
        var external = new Button { Text = "外部打开" };
        external.Click += (_, _) => OpenSelectedNpcExternally();
        var move = new Button { Text = "复制移动命令" };
        move.Click += (_, _) => CopyNpcMoveCommand();
        npcButtons.Controls.Add(reload); npcButtons.Controls.Add(external); npcButtons.Controls.Add(move);
        npcTab.Controls.Add(npcButtons);
        _toolTabs.TabPages.Add(npcTab);
        var navTab = new TabPage("脚本段导航");
        _sections.Dock = DockStyle.Fill;
        _sections.NodeMouseDoubleClick += (_, e) => { if (e.Node is not null) SectionTargeting(e.Node.Text); };
        navTab.Controls.Add(_sections);
        _toolTabs.TabPages.Add(navTab);
        _toolTabs.SelectedIndexChanged += (_, _) => { _searchIndex = -1; _npcs.ClearSelected(); _toolSearch.Clear(); };
        right.Controls.Add(_toolTabs);
        right.Controls.Add(searchPanel);
        outer.Panel2.Controls.Add(right);

        Controls.Add(outer);
        Controls.Add(_toolStrip);
        _openDialog.Filter = "文本脚本 (*.txt)|*.txt|所有文件 (*.*)|*.*";
        _openDialog.Title = "请选择未定向脚本";
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F5) { ReloadCheckedNpcs(); e.Handled = true; }
            else if (e.KeyCode == Keys.F2) { GotoCommandAtCaret(); e.Handled = true; }
        };
    }

    private void AddToolButton(string label, Action action, Keys shortcut = Keys.None)
    {
        var button = new ToolStripButton(label) { DisplayStyle = ToolStripItemDisplayStyle.Text, ToolTipText = shortcut == Keys.None ? label : $"{label} ({shortcut})" };
        button.Click += (_, _) => action();
        _toolStrip.Items.Add(button);
    }

    private ContextMenuStrip BuildEditorMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("剪切", null, (_, _) => _editor.Cut());
        menu.Items.Add("复制", null, (_, _) => _editor.Copy());
        menu.Items.Add("粘贴", null, (_, _) => _editor.Paste());
        menu.Items.Add("全选", null, (_, _) => _editor.SelectAll());
        menu.Items.Add(new ToolStripSeparator());
        var readOnly = new ToolStripMenuItem("只读模式") { CheckOnClick = true };
        readOnly.CheckedChanged += (_, _) => _editor.ReadOnly = readOnly.Checked;
        menu.Items.Add(readOnly);
        menu.Items.Add("注释选中行", null, (_, _) => NoteSelection(true));
        menu.Items.Add("取消注释", null, (_, _) => NoteSelection(false));
        menu.Items.Add("跳转到脚本命令", null, (_, _) => GotoCommandAtCaret());
        return menu;
    }

    private void InitializeEditor()
    {
        _currentNpcIndex = -1;
        if (Directory.Exists(EnvirDirectory)) PopulateDirectoryTree(EnvirDirectory);
        LoadHistory();
        UpdateEditorStatus();
    }

    private void PopulateDirectoryTree(string root)
    {
        _directories.BeginUpdate();
        _directories.Nodes.Clear();
        var rootNode = new TreeNode(Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))) { Tag = root };
        _directories.Nodes.Add(rootNode);
        AddDirectoryNodes(rootNode, 0);
        rootNode.Expand();
        _directories.SelectedNode = rootNode;
        _directories.EndUpdate();
    }

    private static void AddDirectoryNodes(TreeNode parent, int depth)
    {
        if (depth >= 4 || parent.Tag is not string path) return;
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(path).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
            {
                var node = new TreeNode(Path.GetFileName(dir)) { Tag = dir };
                parent.Nodes.Add(node);
                AddDirectoryNodes(node, depth + 1);
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }

    private void PopulateFiles(string? directory)
    {
        _files.Items.Clear();
        if (directory is null || !Directory.Exists(directory)) return;
        try { foreach (var file in Directory.EnumerateFiles(directory, "*.txt").OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)) _files.Items.Add(file); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { _fileStatus.Text = $"无法读取目录：{directory}"; }
    }

    private sealed record HistoryEntry(string Path)
    {
        public override string ToString() => System.IO.Path.GetFileName(Path);
    }

    private string HistoryPath => System.IO.Path.Combine(AppContext.BaseDirectory, HistoryFileName);

    private void LoadHistory()
    {
        if (!File.Exists(HistoryPath)) return;
        try
        {
            foreach (var path in File.ReadAllLines(HistoryPath).Reverse()) AddHistory(path);
        }
        catch (IOException) { }
    }

    private void SaveHistory()
    {
        try { File.WriteAllLines(HistoryPath, _history.Items.Cast<HistoryEntry>().Select(h => h.Path)); }
        catch (IOException) { }
    }

    private void AddHistory(string path)
    {
        if (!File.Exists(path)) return;
        for (var i = _history.Items.Count - 1; i >= 0; --i)
            if (string.Equals(((HistoryEntry)_history.Items[i]!).Path, path, StringComparison.OrdinalIgnoreCase)) _history.Items.RemoveAt(i);
        _history.Items.Insert(0, new HistoryEntry(path));
        while (_history.Items.Count > 100) _history.Items.RemoveAt(_history.Items.Count - 1);
    }

    private bool LoadScriptTxt(string path, bool isCall = false)
    {
        if (!File.Exists(path)) { _fileStatus.Text = $"脚本路径：{path} [文件不存在]"; return false; }
        if (!ConfirmDiscardOrSave()) return false;
        try
        {
            var fileBytes = File.ReadAllBytes(path);
            (_fileEncoding, _fileHasBom) = DetectEncoding(fileBytes);
            var offset = _fileHasBom ? _fileEncoding.GetPreamble().Length : 0;
            _editor.Text = _fileEncoding.GetString(fileBytes, offset, fileBytes.Length - offset);
            _editor.Modified = false;
            _currentFile = path;
            _fileStatus.Text = $"脚本路径：{path}";
            AddHistory(path);
            _searchText = _searchTextHistory = _replaceText = _replaceTextHistory = "";
            RefreshScriptSections();
            UpdateEditorStatus();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "打开文件失败，文件可能被占用！\r\n" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private bool ConfirmDiscardOrSave()
    {
        if (!_editor.Modified || !File.Exists(_currentFile)) return true;
        var result = MessageBox.Show(this, "当前编辑中的文本已被修改，是否保存？", "提示", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (result == DialogResult.Cancel) return false;
        if (result == DialogResult.Yes) SaveCurrentFile();
        else _editor.Modified = false;
        return !_editor.Modified;
    }

    private void HandleFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!ConfirmDiscardOrSave()) e.Cancel = true;
    }

    private void SaveCurrentFile()
    {
        if (_currentFile.Length == 0) { SaveAs(); return; }
        if (_editor.ReadOnly) { MessageBox.Show(this, "当前脚本文件设置为只读状态，无法对修改进行保存！"); return; }
        try
        {
            var textBytes = _fileEncoding.GetBytes(_editor.Text);
            using (var stream = File.Create(_currentFile))
            {
                if (_fileHasBom) stream.Write(_fileEncoding.GetPreamble());
                stream.Write(textBytes);
            }
            if (_currentNpcIndex >= 0 && _currentNpcIndex < _npcs.Items.Count) _npcs.SetItemChecked(_currentNpcIndex, true);
            _editor.Modified = false;
            RefreshScriptSections();
            UpdateEditorStatus();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "保存文件失败，文件可能被占用！\r\n" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SaveAs()
    {
        using var dialog = new SaveFileDialog { Filter = "文本脚本 (*.txt)|*.txt", FileName = "Untitled.txt" };
        if (dialog.ShowDialog(this) == DialogResult.OK) { _currentFile = dialog.FileName; SaveCurrentFile(); }
    }

    private static (Encoding Encoding, bool HasBom) DetectEncoding(byte[] bytes)
    {
        if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble)) return (new UTF8Encoding(true), true);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return (Encoding.Unicode, true);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) return (Encoding.BigEndianUnicode, true);
        // Delphi's BOM-less TStrings.LoadFromFile follows the Windows ANSI code page.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return (Encoding.GetEncoding((int)GetACP()), false);
    }

    private string MerchantScriptDirectory(MerchantScriptEntry npc)
    {
        if (npc.CharacterName.Equals("QManage", StringComparison.OrdinalIgnoreCase)) return Path.Combine(EnvirDirectory, "MapQuest_def");
        if (npc.CharacterName.Equals("RobotManage", StringComparison.OrdinalIgnoreCase)) return Path.Combine(EnvirDirectory, "Robot_def");
        return Path.Combine(EnvirDirectory, "Market_Def");
    }

    private string MerchantScriptPath(MerchantScriptEntry npc)
    {
        var name = npc.IsGlobalNpc ? $"{npc.ScriptName}.txt" : $"{npc.ScriptName}-{npc.MapName}.txt";
        return Path.Combine(MerchantScriptDirectory(npc), name);
    }

    private void OpenSelectedNpc()
    {
        var index = _npcs.SelectedIndex;
        if (index < 0 || _npcs.Items[index] is not MerchantScriptEntry npc) return;
        _currentNpcIndex = index;
        LoadScriptTxt(MerchantScriptPath(npc));
    }

    private void OpenSelectedNpcExternally()
    {
        if (_npcs.SelectedItem is not MerchantScriptEntry npc) return;
        var path = MerchantScriptPath(npc);
        try { Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true }); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { MessageBox.Show(this, ex.Message); }
    }

    private void ReloadCheckedNpcs()
    {
        if (_callModified)
        {
            for (var i = 0; i < _npcs.Items.Count; i++) _npcs.SetItemChecked(i, false);
            AllNpcReloadRequested?.Invoke();
            _callModified = false;
        }
        else
        {
            for (var i = 0; i < _npcs.Items.Count; i++)
            {
                if (!_npcs.GetItemChecked(i) || _npcs.Items[i] is not MerchantScriptEntry npc) continue;
                _npcs.SetItemChecked(i, false);
                npc.ClearScript?.Invoke();
                npc.ReloadScript?.Invoke();
                NpcReloadRequested?.Invoke(npc);
            }
        }
    }

    private void CopyNpcMoveCommand()
    {
        if (_npcs.SelectedItem is not MerchantScriptEntry npc) return;
        if (npc.EnvironmentMapName.Length == 0 || npc.EnvironmentMapName == "0" || npc.X <= 0 || npc.Y <= 0)
        { MessageBox.Show(this, "无法获取功能NPC移动命令！"); return; }
        // The command word is supplied by the host because it comes from the M2Engine command table.
        var command = PositionMoveCommand ?? "MOVEPOSITION";
        Clipboard.SetText($"@{command} {npc.EnvironmentMapName} {npc.X} {npc.Y}");
    }

    /// <summary>Host-specific command-table value used when copying the NPC movement command.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? PositionMoveCommand { get; set; }

    private void SearchToolHandler(string query, int startIndex = 0)
    {
        if (string.IsNullOrWhiteSpace(query)) return;
        var items = _toolTabs.SelectedIndex == 0
            ? Enumerable.Range(0, _npcs.Items.Count).Select(i => (i, _npcs.Items[i]?.ToString() ?? "")).ToArray()
            : FlattenNodes(_sections.Nodes).Select((n, i) => (i, n.Text)).ToArray();
        var found = Array.FindIndex(items, Math.Clamp(startIndex, 0, items.Length), item => item.Item2.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        if (found < 0)
        {
            if (_searchIndex >= 0) SearchToolHandler(query, 0);
            return;
        }
        if (_toolTabs.SelectedIndex == 0) _npcs.SelectedIndex = items[found].Item1;
        else { _sections.SelectedNode = FlattenNodes(_sections.Nodes).ElementAt(found); _sections.Focus(); }
        if (_searchIndex >= 0 || found >= 0) _searchIndex = (found + 1) % Math.Max(items.Length, 1);
    }

    private static IEnumerable<TreeNode> FlattenNodes(TreeNodeCollection nodes)
    {
        foreach (TreeNode node in nodes) { yield return node; foreach (var descendant in FlattenNodes(node.Nodes)) yield return descendant; }
    }

    private void RefreshScriptSections()
    {
        var sections = new List<string>();
        foreach (var raw in _editor.Lines)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(';')) continue;
            foreach (Match match in Regex.Matches(line, @"\[@.+?\]", RegexOptions.IgnoreCase))
            {
                if (sections.Contains(match.Value, StringComparer.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this, $"脚本段名称“{match.Value}”重复，请修正后重新加载！", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    SectionTargeting(match.Value);
                    return;
                }
                sections.Add(match.Value);
            }
        }
        _sections.Nodes.Clear();
        foreach (var section in sections) _sections.Nodes.Add(section.Trim());
    }

    private void SectionTargeting(string label)
    {
        _searchText = label;
        _searchCaseSensitive = false;
        _searchRegex = false;
        _searchWholeWords = false;
        _searchSelectionOnly = false;
        _searchFromCaret = false;
        _searchTextAtCaret = true;
        SearchNext(backwards: false);
    }

    private void ShowSearchDialog(bool replace)
    {
        // Delphi initializes the search field from the selected text (same line only),
        // or the word at the caret, while still seeding its MRU and options from prior use.
        var dialogSearch = GetInitialSearchText(_searchText, _searchTextAtCaret,
            _editor.Text, _editor.SelectionStart, _editor.SelectionLength);

        if (replace)
        {
            using var dialog = new TextReplaceDialog
            {
                SearchTextHistory = _searchTextHistory,
                ReplaceTextHistory = _replaceTextHistory,
                SearchText = dialogSearch,
                ReplaceText = _replaceText,
                SearchBackwards = _searchBackwards,
                SearchCaseSensitive = _searchCaseSensitive,
                SearchFromCursor = _searchFromCaret,
                SearchInSelectionOnly = _searchSelectionOnly,
                SearchWholeWords = _searchWholeWords,
                SearchRegularExpression = _searchRegex
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            dialog.RecordAcceptedValues();
            _searchText = dialog.SearchText;
            _replaceText = dialog.ReplaceText;
            _searchTextHistory = dialog.SearchTextHistory;
            _replaceTextHistory = dialog.ReplaceTextHistory;
            _searchBackwards = dialog.SearchBackwards;
            _searchCaseSensitive = dialog.SearchCaseSensitive;
            _searchWholeWords = dialog.SearchWholeWords;
            _searchRegex = dialog.SearchRegularExpression;
            _searchFromCaret = dialog.SearchFromCursor;
            _searchSelectionOnly = dialog.SearchInSelectionOnly;
        }
        else
        {
            using var dialog = new TextSearchDialog
            {
                SearchTextHistory = _searchTextHistory,
                SearchText = dialogSearch,
                SearchBackwards = _searchBackwards,
                SearchCaseSensitive = _searchCaseSensitive,
                SearchFromCursor = _searchFromCaret,
                SearchInSelectionOnly = _searchSelectionOnly,
                SearchWholeWords = _searchWholeWords,
                SearchRegularExpression = _searchRegex
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var options = dialog.GetOptions();
            _searchText = options.SearchText;
            _searchTextHistory = options.SearchTextHistory;
            _searchBackwards = options.SearchBackwards;
            _searchCaseSensitive = options.SearchCaseSensitive;
            _searchWholeWords = options.SearchWholeWords;
            _searchRegex = options.SearchRegularExpression;
            _searchFromCaret = options.SearchFromCursor;
            _searchSelectionOnly = options.SearchInSelectionOnly;
        }
        if (_searchText.Length > 0) SearchNext(_searchBackwards, replace);
    }

    internal static string GetWordAtCaretText(string text, int caret)
    {
        ArgumentNullException.ThrowIfNull(text);
        caret = Math.Clamp(caret, 0, text.Length);
        if (caret < 0 || caret >= text.Length || !IsSearchWordCharacter(text[caret])) return "";
        var start = caret;
        var end = caret + 1;
        while (start > 0 && IsSearchWordCharacter(text[start - 1])) start--;
        while (end < text.Length && IsSearchWordCharacter(text[end])) end++;
        return text[start..end];
    }

    internal static string GetInitialSearchText(string currentSearch, bool textAtCaret,
        string editorText, int selectionStart, int selectionLength)
    {
        ArgumentNullException.ThrowIfNull(currentSearch);
        ArgumentNullException.ThrowIfNull(editorText);
        if (!textAtCaret) return currentSearch;
        selectionStart = Math.Clamp(selectionStart, 0, editorText.Length);
        selectionLength = Math.Clamp(selectionLength, 0, editorText.Length - selectionStart);
        if (selectionLength > 0 && !editorText[selectionStart..(selectionStart + selectionLength)].Contains('\n'))
            return editorText.Substring(selectionStart, selectionLength);
        return GetWordAtCaretText(editorText, selectionStart);
    }

    private static bool IsSearchWordCharacter(char value) =>
        value is '_' or (>= '0' and <= '9') or (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');

    private void SearchNext(bool backwards, bool replace = false)
    {
        if (_searchText.Length == 0) return;
        var options = RegexOptions.Multiline | RegexOptions.CultureInvariant;
        if (!_searchCaseSensitive) options |= RegexOptions.IgnoreCase;
        var pattern = _searchRegex ? _searchText : Regex.Escape(_searchText);
        if (_searchWholeWords) pattern = $"(?<!\\w){pattern}(?!\\w)";
        MatchCollection matches;
        try { matches = Regex.Matches(_editor.Text, pattern, options); }
        catch (ArgumentException ex) { MessageBox.Show(this, "正则表达式无效：" + ex.Message); return; }
        if (matches.Count == 0) { System.Media.SystemSounds.Beep.Play(); return; }
        var hasSelection = _editor.SelectionLength > 0;
        var start = _searchSelectionOnly && hasSelection
            ? _editor.SelectionStart + (backwards ? _editor.SelectionLength : 0)
            : _searchFromCaret
                ? _editor.SelectionStart
                : _editor.SelectionStart + (backwards ? 0 : _editor.SelectionLength);
        Match? chosen = ScriptEditorSearchSelectionPolicy.FindNext(matches.Cast<Match>(), _editor.SelectionStart,
            _editor.SelectionLength, start, backwards, _searchSelectionOnly);
        if (chosen is null) { System.Media.SystemSounds.Beep.Play(); return; }
        var selectedMatchIndex = chosen.Index;
        var selectedMatchLength = chosen.Length;
        if (replace && !_editor.ReadOnly)
        {
            var selectedOnly = _searchSelectionOnly && hasSelection;
            IEnumerable<Match> replacementMatches = matches.Cast<Match>()
                .Where(match => !selectedOnly ||
                    (match.Index >= _editor.SelectionStart &&
                     match.Index + match.Length <= _editor.SelectionStart + _editor.SelectionLength));
            if (!selectedOnly && _searchFromCaret)
                replacementMatches = backwards
                    ? replacementMatches.Where(match => match.Index <= start)
                    : replacementMatches.Where(match => match.Index >= start);
            replacementMatches = backwards
                ? replacementMatches.OrderByDescending(match => match.Index)
                : replacementMatches.OrderBy(match => match.Index);

            var result = ScriptEditorReplaceAllPolicy.Apply(_editor.Text, replacementMatches,
                _searchText, _replaceText, _searchRegex, match => PromptReplaceMatch(match));
            if (result.Applied.Count > 0)
            {
                _editor.Text = result.Text;
                _editor.Modified = true;
                selectedMatchIndex = result.Applied[0].Index;
                selectedMatchLength = result.Applied[0].Text.Length;
            }
        }
        _editor.Select(Math.Min(selectedMatchIndex, _editor.TextLength),
            Math.Min(selectedMatchLength, Math.Max(0, _editor.TextLength - selectedMatchIndex)));
        _editor.ScrollToCaret();
        _editor.Focus();
    }

    private ScriptEditorReplaceChoice PromptReplaceMatch(Match match)
    {
        using var dialog = new ConfirmReplaceDialog(match.Value);
        var editorBounds = RectangleToScreen(ClientRectangle);
        var point = _editor.PointToScreen(_editor.GetPositionFromCharIndex(match.Index));
        var lineHeight = TextRenderer.MeasureText("Mg", _editor.Font).Height;
        dialog.PrepareShow(editorBounds, point.X, point.Y, point.Y + lineHeight);
        dialog.ShowDialog(this);
        return dialog.Choice switch
        {
            ConfirmReplaceChoice.Yes => ScriptEditorReplaceChoice.Replace,
            ConfirmReplaceChoice.YesToAll => ScriptEditorReplaceChoice.ReplaceAll,
            ConfirmReplaceChoice.No => ScriptEditorReplaceChoice.Skip,
            _ => ScriptEditorReplaceChoice.Cancel
        };
    }

    private void FormatScript()
    {
        if (_editor.ReadOnly || _editor.TextLength == 0) return;
        var lines = _editor.Lines.ToList();
        if (lines.Count > 5000 && MessageBox.Show(this, "当前脚本过大，整理格式可能造成M2短暂卡顿，是否继续整理？", "整理提示", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        var indent = MessageBox.Show(this, "整理时是否使用代码缩进？", "整理提示", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        const string boundary = ";";
        for (var i = lines.Count - 1; i >= 0; i--)
        {
            lines[i] = lines[i].Trim().ToUpperInvariant();
            if (lines[i].Length == 0) { lines.RemoveAt(i); continue; }
            if (lines[i].StartsWith(';')) lines[i] = ";" + lines[i][1..].Trim();
            if (lines[i].StartsWith("[@", StringComparison.OrdinalIgnoreCase) && i > 0)
            {
                var previous = lines[i - 1].Trim().Replace("\t", "").Replace("　", "");
                if (previous.Length == 0 || previous[0] != ';') lines.Insert(i, boundary.PadRight(100, '-'));
            }
        }
        var emptyCount = 0;
        var inIf = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.StartsWith("[@", StringComparison.OrdinalIgnoreCase)) { emptyCount = 1; inIf = false; continue; }
            if (new[] { "#IF", "#OR", "#SAY", "#ACT", "#ELSESAY", "#ELSEACT" }.Any(prefix => line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                if (inIf) emptyCount--;
                inIf = true;
                if (indent) { lines[i] = line.PadLeft(line.Length + Math.Max(0, emptyCount)); emptyCount++; }
                continue;
            }
            if (line.StartsWith("BREAK", StringComparison.OrdinalIgnoreCase))
            {
                inIf = false;
                if (indent) { lines[i] = line.PadLeft(line.Length + Math.Max(0, emptyCount)); emptyCount = Math.Max(0, emptyCount - 1); }
                continue;
            }
            if (indent && line.Length > 0 && line[0] != ';') lines[i] = line.PadLeft(line.Length + emptyCount);
        }
        _editor.Lines = lines.ToArray();
        _editor.Modified = true;
    }

    private void NoteSelection(bool note)
    {
        if (_editor.ReadOnly) return;
        var start = _editor.GetLineFromCharIndex(_editor.SelectionStart);
        var end = _editor.GetLineFromCharIndex(_editor.SelectionStart + _editor.SelectionLength);
        var lines = _editor.Lines;
        var changed = false;
        for (var i = start; i <= Math.Min(end, lines.Length - 1); i++)
        {
            var trimmed = lines[i].Trim();
            if (note)
            {
                if (!trimmed.StartsWith(';'))
                {
                    lines[i] = "; " + trimmed;
                    changed = true;
                }
            }
            else if (trimmed.StartsWith(';'))
            {
                var index = 0;
                while (index < trimmed.Length && (trimmed[index] is ';' or '\t' or ' ' || trimmed[index] == '　')) index++;
                if (index < trimmed.Length)
                {
                    lines[i] = trimmed[index..];
                    changed = true;
                }
            }
        }
        if (changed)
        {
            _editor.Lines = lines;
            _editor.Modified = true;
        }
    }

    private void GotoCommandAtCaret()
    {
        var lineIndex = _editor.GetLineFromCharIndex(_editor.SelectionStart);
        var lines = _editor.Lines;
        if (lineIndex < 0 || lineIndex >= lines.Length) return;
        var line = lines[lineIndex].Trim();
        if (line.StartsWith(';')) return;
        if (line.StartsWith("#CALL[", StringComparison.OrdinalIgnoreCase))
        {
            lines[lineIndex] = lines[lineIndex].Replace("#CALL[", "#CALL [", StringComparison.OrdinalIgnoreCase);
            _editor.Lines = lines;
            line = line.Replace("#CALL[", "#CALL [", StringComparison.OrdinalIgnoreCase);
            if (!_editor.Modified) SaveCurrentFile();
        }
        var tokens = Regex.Split(line, "[ \\t]+").Where(t => t.Length != 0).ToArray();
        if (tokens.Length == 0) return;
        string? label = null;
        if (tokens[0].Equals("#CALL", StringComparison.OrdinalIgnoreCase) && tokens.Length >= 3)
        {
            var relative = tokens[1].Trim().Trim('[', ']').Replace("\\\\", "\\");
            if (!relative.StartsWith('\\')) relative = "\\" + relative;
            var path = Path.Combine(AppContext.BaseDirectory, "Envir", "QuestDiary", relative.TrimStart('\\'));
            if (LoadScriptTxt(path, true)) { label = $"[{tokens[2].Trim()}]"; _callModified = true; }
        }
        else if (tokens[0].Equals("GOTO", StringComparison.OrdinalIgnoreCase) && tokens.Length >= 2) label = $"[{tokens[1].Trim()}]";
        else if (tokens[0].Equals("#CHILD", StringComparison.OrdinalIgnoreCase) && tokens.Length >= 4)
        {
            var child = tokens[3].Trim().Trim('[', ']');
            var parts = child.Split(',');
            if (parts.Length >= 3) label = $"[{parts[2].Trim()}]";
        }
        else if ((tokens[0].Equals("GOTOLABEL", StringComparison.OrdinalIgnoreCase) || tokens[0].Equals("DELAYGOTO", StringComparison.OrdinalIgnoreCase) || tokens[0].Equals("DELAYCALL", StringComparison.OrdinalIgnoreCase)) && tokens.Length >= 3)
            label = $"[{tokens[2].Trim()}]";
        if (label is not null) SectionTargeting(label);
    }

    private void UpdateEditorStatus()
    {
        var line = _editor.GetLineFromCharIndex(_editor.SelectionStart) + 1;
        var column = _editor.SelectionStart - _editor.GetFirstCharIndexOfCurrentLine() + 1;
        _editorStatus.Text = $"行 {line}, 列 {column}{(_editor.ReadOnly ? " | 只读" : "")}{(_editor.Modified ? " | 已修改" : "")}";
    }

    private void OpenExternal(string target)
    {
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { MessageBox.Show(this, ex.Message); }
    }

    private sealed class SearchOptionsDialog : Form
    {
        private readonly TextBox _search = new();
        private readonly TextBox _replace = new();
        private readonly CheckBox _matchCase = new() { Text = "区分大小写", AutoSize = true };
        private readonly CheckBox _wholeWords = new() { Text = "全字匹配", AutoSize = true };
        private readonly CheckBox _regex = new() { Text = "正则表达式", AutoSize = true };
        private readonly CheckBox _backwards = new() { Text = "向后搜索", AutoSize = true };
        private readonly CheckBox _fromCursor = new() { Text = "从光标处开始", AutoSize = true };
        public string SearchText => _search.Text;
        public string ReplaceText => _replace.Text;
        public bool MatchCase => _matchCase.Checked;
        public bool WholeWords => _wholeWords.Checked;
        public bool RegularExpression => _regex.Checked;
        public bool Backwards => _backwards.Checked;
        public bool FromCursor => _fromCursor.Checked;

        public SearchOptionsDialog(string search, string replace, bool matchCase, bool wholeWords, bool regex, bool backwards, bool showReplace)
        {
            Text = showReplace ? "查找和替换" : "查找";
            FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false; ClientSize = new System.Drawing.Size(390, showReplace ? 190 : 155);
            Controls.Add(new Label { Text = "查找内容：", Left = 12, Top = 16, AutoSize = true });
            _search.SetBounds(100, 12, 275, 24); _search.Text = search; Controls.Add(_search);
            if (showReplace)
            {
                Controls.Add(new Label { Text = "替换为：", Left = 12, Top = 48, AutoSize = true });
                _replace.SetBounds(100, 44, 275, 24); _replace.Text = replace; Controls.Add(_replace);
            }
            _matchCase.SetBounds(12, showReplace ? 82 : 52, 120, 22); _matchCase.Checked = matchCase;
            _wholeWords.SetBounds(140, showReplace ? 82 : 52, 100, 22); _wholeWords.Checked = wholeWords;
            _regex.SetBounds(250, showReplace ? 82 : 52, 120, 22); _regex.Checked = regex;
            _backwards.SetBounds(12, showReplace ? 110 : 80, 120, 22); _backwards.Checked = backwards;
            _fromCursor.SetBounds(140, showReplace ? 110 : 80, 130, 22);
            Controls.AddRange(new Control[] { _matchCase, _wholeWords, _regex, _backwards, _fromCursor });
            var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Left = 220, Top = ClientSize.Height - 36, Width = 75 };
            var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Left = 300, Top = ClientSize.Height - 36, Width = 75 };
            Controls.Add(ok); Controls.Add(cancel); AcceptButton = ok; CancelButton = cancel;
        }
    }
}
