using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Host bridge for the engine-owned arrays, INI file, packed/compressed payloads, and network sender
/// used by uFrmCustomItemProperty.pas. Array indexes in this interface are Delphi's 1-based indexes.
/// </summary>
public interface ICustomItemPropertyHost
{
    bool IsStartReady { get; }

    bool GetPropertyCheck(int oneBasedIndex);
    void SetPropertyCheck(int oneBasedIndex, bool value);
    string GetPropertyBindName(int oneBasedIndex);
    void SetPropertyBindName(int oneBasedIndex, string value);

    void WriteSetupBoolean(string key, bool value);
    void WriteSetupString(string key, string value);

    uint CustomPropertyConfigCrc { get; }
    void RebuildCustomItemPropertyConfig();
    void SendCustomItemPropertyConfig();

    string TextVariableListText { get; set; }
    uint TextVariableListCrc { get; }
    void SaveCustomItemPropertyTextVariableList();
    void SendCustomItemPropertyTextVariableList();
}

/// <summary>
/// WinForms port of the Delphi custom equipment property settings dialog.
/// </summary>
public sealed class uFrmCustomItemProperty : Form
{
    public const int PropertyCount = 60;

    private readonly ICustomItemPropertyHost _host;
    private readonly CheckBox[] _checks = new CheckBox[PropertyCount];
    private readonly TextBox[] _bindNames = new TextBox[PropertyCount];
    private readonly Button _savePropertiesButton = new();
    private readonly Button _saveTextButton = new();
    private readonly RichTextBox _textVariables = new();
    private readonly Label _lineNumber = new();
    private bool _initializing;

    public uFrmCustomItemProperty(ICustomItemPropertyHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        BuildDialog();
        LoadHostState();
    }

    /// <summary>Matches ShowFrmCustomItemProperty: no dialog is shown before engine startup is ready.</summary>
    public static DialogResult? ShowFrmCustomItemProperty(ICustomItemPropertyHost host, IWin32Window? owner = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.IsStartReady)
            return null;

        using var dialog = new uFrmCustomItemProperty(host);
        return owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
    }

    private void BuildDialog()
    {
        Text = "自定义装备属性设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(922, 541);
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var bindTab = new TabPage("绑定属性显示");
        var textTab = new TabPage("Text变量") { Padding = new Padding(2) };
        tabs.TabPages.Add(bindTab);
        tabs.TabPages.Add(textTab);
        Controls.Add(tabs);

        var propertyPanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        bindTab.Controls.Add(propertyPanel);

        // The DFM has 20 rows in each of three columns (indexes 1-20, 21-40, 41-60).
        for (var index = 1; index <= PropertyCount; index++)
        {
            var column = (index - 1) / 20;
            var row = (index - 1) % 20;
            var left = 6 + column * 308;
            var top = 6 + row * 24;

            var check = new CheckBox
            {
                Name = $"chk{index:00}",
                Tag = index,
                Text = GetCaption(index),
                Location = new Point(left, top),
                Size = new Size(116, 17),
                AutoEllipsis = true,
                UseVisualStyleBackColor = true
            };
            check.CheckedChanged += (_, _) => MarkPropertySettingsDirty();
            _checks[index - 1] = check;
            propertyPanel.Controls.Add(check);

            var name = new TextBox
            {
                Name = $"edtShowName{index:00}",
                Tag = index,
                Location = new Point(left + 115, top - 2),
                Size = new Size(170, 20),
                AutoSize = false,
                MaxLength = 80
            };
            name.TextChanged += (_, _) => MarkPropertySettingsDirty();
            _bindNames[index - 1] = name;
            propertyPanel.Controls.Add(name);
        }

        var propertiesFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            BackColor = SystemColors.Control
        };
        var propertyHelp = new Label
        {
            AutoSize = false,
            Location = new Point(8, 5),
            Size = new Size(810, 26),
            ForeColor = Color.Blue,
            Text = "说明：客户端只显示勾选属性，未勾选不显示；前面的数字是属性位置；$$1 $$2 $$3 分别表示属性 3 个值的变量；<TEXT:行数> 表示取 Text 变量的指定行数。"
        };
        _savePropertiesButton.Text = "保存";
        _savePropertiesButton.Location = new Point(833, 3);
        _savePropertiesButton.Size = new Size(75, 25);
        _savePropertiesButton.Enabled = false;
        _savePropertiesButton.Click += (_, _) => SaveProperties();
        propertiesFooter.Controls.Add(propertyHelp);
        propertiesFooter.Controls.Add(_savePropertiesButton);
        bindTab.Controls.Add(propertiesFooter);
        propertiesFooter.BringToFront();

        var textFooter = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 34,
            BackColor = SystemColors.Control
        };
        _lineNumber.Location = new Point(1, 10);
        _lineNumber.Size = new Size(120, 19);
        _lineNumber.Font = new Font(Font, FontStyle.Bold);
        _lineNumber.Text = "当前行：1";
        var textHelp = new Label
        {
            AutoSize = false,
            Location = new Point(137, 6),
            Size = new Size(680, 24),
            ForeColor = Color.Blue,
            Text = "说明：<TEXT:1> 表示取上面文本第一行；<TEXT:$$1>，当变量 $$1 为 10 时，表示取上面文本第 10 行。"
        };
        _saveTextButton.Text = "保存";
        _saveTextButton.Location = new Point(835, 4);
        _saveTextButton.Size = new Size(75, 25);
        _saveTextButton.Enabled = false;
        _saveTextButton.Click += (_, _) => SaveTextVariables();
        textFooter.Controls.Add(_lineNumber);
        textFooter.Controls.Add(textHelp);
        textFooter.Controls.Add(_saveTextButton);

        _textVariables.Dock = DockStyle.Fill;
        _textVariables.AcceptsTab = true;
        _textVariables.WordWrap = false;
        _textVariables.ScrollBars = RichTextBoxScrollBars.Vertical;
        _textVariables.TextChanged += (_, _) =>
        {
            if (!_initializing)
                _saveTextButton.Enabled = true;
            UpdateLineNumber();
        };
        _textVariables.KeyUp += (_, _) => UpdateLineNumber();
        _textVariables.MouseDown += (_, _) => UpdateLineNumber();
        textTab.Controls.Add(_textVariables);
        textTab.Controls.Add(textFooter);
        textFooter.BringToFront();
    }

    private static string GetCaption(int index)
    {
        string description = index switch
        {
            1 => "AC属性显示：",
            2 => "MAC属性显示：",
            3 => "DC属性显示：",
            4 => "MC属性显示：",
            5 => "SC属性显示：",
            6 => "MaxHP属性：",
            7 => "MaxMP属性：",
            _ => $"绑定无属性{index - 7}："
        };
        return $"{index:00} {description}";
    }

    private void LoadHostState()
    {
        _initializing = true;
        try
        {
            for (var index = 1; index <= PropertyCount; index++)
            {
                _checks[index - 1].Checked = _host.GetPropertyCheck(index);
                _bindNames[index - 1].Text = _host.GetPropertyBindName(index) ?? string.Empty;
            }

            _textVariables.Text = _host.TextVariableListText ?? string.Empty;
            _savePropertiesButton.Enabled = false;
            _saveTextButton.Enabled = false;
            UpdateLineNumber();
        }
        finally
        {
            _initializing = false;
        }
    }

    private void MarkPropertySettingsDirty()
    {
        if (!_initializing)
            _savePropertiesButton.Enabled = true;
    }

    private void SaveProperties()
    {
        Wave9_087_CustomItemPropertySavePolicy.Save(
            index => _checks[index - 1].Checked,
            index => _bindNames[index - 1].Text,
            _host.SetPropertyCheck,
            _host.SetPropertyBindName,
            _host.WriteSetupBoolean,
            _host.WriteSetupString,
            () => _host.CustomPropertyConfigCrc,
            _host.RebuildCustomItemPropertyConfig,
            _host.SendCustomItemPropertyConfig,
            () => _savePropertiesButton.Enabled = false);
    }

    private void SaveTextVariables()
    {
        _host.TextVariableListText = _textVariables.Text;
        var oldCrc = _host.TextVariableListCrc;
        // The Delphi helper updates the compressed data and CRC before attempting the file write,
        // and swallows file errors; preserve that contract at this UI boundary.
        try
        {
            _host.SaveCustomItemPropertyTextVariableList();
        }
        catch
        {
            // Match SaveCustomItemPropertyTextVarList's empty exception handler.
        }

        if (oldCrc != _host.TextVariableListCrc)
            _host.SendCustomItemPropertyTextVariableList();

        _saveTextButton.Enabled = false;
    }

    private void UpdateLineNumber()
    {
        var line = _textVariables.GetLineFromCharIndex(_textVariables.SelectionStart) + 1;
        _lineNumber.Text = $"当前行：{line}";
    }
}
