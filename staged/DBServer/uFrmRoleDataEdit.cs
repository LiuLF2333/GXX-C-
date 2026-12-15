// C# port of DBServer/uFrmRoleDataEdit.pas.
// The Delphi THumData/THeroData records contain many Delphi short strings and
// packed fields. Their binary layout is deliberately delegated to a codec
// adapter; Marshal.StructureToPtr is not wire-compatible with those records.
using System;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

public enum RoleDataKind { Human, Hero }
public enum RoleMagicKind { Human, Hero, Continuous, Defense, Attack }

public sealed class RoleMagic
{
    public ushort Index { get; set; }
    public RoleMagicKind Kind { get; set; }
    public byte Level { get; set; }
    public int TrainingPoints { get; set; }
    public byte HotKey { get; set; }
}

public sealed class RoleUserItem
{
    public ushort Index { get; set; }
    public int MakeIndex { get; set; }
    public int Durability { get; set; }
    public int MaxDurability { get; set; }
    public int[] Values { get; set; } = new int[14];
}

/// <summary>Fields used by the editor. The full Delphi records remain owned by the integration model.</summary>
public abstract class RoleCharacterData
{
    /// <summary>
    /// Opaque full-fidelity Delphi record owned by the persistence/codec adapter. Keep it through
    /// edit/import cycles so fields absent from this screen are not lost when a record is saved.
    /// </summary>
    public object? NativeRecord { get; set; }
    public string Account { get; set; } = "";
    public string CharacterName { get; set; } = "";
    public string CurrentMap { get; set; } = "";
    public ushort CurrentX { get; set; }
    public ushort CurrentY { get; set; }
    public int Level { get; set; }
    public int PkPoints { get; set; }
    public RoleMagic[] Magics { get; set; } = new RoleMagic[48];
    public RoleUserItem[] Equipment { get; set; } = new RoleUserItem[30];
    public RoleUserItem[] JewelryBoxItems { get; set; } = new RoleUserItem[6];
    public RoleUserItem[] GodBlessItems { get; set; } = new RoleUserItem[12];
    public RoleUserItem[] FengHaoItems { get; set; } = new RoleUserItem[60];
}

public sealed class HumanRoleData : RoleCharacterData
{
    public string StoragePassword { get; set; } = "";
    public string DearName { get; set; } = "";
    public string HeroName { get; set; } = "";
    public string DeputyHeroName { get; set; } = "";
    public string MasterName { get; set; } = "";
    public bool IsMaster { get; set; }
    public string HomeMap { get; set; } = "";
    public ushort HomeX { get; set; }
    public ushort HomeY { get; set; }
    public uint Gold { get; set; }
    public uint GameGold { get; set; }
    public uint GamePoints { get; set; }
    public int PaymentPoints { get; set; }
    public int CreditPoints { get; set; }
    public ushort Contribution { get; set; }
    public int BonusPoints { get; set; }
    public uint GameDiamond { get; set; }
    public uint GameGird { get; set; }
    public int[] BonusAbility { get; set; } = new int[10]; // DC, MC, SC, AC, MAC, HP, MP, Hit, Speed, X2
    public RoleUserItem[] StorageItems { get; set; } = new RoleUserItem[196];
    public int[] UValues { get; set; } = new int[500];
    public string[] TValues { get; set; } = new string[500];
}

public sealed class HeroRoleData : RoleCharacterData
{
    public string MasterName { get; set; } = "";
}

/// <summary>Application integration for the existing human/hero database.</summary>
public interface IRoleDataPersistence
{
    bool SaveHuman(int id, HumanRoleData data);
    bool SaveHero(int id, HeroRoleData data);
}

/// <summary>
/// Reads/writes the original Delphi packed THumData/THeroData file format.
/// Implement this against the repository's verified record codec before enabling binary import/export.
/// </summary>
public interface IRoleDataBinaryCodec
{
    void Write(Stream destination, RoleDataKind kind, RoleCharacterData data);
    RoleCharacterData Read(Stream source, RoleDataKind kind);
}

/// <summary>Small UI boundary for file selection and notifications, replaceable by focused validators.</summary>
public interface IRoleDataEditDialogs
{
    DialogResult ShowSaveFileDialog(IWin32Window? owner, string fileName, out string path);
    DialogResult ShowOpenFileDialog(IWin32Window? owner, string fileName, out string path);
    void ShowMessage(IWin32Window? owner, string message, string caption, MessageBoxButtons buttons, MessageBoxIcon icon);
}

internal sealed class WinFormsRoleDataEditDialogs : IRoleDataEditDialogs
{
    public DialogResult ShowSaveFileDialog(IWin32Window? owner, string fileName, out string path)
    {
        using var dialog = new SaveFileDialog { DefaultExt = "hum", Filter = "人物数据 (*.hum)|*.hum", FileName = fileName, InitialDirectory = ".\\" };
        var result = dialog.ShowDialog(owner);
        path = dialog.FileName;
        return result;
    }

    public DialogResult ShowOpenFileDialog(IWin32Window? owner, string fileName, out string path)
    {
        using var dialog = new OpenFileDialog { DefaultExt = "hum", Filter = "人物数据 (*.hum)|*.hum", FileName = fileName, InitialDirectory = ".\\" };
        var result = dialog.ShowDialog(owner);
        path = dialog.FileName;
        return result;
    }

    public void ShowMessage(IWin32Window? owner, string message, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) =>
        MessageBox.Show(owner, message, caption, buttons, icon);
}

public sealed class RoleDataEditServices
{
    public required IRoleDataPersistence Persistence { get; init; }
    public required IRoleDataBinaryCodec BinaryCodec { get; init; }
    public IRoleDataEditDialogs Dialogs { get; init; } = new WinFormsRoleDataEditDialogs();
    public Func<ushort, RoleMagicKind, string> MagicName { get; init; } = (_, _) => "";
    // Delphi GetStdItemName receives the stored wIndex (one based) and subtracts one for lookup.
    public Func<int, string> StandardItemName { get; init; } = _ => "";
}

/// <summary>WinForms implementation of the role editor. Original Delphi source remains unchanged.</summary>
public sealed partial class RoleDataEditForm : Form
{
    private static readonly string[] EquipmentNames =
    {
        "衣服", "武器", "照明物", "项链", "头盔", "左手镯", "右手镯", "左戒指", "右戒指", "符",
        "腰带", "鞋子", "宝石", "斗笠", "军鼓", "马牌", "盾牌", "灵玉", "时装衣服", "时装武器",
        "时装项链", "时装头盔", "时装左手镯", "时装右手镯", "时装左戒指", "时装右戒指", "时装照明物", "时装腰带", "时装鞋子", "时装宝石"
    };

    private readonly int _id;
    private readonly RoleDataKind _kind;
    private readonly RoleDataEditServices _services;
    private RoleCharacterData _data;
    private TabControl _pages = null!;
    private Button _saveButton = null!;
    private Button _exportButton = null!;
    private Button _importButton = null!;
    private Label _warningLabel = null!;
    private TabPage _basePage = null!;
    private TabPage _infoPage = null!;
    private TabPage _magicPage = null!;
    private TabPage _equipmentPage = null!;
    private TabPage _titlePage = null!;
    private TabPage _storagePage = null!;
    private TabPage _uPage = null!;
    private TabPage _tPage = null!;
    private GroupBox _attributesGroup = null!;
    private readonly Dictionary<string, TextBox> _text = new();
    private readonly Dictionary<string, NumericUpDown> _numbers = new();
    private readonly CheckBox _isMaster = new() { Text = "师父", AutoSize = true };
    private readonly ListView _magicList = MakeList("序号", "技能", "技能名称", "等级", "修炼点", "快捷键");
    private readonly ListView _equipmentList = MakeList("序号", "装备位置", "装备名称", "Idx", "序列号", "持久", "参数");
    private readonly ListView _titleList = MakeList("序号", "装备名称", "Idx", "序列号", "持久", "参数");
    private readonly ListView _storageList = MakeList("序号", "装备名称", "Idx", "序列号", "持久", "参数");
    private readonly DataGridView _uGrid = MakeVariableGrid("U变量");
    private readonly DataGridView _tGrid = MakeVariableGrid("T变量");

    private RoleDataEditForm(int id, RoleCharacterData data, RoleDataEditServices services)
    {
        _id = id;
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _kind = data is HumanRoleData ? RoleDataKind.Human : data is HeroRoleData ? RoleDataKind.Hero : throw new ArgumentException("Expected human or hero role data.", nameof(data));
        Text = "编辑角色数据";
        InitializeComponent();
        BuildUi();
        if (_kind != RoleDataKind.Human)
        {
            _uPage.Parent = null;
            _tPage.Parent = null;
        }
        RefreshShow();
    }

    public static DialogResult ShowRoleDataEdit(IWin32Window? owner, int id, RoleCharacterData data, RoleDataEditServices services)
    {
        using var form = new RoleDataEditForm(id, data, services);
        return form.ShowDialog(owner);
    }

    private void BuildUi()
    {
        AddBaseTab();
        AddInfoTab();
        AddListTab(_magicPage, _magicList);
        AddListTab(_equipmentPage, _equipmentList);
        AddListTab(_titlePage, _titleList);
        AddListTab(_storagePage, _storageList);
        AddGridTab(_uPage, _uGrid);
        AddGridTab(_tPage, _tGrid);
    }

    private void AddBaseTab()
    {
        var page = _basePage;
        AddLabel(page, "lbl1", "索引号码:", 10, 12, 54, 12);
        AddLabel(page, "lbl2", "人物名称:", 10, 36, 54, 12);
        AddLabel(page, "lbl3", "登录账号:", 10, 60, 54, 12);
        AddLabel(page, "lbl4", "仓库密码:", 10, 84, 54, 12);
        AddLabel(page, "lbl5", "配偶名称:", 10, 108, 54, 12);
        AddLabel(page, "lbl6", "师徒名称:", 10, 132, 54, 12);
        AddLabel(page, "lbl7", "当前地图:", 202, 12, 54, 12);
        AddLabel(page, "lbl8", "当前坐标:", 202, 36, 54, 12);
        AddLabel(page, "lbl9", "回城地图:", 202, 60, 54, 12);
        AddLabel(page, "lbl10", "回城坐标:", 202, 84, 54, 12);
        AddTextEditor(page, "Id", 66, 8, 97, 20, readOnly: true);
        AddTextEditor(page, "CharacterName", 66, 32, 97, 20, readOnly: true);
        AddTextEditor(page, "Account", 66, 56, 97, 20, readOnly: true);
        AddTextEditor(page, "StoragePassword", 66, 80, 97, 20, humanOnly: true);
        AddTextEditor(page, "DearName", 66, 104, 97, 20, humanOnly: true);
        AddTextEditor(page, "MasterName", 66, 128, 97, 20, humanOnly: true);
        AddTextEditor(page, "CurrentMap", 258, 8, 97, 20);
        // Keep the edit range wider than a Delphi Word; PullEditorFields performs
        // the source-compatible narrowing and maps out-of-range values to zero.
        AddNumberEditor(page, "CurrentX", 258, 32, 49, 21, 0, 1_000_000_000);
        AddNumberEditor(page, "CurrentY", 306, 32, 49, 21, 0, 1_000_000_000);
        AddTextEditor(page, "HomeMap", 258, 56, 97, 20, humanOnly: true);
        AddNumberEditor(page, "HomeX", 258, 80, 49, 21, 0, ushort.MaxValue, humanOnly: true);
        AddNumberEditor(page, "HomeY", 306, 80, 49, 21, 0, ushort.MaxValue, humanOnly: true);
        _isMaster.Location = new Point(66, 152);
        _isMaster.Size = new Size(57, 17);
        _isMaster.AutoSize = false;
        page.Controls.Add(_isMaster);
        _isMaster.Enabled = _kind == RoleDataKind.Human;
        _isMaster.CheckedChanged += (_, _) => { if (_data is HumanRoleData human) human.IsMaster = _isMaster.Checked; };
    }

    // Fixed Delphi tsInfo page geometry: the surrounding page and field order are
    // stable in the DFM; values remain bound to the same editor dictionaries used
    // by RefreshShow/PullEditorFields.
    private void AddInfoTab()
    {
        var page = _infoPage;
        AddLabel(page, "lbl11", "等  级:", 10, 12, 42, 12);
        AddLabel(page, "lbl12", "金  币:", 10, 36, 42, 12);
        AddLabel(page, "lbl13", "元  宝:", 10, 60, 42, 12);
        AddLabel(page, "lbl14", "游戏点:", 10, 84, 42, 12);
        AddLabel(page, "lbl15", "金刚石:", 10, 111, 42, 12);
        AddLabel(page, "lbl16", "灵  符:", 10, 136, 42, 12);
        AddLabel(page, "lbl17", "充值点:", 10, 160, 42, 12);
        AddLabel(page, "lbl18", "声望点:", 10, 184, 42, 12);
        AddLabel(page, "lbl19", "PK点:", 10, 208, 30, 12);
        AddLabel(page, "lbl20", "贡献度:", 10, 232, 42, 12);
        AddNumberEditor(page, "Level", 54, 8, 80, 21, 0, ushort.MaxValue);
        AddNumberEditor(page, "Gold", 54, 32, 80, 21, 0, uint.MaxValue, humanOnly: true);
        AddNumberEditor(page, "GameGold", 54, 56, 80, 21, 0, uint.MaxValue, humanOnly: true);
        AddNumberEditor(page, "GamePoints", 54, 80, 80, 21, 0, int.MaxValue, humanOnly: true);
        AddNumberEditor(page, "GameDiamond", 54, 107, 80, 21, 0, uint.MaxValue, humanOnly: true);
        AddNumberEditor(page, "GameGird", 54, 131, 80, 21, 0, uint.MaxValue, humanOnly: true);
        AddNumberEditor(page, "PaymentPoints", 54, 155, 80, 21, 0, int.MaxValue, humanOnly: true);
        AddNumberEditor(page, "CreditPoints", 54, 179, 80, 21, 0, int.MaxValue, humanOnly: true);
        AddNumberEditor(page, "PkPoints", 54, 203, 80, 21, 0, int.MaxValue);
        AddNumberEditor(page, "Contribution", 54, 227, 80, 21, 0, ushort.MaxValue, humanOnly: true);

        AddLabel(_attributesGroup, "lbl21", "可用属性点:", 11, 21, 66, 12);
        AddNumberEditor(_attributesGroup, "BonusPoints", 78, 16, 106, 21, 0, int.MaxValue, humanOnly: true);
        string[] stats = ["DC", "MC", "SC", "AC", "MAC", "HP", "MP", "Hit", "Speed", "X2"];
        int[] lefts = [35, 35, 35, 35, 35, 130, 130, 130, 130, 130];
        int[] tops = [41, 63, 85, 109, 133, 41, 63, 85, 109, 133];
        int[] labelLefts = [11, 11, 11, 11, 11, 95, 95, 95, 95, 95];
        int[] labelTops = [45, 67, 90, 112, 136, 45, 68, 90, 112, 136];
        for (int i = 0; i < stats.Length; i++)
        {
            AddLabel(_attributesGroup, "lbl" + (22 + i).ToString(CultureInfo.InvariantCulture), stats[i] + ":", labelLefts[i], labelTops[i], stats[i] == "MAC" ? 24 : stats[i] == "Speed" ? 36 : 20, 12);
            AddNumberEditor(_attributesGroup, "Bonus" + i.ToString(CultureInfo.InvariantCulture), lefts[i], tops[i], 54, 21, 0, int.MaxValue, enabled: false, humanOnly: true);
        }
    }

    private static void AddLabel(Control parent, string name, string text, int left, int top, int width, int height) =>
        parent.Controls.Add(new Label { Name = name, Text = text, Left = left, Top = top, Width = width, Height = height, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft });

    private void AddTextEditor(Control parent, string key, int left, int top, int width, int height, bool humanOnly = false, bool readOnly = false)
    {
        var editor = new TextBox { Name = "edt" + key, Left = left, Top = top, Width = width, Height = height, Enabled = !humanOnly || _kind == RoleDataKind.Human, ReadOnly = readOnly };
        _text[key] = editor;
        parent.Controls.Add(editor);
    }

    private void AddNumberEditor(Control parent, string key, int left, int top, int width, int height, decimal minimum, decimal maximum, bool enabled = true, bool humanOnly = false)
    {
        var editor = new NumericUpDown { Name = "se" + key, Left = left, Top = top, Width = width, Height = height, Minimum = minimum, Maximum = maximum, Enabled = enabled && (!humanOnly || _kind == RoleDataKind.Human), DecimalPlaces = 0, Increment = 1 };
        _numbers[key] = editor;
        parent.Controls.Add(editor);
    }

    private void AddTextRow(TableLayoutPanel layout, string leftLabel, string leftKey, string rightLabel, string rightKey, bool humanOnly = false)
    {
        var row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
        if (leftLabel.Length != 0)
        {
            layout.Controls.Add(new Label { Text = leftLabel, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, row);
            var first = CreateEditor(leftKey, humanOnly);
            layout.Controls.Add(first, 1, row);
        }
        if (rightLabel.Length != 0)
        {
            layout.Controls.Add(new Label { Text = rightLabel, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 2, row);
            var second = CreateEditor(rightKey, humanOnly);
            layout.Controls.Add(second, 3, row);
        }
    }

    private Control CreateEditor(string key, bool humanOnly)
    {
        if (key == "Id") return new TextBox { Text = _id.ToString(CultureInfo.InvariantCulture), ReadOnly = true, Dock = DockStyle.Fill };
        if (key is "CharacterName" or "Account")
        {
            var identity = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
            _text[key] = identity;
            return identity;
        }
        if (key == "Level")
        {
            var level = new NumericUpDown
            {
                Dock = DockStyle.Fill,
                DecimalPlaces = 0,
                Minimum = 0,
                Maximum = ushort.MaxValue
            };
            _numbers[key] = level;
            return level;
        }
        var control = new TextBox { Dock = DockStyle.Fill, Enabled = !humanOnly || _kind == RoleDataKind.Human };
        _text[key] = control;
        return control;
    }

    private static void AddListTab(TabPage page, ListView list)
    {
        page.Padding = new Padding(6);
        page.Controls.Add(list);
    }

    private static void AddGridTab(TabPage page, DataGridView grid)
    {
        page.Padding = new Padding(6);
        page.Controls.Add(grid);
    }

    private void RefreshShow()
    {
        Text = _kind == RoleDataKind.Human ? $"编辑人物数据 [{_data.CharacterName}]" : $"编辑英雄数据 [{_data.CharacterName}]";
        SetText("CharacterName", _data.CharacterName);
        // The Delphi hero branch leaves edtAccount untouched (its assignment is
        // explicitly commented out); only the human branch displays the account.
        SetText("Account", _data is HumanRoleData ? _data.Account : string.Empty);
        SetText("CurrentMap", _data.CurrentMap);
        SetText("CurrentX", _data.CurrentX.ToString(CultureInfo.InvariantCulture));
        SetText("CurrentY", _data.CurrentY.ToString(CultureInfo.InvariantCulture));
        SetText("Level", _data.Level.ToString(CultureInfo.InvariantCulture));
        SetText("PkPoints", _data.PkPoints.ToString(CultureInfo.InvariantCulture));
        if (_data is HumanRoleData h)
        {
            SetText("StoragePassword", h.StoragePassword); SetText("DearName", h.DearName); SetText("MasterName", h.MasterName);
            SetText("HomeMap", h.HomeMap); SetText("HomeX", h.HomeX.ToString(CultureInfo.InvariantCulture)); SetText("HomeY", h.HomeY.ToString(CultureInfo.InvariantCulture));
            SetText("Gold", h.Gold.ToString(CultureInfo.InvariantCulture)); SetText("GameGold", h.GameGold.ToString(CultureInfo.InvariantCulture));
            SetText("GamePoints", h.GamePoints.ToString(CultureInfo.InvariantCulture)); SetText("PaymentPoints", h.PaymentPoints.ToString(CultureInfo.InvariantCulture));
            SetText("CreditPoints", h.CreditPoints.ToString(CultureInfo.InvariantCulture)); SetText("Contribution", h.Contribution.ToString(CultureInfo.InvariantCulture));
            SetText("BonusPoints", h.BonusPoints.ToString(CultureInfo.InvariantCulture)); SetText("GameDiamond", h.GameDiamond.ToString(CultureInfo.InvariantCulture));
            SetText("GameGird", h.GameGird.ToString(CultureInfo.InvariantCulture));
            for (var i = 0; i < 10; i++) SetText($"Bonus{i}", h.BonusAbility[i].ToString(CultureInfo.InvariantCulture));
            _isMaster.Checked = h.IsMaster;
            _uGrid.Rows.Clear(); _tGrid.Rows.Clear();
            for (var i = 0; i < h.UValues.Length; i++) _uGrid.Rows.Add("U" + i.ToString(CultureInfo.InvariantCulture), h.UValues[i].ToString(CultureInfo.InvariantCulture));
            for (var i = 0; i < h.TValues.Length; i++) _tGrid.Rows.Add("T" + i.ToString(CultureInfo.InvariantCulture), h.TValues[i] ?? "");
        }
        RefreshMagicInfo(); RefreshUserItems(); RefreshFenghaoItems(); RefreshStorages();
        _pages.SelectedIndex = 0;
    }

    private void RefreshMagicInfo()
    {
        _magicList.Items.Clear();
        for (var i = 0; i < _data.Magics.Length; i++)
        {
            var magic = _data.Magics[i]; if (magic is null || magic.Index == 0) break;
            var item = new ListViewItem(i.ToString(CultureInfo.InvariantCulture));
            item.SubItems.Add(magic.Index.ToString(CultureInfo.InvariantCulture));
            item.SubItems.Add(_services.MagicName(magic.Index, magic.Kind));
            item.SubItems.Add(magic.Level.ToString(CultureInfo.InvariantCulture));
            item.SubItems.Add(magic.TrainingPoints.ToString(CultureInfo.InvariantCulture));
            item.SubItems.Add(magic.HotKey.ToString(CultureInfo.InvariantCulture));
            _magicList.Items.Add(item);
        }
    }

    private void RefreshUserItems()
    {
        _equipmentList.Items.Clear();
        AddItemArray(_data.Equipment, EquipmentNames, 0);
        AddItemArray(_data.JewelryBoxItems, Enumerable.Range(1, _data.JewelryBoxItems.Length).Select(i => "首饰盒" + i).ToArray(), _data.Equipment.Length);
        AddItemArray(_data.GodBlessItems, Enumerable.Range(1, _data.GodBlessItems.Length).Select(i => "神佑盒" + i).ToArray(), _data.Equipment.Length + _data.JewelryBoxItems.Length);
    }

    private void AddItemArray(RoleUserItem[] values, string[] slotNames, int offset)
    {
        for (var i = 0; i < values.Length; i++)
        {
            var item = values[i]; if (item is null || item.Index == 0 || item.MakeIndex == 0) continue;
            var row = new ListViewItem((offset + i).ToString(CultureInfo.InvariantCulture));
            row.SubItems.Add(i < slotNames.Length ? slotNames[i] : "");
            row.SubItems.Add(_services.StandardItemName(item.Index));
            row.SubItems.Add((item.Index - 1).ToString(CultureInfo.InvariantCulture));
            row.SubItems.Add(item.MakeIndex.ToString(CultureInfo.InvariantCulture));
            row.SubItems.Add($"{item.Durability}/{item.MaxDurability}");
            row.SubItems.Add(string.Join("-", Enumerable.Range(0, 14).Select(n => n < item.Values.Length ? item.Values[n].ToString(CultureInfo.InvariantCulture) : "0")));
            _equipmentList.Items.Add(row);
        }
    }

    private void RefreshFenghaoItems() => FillItemList(_titleList, _data.FengHaoItems, null);

    private void RefreshStorages()
    {
        _storageList.Items.Clear();
        if (_data is HumanRoleData h) FillItemList(_storageList, h.StorageItems, null);
    }

    private void FillItemList(ListView list, RoleUserItem[] items, string[]? ignored)
    {
        list.Items.Clear();
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i]; if (item is null || item.Index == 0 || item.MakeIndex == 0) continue;
            var row = new ListViewItem(i.ToString(CultureInfo.InvariantCulture));
            row.SubItems.Add(_services.StandardItemName(item.Index)); row.SubItems.Add((item.Index - 1).ToString(CultureInfo.InvariantCulture));
            row.SubItems.Add(item.MakeIndex.ToString(CultureInfo.InvariantCulture)); row.SubItems.Add($"{item.Durability}/{item.MaxDurability}");
            row.SubItems.Add(string.Join("-", Enumerable.Range(0, 14).Select(n => n < item.Values.Length ? item.Values[n].ToString(CultureInfo.InvariantCulture) : "0")));
            list.Items.Add(row);
        }
    }

    private void SaveClicked(object? sender, EventArgs e)
    {
        PullEditorFields();
        if (_data is HumanRoleData human)
        {
            for (var i = 0; i < human.UValues.Length; i++) human.UValues[i] = ParseInt(CellText(_uGrid, i, 1), 0);
            for (var i = 0; i < human.TValues.Length; i++) human.TValues[i] = CellText(_tGrid, i, 1);
        }
        var ok = _data switch { HumanRoleData h => _services.Persistence.SaveHuman(_id, h), HeroRoleData h => _services.Persistence.SaveHero(_id, h), _ => false };
        _services.Dialogs.ShowMessage(this, ok ? "角色数据保存成功！！！" : "角色数据保存失败！！！", ok ? "提示信息" : "错误信息", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Exclamation);
    }

    private void ExportClicked(object? sender, EventArgs e)
    {
        PullEditorFields();
        if (_services.Dialogs.ShowSaveFileDialog(this, _data.CharacterName, out var path) != DialogResult.OK) return;
        try { using var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read); _services.BinaryCodec.Write(output, _kind, _data); _services.Dialogs.ShowMessage(this, "角色数据导出成功！！！", "提示信息", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        catch (Exception ex) { _services.Dialogs.ShowMessage(this, "保存文件出现错误！！！\r\n" + ex.Message, "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Exclamation); }
    }

    private void ImportClicked(object? sender, EventArgs e)
    {
        if (_services.Dialogs.ShowOpenFileDialog(this, _data.CharacterName, out var path) != DialogResult.OK) return;
        try
        {
            using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var imported = _services.BinaryCodec.Read(input, _kind);
            // The Delphi editor intentionally keeps the existing account/role identity while importing all other fields.
            imported.Account = _data.Account; imported.CharacterName = _data.CharacterName;
            if (_data is HumanRoleData oldHuman && imported is HumanRoleData newHuman)
            {
                newHuman.DearName = oldHuman.DearName; newHuman.HeroName = oldHuman.HeroName; newHuman.DeputyHeroName = oldHuman.DeputyHeroName;
            }
            _data = imported;
            RefreshShow();
            _services.Dialogs.ShowMessage(this, "角色数据导入成功！！！", "提示信息", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { _services.Dialogs.ShowMessage(this, "读取文件出现错误！！！\r\n文件格式可能不正确\r\n" + ex.Message, "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Exclamation); }
    }

    private void PullEditorFields()
    {
        // Account and character name are displayed by the Delphi form but are not written back by its change handler.
        _data.CurrentMap = GetText("CurrentMap").Trim(); _data.CurrentX = ParseUShort(GetText("CurrentX")); _data.CurrentY = ParseUShort(GetText("CurrentY"));
        _data.Level = ParseInt(GetText("Level"), _data.Level); _data.PkPoints = ParseInt(GetText("PkPoints"), _data.PkPoints);
        if (_data is not HumanRoleData h) return;
        h.StoragePassword = GetText("StoragePassword").Trim(); h.DearName = GetText("DearName").Trim(); h.MasterName = GetText("MasterName").Trim(); h.IsMaster = _isMaster.Checked;
        h.HomeMap = GetText("HomeMap").Trim(); h.HomeX = ParseUShort(GetText("HomeX")); h.HomeY = ParseUShort(GetText("HomeY"));
        h.Gold = ParseUInt(GetText("Gold")); h.GameGold = ParseUInt(GetText("GameGold")); h.GamePoints = ParseUInt(GetText("GamePoints")); h.PaymentPoints = ParseInt(GetText("PaymentPoints"), 0);
        h.CreditPoints = ParseInt(GetText("CreditPoints"), 0); h.Contribution = ParseUShort(GetText("Contribution")); h.BonusPoints = ParseInt(GetText("BonusPoints"), 0);
        h.GameDiamond = ParseUInt(GetText("GameDiamond")); h.GameGird = ParseUInt(GetText("GameGird"));
        for (var i = 0; i < h.BonusAbility.Length; i++) h.BonusAbility[i] = ParseInt(GetText($"Bonus{i}"), 0);
    }

    private string GetText(string key) => _text.TryGetValue(key, out var box) ? box.Text :
        _numbers.TryGetValue(key, out var number) ? number.Value.ToString(CultureInfo.InvariantCulture) : "";
    private void SetText(string key, string value)
    {
        if (_text.TryGetValue(key, out var box)) box.Text = value;
        else if (_numbers.TryGetValue(key, out var number) && decimal.TryParse(value, NumberStyles.Integer,
                     CultureInfo.InvariantCulture, out var parsed))
            number.Value = Math.Clamp(parsed, number.Minimum, number.Maximum);
    }
    private static int ParseInt(string text, int fallback) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;
    private static ushort ParseUShort(string text) => ushort.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : (ushort)0;
    private static uint ParseUInt(string text) => uint.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    private static string CellText(DataGridView grid, int row, int column) => row < grid.Rows.Count ? Convert.ToString(grid.Rows[row].Cells[column].Value, CultureInfo.InvariantCulture) ?? "" : "";

    private static ListView MakeList(params string[] columns)
    {
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, MultiSelect = false };
        foreach (var column in columns) list.Columns.Add(column, column == "参数" ? 220 : -2);
        return list;
    }

    private static DataGridView MakeVariableGrid(string name)
    {
        var grid = new DataGridView { Dock = DockStyle.Fill, Name = name, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "变量名", ReadOnly = true, FillWeight = 20 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "变量值", FillWeight = 80 });
        return grid;
    }
}
