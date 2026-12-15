using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin;

public interface IGuiEditIniStore
{
    string ReadString(string fileName, string section, string key, string defaultValue);
    void WriteString(string fileName, string section, string key, string value);
}

/// <summary>Host services owned by Main/GuiEdit.dll and the shared resource configuration.</summary>
public interface IGuiEditHost
{
    string ApplicationDirectory { get; }
    string ExecutableDirectory { get; }
    string ResourcesDirectory { get; }
    IGuiEditIniStore Ini { get; }
    bool EditUiDocument(string documentName, int interfaceKind, Stream document);
    bool TryLoadDefaultUiResource(string documentName, out byte[] data);
    bool Confirm(string title, string message);
    string? SelectImageLibraryDirectory(string currentDirectory);
    void RefreshMainConfiguration();
    void MarkResourcesChanged();
}

public sealed record GuiEditPakSetting(string FileName, string Password);

/// <summary>Core recovered configuration, document-stream and hint-table behavior.</summary>
public sealed class GuiEditController : IDisposable
{
    public const int HintWindowRows = 14;
    public const int HintWindowRecordSize = 96;
    public const int HintTextRows = 208;
    public const int HintTextRecordSize = 82;
    public const int HintTextNodeSize = 83;
    public static readonly string[] HintAlignNames = ["左", "右", "中"];
    public static readonly string[] HintLineKindNames = ["装备名称", "顶行描述", "装备图标(Ask)", "升级次数(星星)", "自定义进度条", "基础属性"];
    public static readonly string[] HintPropertyNames = ["重量", "持久", "数量", "品质"];
    public static readonly string[] DefaultHintTexts = ["重量: <$v>", "持久: <$v>", "数量: <$v>", "品质: <$v>"];
    public static readonly string[] AskHintTexts = ["<TextW:80:-1:重量:><$v>", "<TextW:80:-1:持久:><$v>", "<TextW:80:-1:数量:><$v>", "<TextW:80:-1:品质:><$v>"];
    public static readonly string[] OldHintTexts = ["重量<$v>", "持久<$v>", "数量<$v>", "品质<$v>"];

    // This table is the recovered constant list from GuiEdit.pas, in exact row order.
    public static readonly string[] HintWindowSections =
    ["ItemName", "TopDesc", "ItemIcon", "UpgradeStar", "ItemProgress", "Base", "FlutesInfo", "Elements", "CustomProperty", "InsuranceInfo", "ItemFrom", "SellInfo", "TZInfo", "ItemDesc"];

    private static readonly string[] HintTextSections = ("Weight,Dura,Count,Quality,Content,Capacity,Purity,StarCount,TransferCount,UseCount," +
        "RepairDura,HP,HP2,HP3,HP4,HP5,MP,MP2,MP3,MP4,MP5,HPMP,HPMP2,Level,Exp,NGPoint,NGPoint2," +
        "NGPoint3,NGPoint4,Burden,Burden2,Burden3,DC,DC2,DC3,MC,MC2,MC3,SC,SC2,SC3,AC,AC2,AC3," +
        "MAC,MAC2,MAC3,HintPoint,HintPoint2,HintPoint3,SpeedPoint,SpeedPoint2,SpeedPoint3," +
        "Strength,Strength2,Holy,Holy2,Lucky,Lucky2,Lucky3,Curse,Curse2,HPValue,HPValue2,MPValue," +
        "MPValue2,AttackSpeed,AttackSpeed2,AttackSpeed3,AttackSpeed4,AttackSpeed5,BagWeight," +
        "BagWeight2,HealthRecover,HealthRecover2,HealthRecover3,SpellRecover,SpellRecover2," +
        "SpellRecover3,PoisonRecover,PoisonRecover2,PoisonRecover3,MagicAvoid,MagicAvoid2," +
        "MagicAvoid3,PoisonAvoid,PoisonAvoid2,PoisonAvoid3,ProtectiveRate,FrozenRate,CobwebRate," +
        "ReactiveReate,ParalysisRate,MDParalysisRate,NeedJob,NeedFixedLvel,NeedLevel,NeedPrestige," +
        "NeedDC,NeedMC,NeedSC,NeedReLevel,NeedReLevel2,NeedGuildMaster,NeedGuildMember," +
        "NeedShabakMaster,NeedShabakMember,NeedMember,NeedMemberLevel,NeedMemberType,NeedJobWarr," +
        "NeedJobWizard,NeedJobTaos,LimitedItem,LimitedItemTimeOut,InsuranceGoldType,InsurancePrice," +
        "InsuranceCount,ItemFromTitle,ItemFromMaker,ItemFromGM,ItemFromNPC,ItemFromShop," +
        "ItemFromSysGive,ItemFromMine,ItemFromBox,ItemFromButchItem,ItemFromCaptureMon," +
        "ItemFromSellToShop,ItemFromMakerName,ItemFromTime,ItemFromMonster,ItemFromMap," +
        "ItemFromKiller,ItemFromBuyer,ElementNewProperty01,ElementNewProperty02," +
        "ElementNewProperty03,ElementNewProperty04,ElementNewProperty05,ElementNewProperty06," +
        "ElementNewProperty07,ElementNewProperty08,ElementNewProperty09,ElementNewProperty10," +
        "ElementNewProperty11,ElementNewProperty12,ElementNewProperty13,ElementNewProperty14," +
        "ElementNewProperty15,ElementNewProperty16,ElementNewProperty17,ElementNewProperty18," +
        "ElementNewProperty19,ElementNewProperty20,ElementNewProperty21,ElementNewProperty22," +
        "ElementNewProperty23,ElementNewProperty24,ElementNewProperty25,ElementNewProperty01_2," +
        "ElementNewProperty02_2,ElementNewProperty03_2,ElementNewProperty04_2," +
        "ElementNewProperty05_2,ElementNewProperty06_2,ElementNewProperty07_2," +
        "ElementNewProperty08_2,ElementNewProperty09_2,ElementNewProperty10_2," +
        "ElementNewProperty11_2,ElementNewProperty12_2,ElementNewProperty13_2," +
        "ElementNewProperty14_2,ElementNewProperty15_2,ElementNewProperty16_2," +
        "ElementNewProperty17_2,ElementNewProperty18_2,ElementNewProperty19_2," +
        "ElementNewProperty20_2,ElementNewProperty21_2,ElementNewProperty22_2," +
        "ElementNewProperty23_2,ElementNewProperty24_2,ElementNewProperty25_2,ExpFull," +
        "CumulativeExp,ReleaseExpNeed,PetEgg,Skill,OpenBoxHint,OpenBoxKeyHint,ContinueUse," +
        "CumulativeUse,UpgradeItemType,UpgradeItemRate,UpgradeItemLevelLimte,UpgradeItemOK," +
        "UpgradeItemFail,MagicBookHero,MagicBookNG,MagicBookContinue,MagicBookGroup,MagicBookWarr," +
        "MagicBookWizard,MagicBookTaos,MagicBookGeneral,HintDblClickOpenBagGrid").Split(',');

    private readonly IGuiEditHost _host;
    private readonly MemoryStream[] _uiStreams = Enumerable.Range(0, 6).Select(_ => new MemoryStream()).ToArray();
    private readonly MemoryStream _jsyStream = new();
    private readonly Encoding _ansiEncoding;
    private bool _disposed;

    public GuiEditController(IGuiEditHost host, Encoding? ansiEncoding = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _ansiEncoding = ansiEncoding ?? Encoding.Latin1;
    }

    public string ImageLibraryDirectory { get; set; } = @"D:\热血传奇";
    public string[] UiFileNames { get; } = Enumerable.Range(1, 5).Select(i => $"NewUI{i}.PAK").ToArray();
    public string[] UiPasswords { get; } = Enumerable.Repeat("GEEM2", 5).ToArray();
    public bool HintTextSaveEnabled { get; private set; }
    public byte[] HintWindowTable { get; private set; } = new byte[HintWindowRows * HintWindowRecordSize];
    public byte[] HintTextTable { get; private set; } = new byte[HintTextRows * HintTextRecordSize];

    public static string UiName(int index, bool is205) => index switch
    {
        0 when is205 => "Mir205",
        1 when is205 => "MirConfigDlg205",
        2 when is205 => "StateWin205",
        0 => "Mir",
        1 => "MirConfigDlg",
        2 => "StateWin",
        _ => string.Empty
    };

    public static int UiStreamIndex(int index, bool is205)
    {
        if (index is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(index));
        return index + (is205 ? 3 : 0);
    }

    public Stream GetUiStream(int slot)
    {
        if ((uint)slot >= _uiStreams.Length) throw new ArgumentOutOfRangeException(nameof(slot));
        return _uiStreams[slot];
    }

    public void LoadConfiguration()
    {
        string fileName = Path.Combine(_host.ApplicationDirectory, "GUI_Config.ini");
        ImageLibraryDirectory = _host.Ini.ReadString(fileName, "Setup", "ImageLibrary", @"D:\热血传奇");
        for (int i = 0; i < 5; i++)
        {
            string section = $"NewUI{i + 1}_PAK";
            UiFileNames[i] = _host.Ini.ReadString(fileName, section, "FileName", $"NewUI{i + 1}.PAK");
            UiPasswords[i] = _host.Ini.ReadString(fileName, section, "Password", "GEEM2");
        }
    }

    public void SaveConfiguration()
    {
        string fileName = Path.Combine(_host.ApplicationDirectory, "GUI_Config.ini");
        _host.Ini.WriteString(fileName, "Setup", "ImageLibrary", ImageLibraryDirectory);
        _host.Ini.WriteString(fileName, "Setup", "ResourcesDir", _host.ResourcesDirectory);
        for (int i = 0; i < 5; i++)
        {
            string section = $"NewUI{i + 1}_PAK";
            _host.Ini.WriteString(fileName, section, "FileName", UiFileNames[i]);
            _host.Ini.WriteString(fileName, section, "Password", UiPasswords[i]);
        }
    }

    public void SaveConfigurationAndRefresh()
    {
        SaveConfiguration();
        _host.RefreshMainConfiguration();
    }

    public void OpenUiInDesigner(int index, bool is205)
    {
        string name = UiName(index, is205);
        if (name.Length == 0) return;
        var stream = _uiStreams[UiStreamIndex(index, is205)];
        if (stream.Length == 0)
        {
            string path = Path.Combine(_host.ExecutableDirectory, "NewUI", name + ".ui");
            if (File.Exists(path))
            {
                using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                stream.SetLength(0);
                stream.Position = 0;
                source.CopyTo(stream);
            }
            else if (_host.TryLoadDefaultUiResource(name, out byte[] resource))
            {
                stream.SetLength(0);
                stream.Position = 0;
                stream.Write(resource);
            }
        }

        stream.Position = 0;
        // The original call is silent if GuiEdit.dll or its ShowDlg export is unavailable.
        _host.EditUiDocument(name, index + (is205 ? 3 : 0), stream);
    }

    public void OpenUiButton(int index, int clientVersionItemIndex)
    {
        SaveConfiguration();
        OpenUiInDesigner(index, clientVersionItemIndex == 1);
    }

    public void OpenJsyDesigner()
    {
        SaveConfiguration();
        if (_jsyStream.Length == 0)
        {
            string path = Path.Combine(_host.ExecutableDirectory, "NewUI", "JSY.ini");
            if (File.Exists(path))
            {
                using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                _jsyStream.SetLength(0);
                _jsyStream.Position = 0;
                source.CopyTo(_jsyStream);
            }
        }
        _jsyStream.Position = 0;
        // The host normally creates TFrmJSYDesign, loads/saves its stream-backed INI, and writes changes in place.
        _host.EditUiDocument("JSY", -1, _jsyStream);
    }

    public void SaveAllUiFiles()
    {
        // Original button order is version 0 indices 0..2, then version 1 indices 0..2.
        foreach (var item in GetUiFileSaveSequence())
        {
            string path = Path.Combine(_host.ExecutableDirectory, "NewUI", item.Name + ".ui");
            SaveUiStream(_uiStreams[item.StreamSlot], path);
        }
    }

    public static IReadOnlyList<(string Name, int StreamSlot)> GetUiFileSaveSequence() =>
        Enumerable.Range(0, 6).Select(slot => (UiName(slot % 3, slot >= 3), slot)).ToArray();

    public static bool SaveUiStream(Stream? stream, string path)
    {
        if (stream is null || stream.Length <= 0) return false;
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        stream.Position = 0;
        using var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        stream.CopyTo(output);
        return true;
    }

    public bool RestoreAllUiFiles()
    {
        if (!_host.Confirm("确认信息", "是否要撤销所有UI修改，恢复到默认配置？")) return false;
        // Preserve the recovered caller arguments, including its unusual index/version mapping.
        for (int i = 0; i <= 5; i++) RestoreUiFile(i, i >= 3);
        return true;
    }

    private void RestoreUiFile(int arrayIndex, bool versionFlag)
    {
        string name = UiName(arrayIndex, versionFlag);
        if (name.Length == 0) return;
        if (!_host.TryLoadDefaultUiResource(name, out byte[] resource)) return;
        var stream = _uiStreams[arrayIndex];
        stream.SetLength(0);
        stream.Position = 0;
        stream.Write(resource);
        stream.Position = 0;
    }

    public void LoadHintTables(byte[] hintWindowTable, byte[] hintTextTable)
    {
        if (hintWindowTable.Length != HintWindowRows * HintWindowRecordSize)
            throw new ArgumentException("Expected the Delphi 14 x 96-byte item-hint table.", nameof(hintWindowTable));
        if (hintTextTable.Length != HintTextRows * HintTextRecordSize)
            throw new ArgumentException("Expected the Delphi 208 x 82-byte hint-text table.", nameof(hintTextTable));
        HintWindowTable = (byte[])hintWindowTable.Clone();
        HintTextTable = (byte[])hintTextTable.Clone();
    }

    public byte[] CreateHintWindowNode(int row)
    {
        ValidateHintWindowRow(row);
        var node = new byte[HintWindowRecordSize];
        Buffer.BlockCopy(HintWindowTable, row * HintWindowRecordSize, node, 0, HintWindowRecordSize);
        return node;
    }

    public byte[] CreateHintTextNode(int row)
    {
        if ((uint)row >= HintTextRows) throw new ArgumentOutOfRangeException(nameof(row));
        var node = new byte[HintTextNodeSize];
        node[0] = checked((byte)row);
        Buffer.BlockCopy(HintTextTable, row * HintTextRecordSize, node, 1, HintTextRecordSize);
        return node;
    }

    public void SetHintWindowChecked(int row, byte[] node, bool isChecked)
    {
        ValidateHintWindowNode(row, node);
        node[2] = isChecked ? (byte)1 : (byte)0;
        HintTextSaveEnabled = true;
    }

    public void ToggleHintWindowIcon(int row, byte[] node)
    {
        ValidateHintWindowNode(row, node);
        node[4] ^= 1;
        HintTextSaveEnabled = true;
    }

    public void MoveHintWindowRow(int fromIndex, int toIndex)
    {
        ValidateHintWindowRow(fromIndex);
        ValidateHintWindowRow(toIndex);
        if (fromIndex == toIndex) return;
        byte[] row = HintWindowTable.AsSpan(fromIndex * HintWindowRecordSize, HintWindowRecordSize).ToArray();
        if (fromIndex < toIndex)
            HintWindowTable.AsSpan((fromIndex + 1) * HintWindowRecordSize, (toIndex - fromIndex) * HintWindowRecordSize)
                .CopyTo(HintWindowTable.AsSpan(fromIndex * HintWindowRecordSize));
        else
            HintWindowTable.AsSpan(toIndex * HintWindowRecordSize, (fromIndex - toIndex) * HintWindowRecordSize)
                .CopyTo(HintWindowTable.AsSpan((toIndex + 1) * HintWindowRecordSize));
        row.CopyTo(HintWindowTable.AsSpan(toIndex * HintWindowRecordSize));
        HintTextSaveEnabled = true;
    }

    public void RestoreHintText(byte[] node, HintTextStyle style)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Length != HintTextNodeSize) throw new ArgumentException("Expected an 83-byte Delphi hint-text node.", nameof(node));
        int propertyIndex = node[0];
        if ((uint)propertyIndex >= 4) throw new ArgumentOutOfRangeException(nameof(node), "The source default table contains four rows.");
        string text = style switch
        {
            HintTextStyle.Default => DefaultHintTexts[propertyIndex],
            HintTextStyle.Ask => AskHintTexts[propertyIndex],
            HintTextStyle.Old => OldHintTexts[propertyIndex],
            _ => throw new ArgumentOutOfRangeException(nameof(style))
        };
        WriteShortString(node.AsSpan(2, 80), text);
        HintTextSaveEnabled = true;
    }

    public string ReadHintText(byte[] node)
    {
        if (node.Length != HintTextNodeSize) throw new ArgumentException("Expected an 83-byte Delphi hint-text node.", nameof(node));
        int length = Math.Min((int)node[2], 79);
        return _ansiEncoding.GetString(node, 3, length);
    }

    public void SaveHintTables(IEnumerable<byte[]> hintWindowNodes, IEnumerable<byte[]> hintTextNodes)
    {
        int row = 0;
        foreach (var node in hintTextNodes)
        {
            if (node.Length != HintTextNodeSize) throw new ArgumentException("Expected 83-byte hint-text nodes.", nameof(hintTextNodes));
            int index = node[0];
            if (index >= HintTextRows) throw new ArgumentOutOfRangeException(nameof(hintTextNodes));
            Buffer.BlockCopy(node, 1, HintTextTable, index * HintTextRecordSize, HintTextRecordSize);
        }

        foreach (var node in hintWindowNodes)
        {
            if (row >= HintWindowRows) throw new ArgumentException("Too many hint-window nodes.", nameof(hintWindowNodes));
            if (node.Length != HintWindowRecordSize) throw new ArgumentException("Expected 96-byte hint-window nodes.", nameof(hintWindowNodes));
            int offset = row++ * HintWindowRecordSize;
            Buffer.BlockCopy(node, 0, HintWindowTable, offset, 6);
            Buffer.BlockCopy(node, 8, HintWindowTable, offset + 8, 4);
            Buffer.BlockCopy(node, 12, HintWindowTable, offset + 12, 80);
        }
        if (row != HintWindowRows) throw new ArgumentException("Expected 14 hint-window nodes.", nameof(hintWindowNodes));

        SaveItemHintTextIni();
        SaveItemHintIni();
        HintTextSaveEnabled = false;
    }

    public static int HintTextRowCount => HintTextSections.Length;
    public static string HintTextSectionName(int row) => (uint)row < HintTextSections.Length ? HintTextSections[row] : string.Empty;

    public void SelectImageLibraryDirectory()
    {
        var directory = _host.SelectImageLibraryDirectory(ImageLibraryDirectory);
        if (directory is not null) ImageLibraryDirectory = directory;
    }

    public void MarkResourcesChanged() => _host.MarkResourcesChanged();

    private void WriteShortString(Span<byte> destination, string value)
    {
        destination.Clear();
        int count = Math.Min(255, _ansiEncoding.GetByteCount(value));
        // The original buffer is 80 bytes; its first byte is the actual short-string byte length.
        count = Math.Min(count, destination.Length - 1);
        destination[0] = (byte)count;
        byte[] encoded = _ansiEncoding.GetBytes(value);
        encoded.AsSpan(0, count).CopyTo(destination[1..]);
    }

    private void SaveItemHintTextIni()
    {
        string fileName = Path.Combine(_host.ApplicationDirectory, "ItemHintText.ini");
        for (int row = 0; row < HintTextRows; row++)
        {
            ReadOnlySpan<byte> record = HintTextTable.AsSpan(row * HintTextRecordSize, HintTextRecordSize);
            _host.Ini.WriteString(fileName, HintTextSectionName(row), "Alignment",
                record[0].ToString(CultureInfo.InvariantCulture));
            _host.Ini.WriteString(fileName, HintTextSectionName(row), "HintText", ReadShortString(record[1..81]));
        }
    }

    private void SaveItemHintIni()
    {
        string fileName = Path.Combine(_host.ApplicationDirectory, "ItemHint.ini");
        for (int row = 0; row < HintWindowRows; row++)
        {
            ReadOnlySpan<byte> record = HintWindowTable.AsSpan(row * HintWindowRecordSize, HintWindowRecordSize);
            string section = HintWindowSections[record[1]];
            _host.Ini.WriteString(fileName, section, "Index", row.ToString(CultureInfo.InvariantCulture));
            _host.Ini.WriteString(fileName, section, "ShowSpliter", record[2] == 0 ? "False" : "True");
            _host.Ini.WriteString(fileName, section, "HintWindow", record[3].ToString(CultureInfo.InvariantCulture));
            _host.Ini.WriteString(fileName, section, "ShowNormalHint", record[4] == 0 ? "False" : "True");
            _host.Ini.WriteString(fileName, section, "Color",
                BinaryPrimitives.ReadInt32LittleEndian(record[8..12]).ToString(CultureInfo.InvariantCulture));
            _host.Ini.WriteString(fileName, section, "Alignment", record[5].ToString(CultureInfo.InvariantCulture));
            _host.Ini.WriteString(fileName, section, "ShowText", ReadShortString(record[12..92]));
        }
    }

    private string ReadShortString(ReadOnlySpan<byte> source)
    {
        int length = Math.Min((int)source[0], source.Length - 1);
        return _ansiEncoding.GetString(source.Slice(1, length));
    }

    private static void ValidateHintWindowRow(int row)
    {
        if ((uint)row >= HintWindowRows) throw new ArgumentOutOfRangeException(nameof(row));
    }

    private static void ValidateHintWindowNode(int row, byte[] node)
    {
        ValidateHintWindowRow(row);
        if (node.Length != HintWindowRecordSize) throw new ArgumentException("Expected a 96-byte Delphi hint-window node.", nameof(node));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var stream in _uiStreams) stream.Dispose();
        _jsyStream.Dispose();
    }
}

public enum HintTextStyle { Default, Ask, Old }

/// <summary>
/// Reconstructed core of the 683x544 VCL TfrmGUI. The designer DLL and VCL
/// VirtualTrees are host boundaries; recovered persistence and stream behavior
/// is implemented by GuiEditController.
/// </summary>
public sealed class TfrmGUI : Form
{
    private readonly GuiEditController _controller;
    private readonly IGuiEditHost _host;
    private readonly TextBox _imageLibrary = new() { Width = 390 };
    private readonly TextBox[] _pakNames = new TextBox[5];
    private readonly TextBox[] _pakPasswords = new TextBox[5];
    private readonly ComboBox _clientVersion = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };

    public GuiEditController Controller => _controller;

    public TfrmGUI(IGuiEditHost host, Encoding? ansiEncoding = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _controller = new GuiEditController(host, ansiEncoding);
        Text = "界面UI设置";
        ClientSize = new System.Drawing.Size(683, 544);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = true;
        MaximizeBox = false;
        FormClosed += (_, _) => _controller.Dispose();
        BuildControls();
        Load += (_, _) => LoadSettings();
    }

    private void BuildControls()
    {
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var basic = new TabPage("资源与界面") { Padding = new Padding(8) };
        tabs.TabPages.Add(basic);
        Controls.Add(tabs);

        var library = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, WrapContents = false };
        library.Controls.Add(new Label { Text = "客户端图片目录", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
        library.Controls.Add(_imageLibrary);
        var choose = new Button { Text = "选择...", AutoSize = true };
        choose.Click += (_, _) => { _controller.ImageLibraryDirectory = _imageLibrary.Text; _controller.SelectImageLibraryDirectory(); _imageLibrary.Text = _controller.ImageLibraryDirectory; };
        library.Controls.Add(choose);
        basic.Controls.Add(library);

        var paks = new TableLayoutPanel { Dock = DockStyle.Top, Height = 190, ColumnCount = 3, RowCount = 6, AutoSize = false };
        paks.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
        paks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        paks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        paks.Controls.Add(new Label { Text = "文件", AutoSize = true }, 1, 0);
        paks.Controls.Add(new Label { Text = "密码", AutoSize = true }, 2, 0);
        for (int i = 0; i < 5; i++)
        {
            paks.Controls.Add(new Label { Text = $"界面 {i + 1}", AutoSize = true }, 0, i + 1);
            _pakNames[i] = new TextBox { Dock = DockStyle.Fill };
            _pakPasswords[i] = new TextBox { Dock = DockStyle.Fill };
            paks.Controls.Add(_pakNames[i], 1, i + 1);
            paks.Controls.Add(_pakPasswords[i], 2, i + 1);
        }
        basic.Controls.Add(paks);

        var editBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 70, WrapContents = true };
        _clientVersion.Items.AddRange(["默认版本", "205 版"]);
        _clientVersion.SelectedIndex = 0;
        editBar.Controls.Add(_clientVersion);
        AddButton(editBar, "主界面", () => OpenUi(0));
        AddButton(editBar, "游戏设置界面", () => OpenUi(1));
        AddButton(editBar, "组合界面", () => OpenUi(2));
        AddButton(editBar, "保存 UI 文件", () => { SyncToController(); _controller.SaveAllUiFiles(); });
        AddButton(editBar, "恢复默认", () => { if (_controller.RestoreAllUiFiles()) MessageBox.Show(this, "已尝试恢复可用的默认资源。", "恢复界面", MessageBoxButtons.OK, MessageBoxIcon.Information); });
        basic.Controls.Add(editBar);

        var hintInfo = new Label
        {
            Dock = DockStyle.Top,
            Height = 72,
            Text = "提示编辑数据沿用原 14 条窗口记录与 208 条提示文本记录。" + Environment.NewLine +
                   "虚拟树编辑器依赖原始 Designer/VCL 组件；保存、排序、勾选和默认文本恢复逻辑由 Controller 提供。",
            AutoSize = false
        };
        basic.Controls.Add(hintInfo);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft };
        AddButton(bottom, "保存设置", SaveSettings);
        Controls.Add(bottom);
    }

    private void AddButton(Control parent, string text, Action action)
    {
        var button = new Button { Text = text, AutoSize = true, Margin = new Padding(5) };
        button.Click += (_, _) => action();
        parent.Controls.Add(button);
    }

    private void LoadSettings()
    {
        _controller.LoadConfiguration();
        _imageLibrary.Text = _controller.ImageLibraryDirectory;
        for (int i = 0; i < 5; i++)
        {
            _pakNames[i].Text = _controller.UiFileNames[i];
            _pakPasswords[i].Text = _controller.UiPasswords[i];
        }
    }

    private void SyncToController()
    {
        _controller.ImageLibraryDirectory = _imageLibrary.Text;
        for (int i = 0; i < 5; i++)
        {
            _controller.UiFileNames[i] = _pakNames[i].Text;
            _controller.UiPasswords[i] = _pakPasswords[i].Text;
        }
    }

    private void OpenUi(int index)
    {
        SyncToController();
        _controller.OpenUiButton(index, _clientVersion.SelectedIndex);
    }

    private void SaveSettings()
    {
        SyncToController();
        _controller.SaveConfiguration();
        MessageBox.Show(this, "保存配置成功！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        _host.RefreshMainConfiguration();
    }
}
