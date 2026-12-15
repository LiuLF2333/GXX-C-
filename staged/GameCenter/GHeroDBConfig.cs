using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Database, configuration, filesystem and UI boundaries used by the HeroDB dialog.</summary>
public interface IHeroDbConfigHost
{
    string HeroDatabaseName { get; set; }
    string GameDirectory { get; }
    bool HeroDatabaseOk { get; set; }

    bool AliasExists(string aliasName);
    bool TableExists(string aliasName, string tableName);
    bool FieldExists(string aliasName, string tableName, string fieldName);
    void SaveAlias(string aliasName, string directory);
    bool CreateIntegerField(string aliasName, string tableName, string fieldName, int defaultValue, byte length);
    bool FileExists(string path);
    void WriteIniString(string section, string key, string value);
    string? ChooseDirectory(IWin32Window owner, string caption, string initialDirectory);
    void ShowInformation(IWin32Window owner, string message, string caption);
}

/// <summary>
/// WinForms port of GameCenter/GHeroDBConfig.pas. Schema checks preserve the source's
/// staged repair order: StdItems, then Monster, then Magic.
/// </summary>
public sealed class TFrmHeroDB : Form
{
    private readonly IHeroDbConfigHost _host;
    private readonly TabControl _pageControl = new();
    private readonly TabPage _databaseTab = new("HeroDB");
    private readonly TabPage _stdItemsTab = new("StdItems.DB");
    private readonly TabPage _monsterTab = new("Monster.DB");
    private readonly TabPage _magicTab = new("Magic.DB");
    private readonly TextBox _editHeroDb = new();
    private readonly TextBox _editHeroDbPath = new();
    private readonly ListBox _stdItemsList = new();
    private readonly ListBox _monsterList = new();
    private readonly ListBox _magicList = new();
    private readonly TextBox _memoLog = MakeLogBox();
    private readonly TextBox _memoLog1 = MakeLogBox();
    private readonly TextBox _memoLog2 = MakeLogBox();
    private readonly TextBox _memoLog3 = MakeLogBox();
    private readonly Button _createStdItemsButton = new();
    private readonly Button _createMonsterButton = new();
    private readonly Button _createMagicButton = new();
    private bool _databaseTabVisible = true;
    private bool _stdItemsTabVisible = true;
    private bool _monsterTabVisible = true;
    private bool _magicTabVisible = true;

    private static readonly string[] StdItemFields =
    [
        "Color", "OverLap", "HP", "MP", "Light", "Horse", "Element",
        "Expand1", "Expand2", "Expand3", "Expand4", "Expand5",
        .. Enumerable.Range(1, 24).Select(i => $"Element{i}"),
        "InsuranceCurrency", "InsuranceGold"
    ];

    private static readonly string[] MonsterFields =
        ["AttackState", "ExploreItem", "AttackSource", "DisableSimpleActor"];

    public TFrmHeroDB(IHeroDbConfigHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "HeroDB自动配置";
        ClientSize = new Size(511, 330);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        BuildDatabaseTab();
        BuildRepairTab(_stdItemsTab, _stdItemsList, _memoLog1, _createStdItemsButton,
            "自动创建数据库“StdItems”中缺少的字段", CreateStdItemsFields);
        BuildRepairTab(_monsterTab, _monsterList, _memoLog2, _createMonsterButton,
            "自动创建数据库“Monster”中缺少的字段", CreateMonsterFields);
        BuildRepairTab(_magicTab, _magicList, _memoLog3, _createMagicButton,
            "自动创建数据库“Magic”中缺少的字段", CreateMagicFields);

        _pageControl.SetBounds(0, 0, 511, 289);
        _pageControl.TabPages.AddRange([_databaseTab, _stdItemsTab, _monsterTab, _magicTab]);
        Controls.Add(_pageControl);

        var closeButton = new Button { Text = "取消", Bounds = new Rectangle(216, 296, 75, 25) };
        closeButton.Click += (_, _) => CloseDialog();
        Controls.Add(closeButton);

        SetDatabaseTabVisible(false);
        SetStdItemsTabVisible(false);
        SetMonsterTabVisible(false);
        SetMagicTabVisible(false);
    }

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string HeroDatabaseNameText { get => _editHeroDb.Text; set => _editHeroDb.Text = value; }
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string HeroDatabasePathText { get => _editHeroDbPath.Text; set => _editHeroDbPath.Text = value; }
    public IReadOnlyList<string> MissingStdItemsFields => _stdItemsList.Items.Cast<string>().ToArray();
    public IReadOnlyList<string> MissingMonsterFields => _monsterList.Items.Cast<string>().ToArray();
    public IReadOnlyList<string> MissingMagicFields => _magicList.Items.Cast<string>().ToArray();
    public IReadOnlyList<string> MainLog => ReadLines(_memoLog);
    public IReadOnlyList<string> StdItemsLog => ReadLines(_memoLog1);
    public IReadOnlyList<string> MonsterLog => ReadLines(_memoLog2);
    public IReadOnlyList<string> MagicLog => ReadLines(_memoLog3);
    public bool DatabaseTabVisible => _databaseTabVisible;
    public bool StdItemsTabVisible => _stdItemsTabVisible;
    public bool MonsterTabVisible => _monsterTabVisible;
    public bool MagicTabVisible => _magicTabVisible;

    public void CreateStdItemsMissingFields() => CreateStdItemsFields();
    public void CreateMonsterMissingFields() => CreateMonsterFields();
    public void CreateMagicMissingFields() => CreateMagicFields();

    public void Open()
    {
        _editHeroDb.Text = _host.HeroDatabaseName;
        _editHeroDbPath.Text = _host.GameDirectory + @"Mud2\DB";
        ShowDialog();
    }

    /// <returns>True when any alias/table/field configuration problem remains.</returns>
    public bool CheckHeroDB()
    {
        ClearLog(_memoLog);
        ClearLog(_memoLog1);
        ClearLog(_memoLog2);
        ClearLog(_memoLog3);
        _stdItemsList.Items.Clear();
        _monsterList.Items.Clear();
        _magicList.Items.Clear();
        SetDatabaseTabVisible(false);
        SetStdItemsTabVisible(false);
        SetMonsterTabVisible(false);
        SetMagicTabVisible(false);

        var aliasName = _host.HeroDatabaseName;
        if (!_host.AliasExists(aliasName))
        {
            _memoLog.AppendText(aliasName + "配置错误！" + Environment.NewLine);
            SetDatabaseTabVisible(true);
        }

        if (!_databaseTabVisible)
        {
            if (!_host.TableExists(aliasName, "StdItems"))
            {
                _memoLog.AppendText(aliasName + "配置错误,没有发现“StdItems.DB”！" + Environment.NewLine);
                SetDatabaseTabVisible(true);
            }
            if (!_host.TableExists(aliasName, "Monster"))
            {
                _memoLog.AppendText(aliasName + "配置错误,没有发现“Monster.DB”！" + Environment.NewLine);
                SetDatabaseTabVisible(true);
            }
            if (!_host.TableExists(aliasName, "Magic"))
            {
                _memoLog.AppendText(aliasName + "配置错误,没有发现“Magic.DB”！" + Environment.NewLine);
                SetDatabaseTabVisible(true);
            }
        }

        if (!_databaseTabVisible)
        {
            foreach (var field in StdItemFields)
            {
                if (!_host.FieldExists(aliasName, "StdItems", field))
                {
                    _stdItemsList.Items.Add(field);
                    SetStdItemsTabVisible(true);
                }
            }

            if (!_stdItemsTabVisible)
            {
                foreach (var field in MonsterFields)
                {
                    if (!_host.FieldExists(aliasName, "Monster", field))
                    {
                        _monsterList.Items.Add(field);
                        SetMonsterTabVisible(true);
                    }
                }

                // Delphi checks TabSheet3.Visible (the selected-page visibility), not TabVisible.
                if (!_monsterTab.Visible)
                {
                    for (var level = 1; level <= 15; level++)
                    {
                        AddMissingMagicField($"NeedL{level}");
                        AddMissingMagicField($"L{level}Train");
                    }
                    AddMissingMagicField("MaxTrainLv");
                    AddMissingMagicField("CanUpgrade");
                    AddMissingMagicField("MaxUpgradeLv");
                }
            }
        }

        return _databaseTabVisible || _stdItemsTabVisible || _monsterTabVisible || _magicTabVisible;

        void AddMissingMagicField(string field)
        {
            if (!_host.FieldExists(aliasName, "Magic", field))
            {
                _magicList.Items.Add(field);
                SetMagicTabVisible(true);
            }
        }
    }

    public bool SaveHeroDBConfig()
    {
        _memoLog.Clear();
        _host.HeroDatabaseName = _editHeroDb.Text.Trim();
        var path = NormalizeDatabasePath(_editHeroDbPath.Text.Trim());
        AddMissingDatabaseFile(path, "StdItems.DB");
        AddMissingDatabaseFile(path, "Monster.DB");
        AddMissingDatabaseFile(path, "Magic.DB");
        if (ReadLines(_memoLog).Length > 0) return false;

        _host.SaveAlias(_host.HeroDatabaseName, path);
        _host.WriteIniString("GameConf", "HeroDBName", _host.HeroDatabaseName);
        _host.HeroDatabaseOk = !CheckHeroDB();
        if (_host.HeroDatabaseOk)
        {
            _host.ShowInformation(this, "数据库更新成功！！！", "提示信息");
            Close();
        }
        return true;
    }

    private static string NormalizeDatabasePath(string path)
        => path.EndsWith('\\') ? path[..^1] : path;

    private void AddMissingDatabaseFile(string path, string fileName)
    {
        var filePath = path + "\\" + fileName;
        if (!_host.FileExists(filePath))
            _memoLog.AppendText($"当前目录中没有发现“{fileName}”{Environment.NewLine}");
    }

    private void CloseDialog()
    {
        _host.HeroDatabaseOk = !CheckHeroDB();
        Close();
    }

    private void BrowseDirectory()
    {
        var directory = _host.ChooseDirectory(this,
            "请选择数据库目录" + Environment.NewLine + @"一般在D:\MirServer\Mud2\DB", _editHeroDbPath.Text);
        if (directory is null) return;
        directory = NormalizeDatabasePath(directory);
        _memoLog.Clear();
        AddMissingDatabaseFile(directory, "StdItems.DB");
        AddMissingDatabaseFile(directory, "Monster.DB");
        AddMissingDatabaseFile(directory, "Magic.DB");
        _editHeroDbPath.Text = directory;
    }

    private void BuildDatabaseTab()
    {
        var labelName = new Label { Text = "数据库别名:", Bounds = new Rectangle(16, 20, 72, 20) };
        var labelPath = new Label { Text = "数据库路径:", Bounds = new Rectangle(16, 44, 72, 20) };
        _editHeroDb.SetBounds(88, 16, 121, 22);
        _editHeroDb.Text = "HeroDB";
        _editHeroDbPath.SetBounds(88, 40, 249, 22);
        var browseButton = new Button { Text = "…", Bounds = new Rectangle(314, 40, 23, 22) };
        browseButton.Click += (_, _) => BrowseDirectory();
        var saveButton = new Button { Text = "自动配置HeroDB", Bounds = new Rectangle(384, 34, 97, 25) };
        saveButton.Click += (_, _) => SaveHeroDBConfig();
        _memoLog.SetBounds(16, 72, 481, 177);
        _databaseTab.Controls.AddRange([labelName, labelPath, _editHeroDb, _editHeroDbPath, browseButton, saveButton, _memoLog]);
    }

    private void BuildRepairTab(TabPage tab, ListBox list, TextBox log, Button button,
        string buttonText, Action createFields)
    {
        var group = new GroupBox { Text = tab.Text + "中缺少以下字段", Bounds = new Rectangle(8, 8, 193, 241) };
        list.SetBounds(8, 16, 177, 217);
        group.Controls.Add(list);
        log.SetBounds(208, 16, 289, 177);
        button.Text = buttonText;
        button.SetBounds(216, 224, 257, 25);
        button.Click += (_, _) => createFields();
        tab.Controls.AddRange([group, log, button]);
    }

    private void SetDatabaseTabVisible(bool visible) => SetTabVisible(_databaseTab, ref _databaseTabVisible, visible);
    private void SetStdItemsTabVisible(bool visible) => SetTabVisible(_stdItemsTab, ref _stdItemsTabVisible, visible);
    private void SetMonsterTabVisible(bool visible) => SetTabVisible(_monsterTab, ref _monsterTabVisible, visible);
    private void SetMagicTabVisible(bool visible) => SetTabVisible(_magicTab, ref _magicTabVisible, visible);

    private void SetTabVisible(TabPage page, ref bool state, bool visible)
    {
        if (state == visible) return;
        state = visible;
        if (visible)
        {
            var index = page == _databaseTab ? 0 : page == _stdItemsTab ? 1 : page == _monsterTab ? 2 : 3;
            if (!_pageControl.TabPages.Contains(page))
                _pageControl.TabPages.Insert(Math.Min(index, _pageControl.TabPages.Count), page);
        }
        else
        {
            _pageControl.TabPages.Remove(page);
        }
    }

    private void CreateStdItemsFields()
    {
        RunCreateAction(_createStdItemsButton, _memoLog1, () =>
        {
            var allFields = new[]
                {
                    "Color", "OverLap", "HP", "MP", "Light", "Horse", "Element",
                    "Expand1", "Expand2", "Expand3", "Expand4", "Expand5",
                    "InsuranceCurrency", "InsuranceGold"
                }
                .Concat(Enumerable.Range(1, 24).Select(i => $"Element{i}"));
            foreach (var field in allFields)
            {
                var value = field == "Color" ? 255 : 0;
                var length = field is "Color" or "OverLap" or "Element" || field.StartsWith("Element", StringComparison.Ordinal) ? (byte)2 : (byte)4;
                LogCreateResult(_memoLog1, field, _host.CreateIntegerField(_host.HeroDatabaseName, "StdItems", field, value, length));
            }
        });
    }

    private void CreateMonsterFields()
        => RunCreateAction(_createMonsterButton, _memoLog2, () =>
        {
            foreach (var field in _monsterList.Items.Cast<string>())
                LogCreateResult(_memoLog2, field, _host.CreateIntegerField(_host.HeroDatabaseName, "Monster", field, 0, 4));
        });

    private void CreateMagicFields()
        => RunCreateAction(_createMagicButton, _memoLog3, () =>
        {
            foreach (var field in _magicList.Items.Cast<string>())
            {
                var value = field is "CanUpgrade" or "MaxUpgradeLv" ? 0
                    : field.StartsWith('M') ? 3
                    : field.StartsWith('N') ? 20
                    : 200;
                LogCreateResult(_memoLog3, field, _host.CreateIntegerField(_host.HeroDatabaseName, "Magic", field, value, 4));
            }
        });

    private void RunCreateAction(Button button, TextBox log, Action action)
    {
        button.Enabled = false;
        log.Clear();
        try { action(); }
        finally { button.Enabled = true; }
        _host.HeroDatabaseOk = !CheckHeroDB();
        if (_host.HeroDatabaseOk)
        {
            _host.ShowInformation(this, "数据库更新成功！！！", "提示信息");
            Close();
        }
    }

    private static void LogCreateResult(TextBox log, string field, bool success)
        => log.AppendText(field + (success ? "字段创建成功" : "字段创建失败") + Environment.NewLine);

    private static TextBox MakeLogBox() => new()
    {
        Multiline = true,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        BackColor = SystemColors.Control,
        ForeColor = Color.Red,
        ScrollBars = ScrollBars.Vertical
    };

    private static string[] ReadLines(TextBox log)
        => log.Text.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);

    private static void ClearLog(TextBox log)
    {
        log.Clear();
        log.ForeColor = Color.Red;
    }
}
