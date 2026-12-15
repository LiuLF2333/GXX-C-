using System.Collections.ObjectModel;
using System.Drawing;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>
/// Typed INI access used by the Delphi designer's LoadFromIniStream and
/// SaveToIniStream helpers. The real launcher supplies an adapter over its
/// FastIniStream; the in-memory implementation is useful for tests and previews.
/// </summary>
public interface IDesignerIni
{
    int ReadInteger(string section, string key, int defaultValue);
    bool ReadBoolean(string section, string key, bool defaultValue);
    string ReadString(string section, string key, string defaultValue);
    void WriteInteger(string section, string key, int value);
    void WriteBoolean(string section, string key, bool value);
    void WriteString(string section, string key, string value);
}

public sealed class MemoryDesignerIni : IDesignerIni
{
    private readonly Dictionary<(string Section, string Key), string> _values = new();
    public IReadOnlyDictionary<(string Section, string Key), string> Values =>
        new ReadOnlyDictionary<(string Section, string Key), string>(_values);

    public int ReadInteger(string section, string key, int defaultValue) =>
        int.TryParse(ReadString(section, key, defaultValue.ToString(CultureInfo.InvariantCulture)),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : defaultValue;

    public bool ReadBoolean(string section, string key, bool defaultValue)
    {
        string value = ReadString(section, key, defaultValue ? "1" : "0");
        return value.Equals("1", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("yes", StringComparison.OrdinalIgnoreCase) ? true :
               value.Equals("0", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("false", StringComparison.OrdinalIgnoreCase) ||
               value.Equals("no", StringComparison.OrdinalIgnoreCase) ? false : defaultValue;
    }

    public string ReadString(string section, string key, string defaultValue) =>
        _values.TryGetValue((section, key), out string? value) ? value : defaultValue;

    public void WriteInteger(string section, string key, int value) =>
        WriteString(section, key, value.ToString(CultureInfo.InvariantCulture));
    public void WriteBoolean(string section, string key, bool value) =>
        WriteString(section, key, value ? "1" : "0");
    public void WriteString(string section, string key, string value) =>
        _values[(section, key)] = value;
}

/// <summary>
/// Optional bridge for the original VCL Hint property. WinForms has no
/// equivalent on Control, so the host's ToolTip component or hint store can be
/// supplied here without losing the legacy "Hint" INI key.
/// </summary>
public interface IDesignerHintStore
{
    string GetHint(Control control);
    void SetHint(Control control, string value);
}

/// <summary>
/// Host integration boundary for loading the original 348-control PaintPanel,
/// rendering Delphi-specific controls, and reacting to a selected object.
/// </summary>
public interface IJSYDesignHost
{
    void PopulateDesignContent(Control paintPanel);
    void DesignSelectionChanged(Control? control);
    void DesignerChanged();
}

/// <summary>
/// Managed port of TFrmJSYDesign. It provides the object tree, property
/// inspector, selection synchronization, editable content surface, and the
/// original recursive INI document format. The Delphi DFM uses JVCL, Raize,
/// VirtualTrees, TPaintPanel, and SpinEditEx; those controls are represented by
/// WinForms equivalents and an explicit host adapter rather than guessed VCL
/// internals. The source DFM remains the authority for its detailed layout.
/// </summary>
public sealed class TFrmJSYDesign : Form
{
    private const string FormSection = "FrmJSYDlg";
    private const int FontBold = 1;
    private const int FontItalic = 2;
    private const int FontUnderline = 4;
    private const int FontStrikeOut = 8;
    private static readonly ConditionalWeakTable<Control, HintBox> Hints = new();

    private readonly IJSYDesignHost? _host;
    private readonly IDesignerHintStore? _hintStore;
    private readonly TreeView _objectTree;
    private readonly PropertyGrid _inspector;
    private readonly TabControl _pages;
    private readonly Panel _designViewport;
    private readonly SplitContainer _outerSplit;
    private bool _syncingSelection;

    public Panel PaintPanel { get; }
    public Control? SelectedDesignControl { get; private set; }
    public IReadOnlyList<Control> DesignControls => EnumerateTreeControls(PaintPanel).ToArray();

    public TFrmJSYDesign(IJSYDesignHost? host = null, IDesignerHintStore? hintStore = null)
    {
        _host = host;
        _hintStore = hintStore;
        Text = "及时雨界面设计器";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1093, 650);
        MinimumSize = new Size(760, 480);
        Font = new Font("Tahoma", 9F, FontStyle.Regular, GraphicsUnit.Point);

        _outerSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Size = ClientSize,
            Orientation = Orientation.Vertical,
            SplitterDistance = 257,
            FixedPanel = FixedPanel.Panel1,
            Panel1MinSize = 210,
            Panel2MinSize = 420
        };
        Controls.Add(_outerSplit);

        var left = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Size = new Size(_outerSplit.SplitterDistance, ClientSize.Height),
            Orientation = Orientation.Horizontal,
            SplitterDistance = 300,
            FixedPanel = FixedPanel.Panel2
        };
        _outerSplit.Panel1.Controls.Add(left);
        _objectTree = new TreeView
        {
            Dock = DockStyle.Fill,
            HideSelection = false,
            FullRowSelect = true,
            ShowLines = true,
            ShowRootLines = true
        };
        _inspector = new PropertyGrid { Dock = DockStyle.Fill, HelpVisible = true, ToolbarVisible = true };
        left.Panel1.Controls.Add(_objectTree);
        left.Panel2.Controls.Add(_inspector);

        _pages = new TabControl { Dock = DockStyle.Fill };
        _outerSplit.Panel2.Controls.Add(_pages);
        AddSettingsPage("基础", "Base");
        AddSettingsPage("保护", "Protect");
        AddSettingsPage("战斗", "Fight");
        AddSettingsPage("物品", "Item");
        AddSettingsPage("人物", "Actor");
        AddSettingsPage("挂机", "AFK");
        AddSettingsPage("魔法", "Magic");

        _designViewport = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = SystemColors.ControlDark,
            Padding = new Padding(10)
        };
        var content = new Panel
        {
            Name = "PaintPanel",
            Text = "及时雨界面",
            Location = new Point(10, 10),
            Size = new Size(381, 376),
            Padding = new Padding(8, 30, 8, 8),
            BackColor = SystemColors.Control,
            BorderStyle = BorderStyle.FixedSingle,
            AutoScroll = true
        };
        PaintPanel = content;
        _designViewport.Controls.Add(content);
        _pages.TabPages[0].Controls.Add(_designViewport);

        BuildBaseOptions(_pages.TabPages[0]);
        BuildSettingsOptions();
        _host?.PopulateDesignContent(PaintPanel);
        BuildObjectTree();
        WireEvents();
    }

    private void AddSettingsPage(string caption, string name)
    {
        var page = new TabPage(caption) { Name = "ts" + name, Padding = new Padding(8) };
        _pages.TabPages.Add(page);
    }

    private void BuildBaseOptions(Control owner)
    {
        var options = new FlowLayoutPanel
        {
            Name = "SettingsBase",
            Dock = DockStyle.Bottom,
            Height = 152,
            AutoScroll = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = new Padding(4)
        };
        string[] names =
        {
            "chkBGMusic", "chkRepeatBGMusic", "chkShowGreenHint", "chkAutoOrderItem",
            "chkOnlyShowCharName", "chkShowHPLabel", "chkShowNumberLable", "chkShowJobAndLevel",
            "chkNotNeedShift", "chkShowUserName", "chkShowMoveLable", "chkShowMapDesc",
            "chkShowHighlightHPLabel", "chkShowNpcHPLabel", "chkShowRadarPlayer",
            "chkShowRadarNpc", "chkShowRadarAttackNpc", "chkShowRadarActor", "chkExpFilter",
            "chkShowMonName", "chkSpeedSlow", "chkHideHumEffect", "chkHideWeaponEffect",
            "chkShowNPCName", "chkShowNGLabel", "chkShiftSwitch", "chkHideTitle",
            "chkDisableChartMemoSize", "chkContinueButchItem", "chkDisableDeal",
            "chkShowUpdateStatus", "chkSimpleShowActor", "chkSimpleShowHumanDress",
            "chkShowHPUnit", "chkHideGhost"
        };
        foreach (string name in names)
        {
            var check = new CheckBox
            {
                Name = name,
                Text = name.StartsWith("chkHide", StringComparison.Ordinal) ? name[7..] : name[3..],
                AutoSize = true,
                Margin = new Padding(5)
            };
            options.Controls.Add(check);
        }
        owner.Controls.Add(options);
    }

    private void BuildSettingsOptions()
    {
        AddChecks(_pages.TabPages[1], "Protect", new[]
        {
            "CheckBoxRenewSpecialIsAuto", "CheckBoxRenewBookIsAuto1", "CheckBoxRenewBookIsAuto2",
            "CheckBoxRenewMPIsAuto", "CheckBoxRenewHPIsAuto1", "CheckBoxRenewHPIsAuto2",
            "CheckBoxRenewLogOut", "chkPercentProtect", "CheckBoxRenewHeroSpecialIsAuto",
            "CheckBoxRenewHeroMPIsAuto", "CheckBoxRenewHeroHPIsAuto1", "CheckBoxRenewHeroHPIsAuto2",
            "CheckBoxRenewHeroLogOutIsAuto", "chkHeroPercentProtect"
        });
        AddChecks(_pages.TabPages[2], "Fight", new[]
        {
            "chkNearHint", "chkAutoLock", "chkColorShow", "CheckBoxAutoUseMagic", "chkAutoSysMsg",
            "chkMagicLock", "chkDisableSelfStruck", "chkBlacklistHit", "chkFriendHit", "chkAutoDownHorse"
        });
        AddChecks(_pages.TabPages[3], "Item", new[] { "chkCheckDura" });
        AddChecks(_pages.TabPages[4], "Actor", new[] { "chkShowHum", "chkShowMon", "chkShowNpc" });
        AddChecks(_pages.TabPages[5], "AFK", new[]
        {
            "chkNoRedPoison", "chkNoBluePoison", "chkNoDuFu", "chkPlayAttack", "chkNotRushMon"
        });
        AddChecks(_pages.TabPages[6], "Magic", new[] { "chkAutoUseMagic" });
    }

    private static void AddChecks(Control page, string groupName, IEnumerable<string> names)
    {
        var group = new GroupBox
        {
            Name = "grp" + groupName,
            Text = groupName,
            Dock = DockStyle.Top,
            Height = 150,
            Padding = new Padding(10)
        };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = true
        };
        foreach (string name in names)
            flow.Controls.Add(new CheckBox { Name = name, Text = name, AutoSize = true, Margin = new Padding(5) });
        group.Controls.Add(flow);
        page.Controls.Add(group);
    }

    private void WireEvents()
    {
        _objectTree.AfterSelect += (_, e) => SelectFromTree(e.Node);
        _inspector.PropertyValueChanged += (_, _) => _host?.DesignerChanged();
        _pages.SelectedIndexChanged += (_, _) => _host?.DesignerChanged();
        PaintPanel.ControlAdded += (_, e) =>
        {
            if (e.Control is not null)
                AddObjectTreeNode(e.Control, FindNode(PaintPanel));
        };
        PaintPanel.ControlRemoved += (_, _) => BuildObjectTree();
        PaintPanel.MouseDown += (_, _) => SelectDesignControl(PaintPanel);
        WireDesignControlSelection(PaintPanel);
    }

    private void BuildObjectTree()
    {
        _objectTree.BeginUpdate();
        try
        {
            _objectTree.Nodes.Clear();
            var root = new TreeNode("及时雨界面") { Tag = PaintPanel };
            _objectTree.Nodes.Add(root);
            AddChildren(root, PaintPanel);
            root.Expand();
            foreach (TreeNode child in root.Nodes)
                child.Expand();
        }
        finally
        {
            _objectTree.EndUpdate();
        }
    }

    private void AddChildren(TreeNode parent, Control container)
    {
        if (IsLeafEditor(container))
            return;
        foreach (Control child in container.Controls)
        {
            var node = new TreeNode(GetDesignName(child)) { Tag = child };
            parent.Nodes.Add(node);
            if (child.HasChildren && !IsLeafEditor(child))
                AddChildren(node, child);
        }
    }

    private void AddObjectTreeNode(Control control, TreeNode? parent)
    {
        if (parent is null || FindNode(control) is not null)
            return;
        var node = new TreeNode(GetDesignName(control)) { Tag = control };
        parent.Nodes.Add(node);
        if (control.HasChildren && !IsLeafEditor(control))
            AddChildren(node, control);
    }

    private static bool IsLeafEditor(Control control) =>
        control is NumericUpDown || control is TrackBar;

    private static string GetDesignName(Control control)
    {
        string caption = control switch
        {
            TabPage page => page.Text,
            Label label => label.Text,
            CheckBox check => check.Text,
            GroupBox group => group.Text,
            Button button => button.Text,
            _ => string.Empty
        };
        string result = caption.Trim();
        return result.Length == 0 ? control.Name : result;
    }

    private void SelectFromTree(TreeNode? node)
    {
        if (_syncingSelection || node?.Tag is not Control control || control.IsDisposed)
            return;
        _syncingSelection = true;
        try
        {
            ActivateContainingPage(control);
            SelectDesignControl(control, scroll: true);
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void ActivateContainingPage(Control control)
    {
        for (Control? current = control; current is not null; current = current.Parent)
        {
            if (current is TabPage page && page.Parent is TabControl tabs)
            {
                tabs.SelectedTab = page;
                break;
            }
        }
    }

    public void SelectDesignControl(Control? control, bool scroll = false)
    {
        SelectedDesignControl = control;
        _inspector.SelectedObject = control;
        _host?.DesignSelectionChanged(control);
        if (control is null)
            return;
        TreeNode? node = FindNode(control);
        if (node is not null)
        {
            _syncingSelection = true;
            try
            {
                _objectTree.SelectedNode = node;
                node.EnsureVisible();
                foreach (TreeNode child in node.Nodes)
                    child.Expand();
            }
            finally
            {
                _syncingSelection = false;
            }
        }
        if (scroll)
            _designViewport.ScrollControlIntoView(control);
    }

    private TreeNode? FindNode(Control control)
    {
        foreach (TreeNode root in _objectTree.Nodes)
            if (FindNode(root, control) is TreeNode found)
                return found;
        return null;
    }

    private static TreeNode? FindNode(TreeNode node, Control control)
    {
        if (ReferenceEquals(node.Tag, control))
            return node;
        foreach (TreeNode child in node.Nodes)
            if (FindNode(child, control) is TreeNode found)
                return found;
        return null;
    }

    /// <summary>Equivalent to the original FormCreate object-tree population.</summary>
    public void RefreshDesignTree() => BuildObjectTree();

    /// <summary>
    /// Loads the historical FastIniStream document. Keys and recursive control
    /// behavior match the Delphi implementation: FrmJSYDlg/CW/CH/C and per-control
    /// L/T/W/H/V/C/Hint/F.* sections.
    /// </summary>
    public void LoadFromIniStream(IDesignerIni ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        int innerWidth = Math.Max(0, PaintPanel.Width - PaintPanel.Padding.Horizontal);
        int innerHeight = Math.Max(0, PaintPanel.Height - PaintPanel.Padding.Vertical);
        int width = ini.ReadInteger(FormSection, "CW", innerWidth);
        int height = ini.ReadInteger(FormSection, "CH", innerHeight);
        PaintPanel.Width = PaintPanel.Padding.Horizontal + width;
        PaintPanel.Height = PaintPanel.Padding.Vertical + height;
        PaintPanel.Text = ini.ReadString(FormSection, "C", PaintPanel.Text);
        LoadFont(ini, FormSection, PaintPanel);
        LoadChildren(PaintPanel, ini);
        _host?.DesignerChanged();
        BuildObjectTree();
    }

    /// <summary>Writes the historical FastIniStream document.</summary>
    public void SaveToIniStream(IDesignerIni ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        ini.WriteInteger(FormSection, "CW", PaintPanel.Width - PaintPanel.Padding.Horizontal);
        ini.WriteInteger(FormSection, "CH", PaintPanel.Height - PaintPanel.Padding.Vertical);
        ini.WriteString(FormSection, "C", PaintPanel.Text);
        SaveFont(ini, FormSection, PaintPanel);
        SaveChildren(PaintPanel, ini);
    }

    private void LoadChildren(Control container, IDesignerIni ini)
    {
        if (IsLeafEditor(container))
            return;
        foreach (Control child in container.Controls)
        {
            string section = child.Name;
            child.Left = ini.ReadInteger(section, "L", child.Left);
            child.Top = ini.ReadInteger(section, "T", child.Top);
            child.Width = ini.ReadInteger(section, "W", child.Width);
            child.Height = ini.ReadInteger(section, "H", child.Height);
            child.Visible = ini.ReadBoolean(section, "V", child.Visible);

            if (SupportsCaption(child) && child.Text.Length > 0)
                child.Text = ini.ReadString(section, "C", child.Text);
            string hint = GetHint(child);
            if (hint.Length > 0)
                SetHint(child, ini.ReadString(section, "Hint", hint));
            LoadFont(ini, section, child);
            if (child.HasChildren)
                LoadChildren(child, ini);
        }
    }

    private void SaveChildren(Control container, IDesignerIni ini)
    {
        if (IsLeafEditor(container))
            return;
        foreach (Control child in container.Controls)
        {
            string section = child.Name;
            ini.WriteInteger(section, "L", child.Left);
            ini.WriteInteger(section, "T", child.Top);
            ini.WriteInteger(section, "W", child.Width);
            ini.WriteInteger(section, "H", child.Height);
            if (child is not TabPage)
                ini.WriteBoolean(section, "V", child.Visible);
            string hint = GetHint(child);
            if (hint.Length > 0)
                ini.WriteString(section, "Hint", hint);

            if (WritesCaption(child))
                ini.WriteString(section, "C", child.Text);
            if (WritesFont(child) && !HasParentFont(child))
                SaveFont(ini, section, child);
            if (child.HasChildren)
                SaveChildren(child, ini);
        }
    }

    private static bool SupportsCaption(Control control) =>
        control is TabPage or Label or CheckBox or GroupBox or Button;

    private static bool WritesCaption(Control control) => SupportsCaption(control);

    private static bool WritesFont(Control control) =>
        control is TabPage or Label or CheckBox or GroupBox or TextBoxBase or ComboBox or
            ListBox or Button or NumericUpDown or ListView;

    private static bool HasParentFont(Control control) =>
        control.Parent is not null && control.Font.Equals(control.Parent.Font);

    private string GetHint(Control control) =>
        _hintStore?.GetHint(control) ?? (Hints.TryGetValue(control, out HintBox? box) ? box.Value : string.Empty);

    private void SetHint(Control control, string value)
    {
        if (_hintStore is not null)
        {
            _hintStore.SetHint(control, value);
            return;
        }
        Hints.GetOrCreateValue(control).Value = value;
    }

    public static void SetManagedHint(Control control, string value) =>
        Hints.GetOrCreateValue(control).Value = value;

    private static void LoadFont(IDesignerIni ini, string section, Control control)
    {
        Font current = control.Font;
        string name = ini.ReadString(section, "F.Name", current.Name);
        int size = ini.ReadInteger(section, "F.Size", (int)Math.Round(current.Size, MidpointRounding.AwayFromZero));
        int delphiColor = ini.ReadInteger(section, "F.Color", ToDelphiColor(control.ForeColor));
        int mask = ini.ReadInteger(section, "F.Style", 0);
        FontStyle style = FontStyle.Regular;
        if ((mask & FontBold) != 0) style |= FontStyle.Bold;
        if ((mask & FontItalic) != 0) style |= FontStyle.Italic;
        if ((mask & FontUnderline) != 0) style |= FontStyle.Underline;
        if ((mask & FontStrikeOut) != 0) style |= FontStyle.Strikeout;
        try
        {
            control.Font = new Font(name, Math.Max(1, size), style, GraphicsUnit.Point);
            control.ForeColor = FromDelphiColor(delphiColor);
        }
        catch (ArgumentException)
        {
            // A saved font may not exist on the current Windows image; retain the
            // control's usable font instead of preventing the designer from opening.
        }
    }

    private static void SaveFont(IDesignerIni ini, string section, Control control)
    {
        Font font = control.Font;
        ini.WriteString(section, "F.Name", font.Name);
        ini.WriteInteger(section, "F.Size", (int)Math.Round(font.Size, MidpointRounding.AwayFromZero));
        ini.WriteInteger(section, "F.Color", ToDelphiColor(control.ForeColor));
        int mask = 0;
        if ((font.Style & FontStyle.Bold) != 0) mask |= FontBold;
        if ((font.Style & FontStyle.Italic) != 0) mask |= FontItalic;
        if ((font.Style & FontStyle.Underline) != 0) mask |= FontUnderline;
        if ((font.Style & FontStyle.Strikeout) != 0) mask |= FontStrikeOut;
        ini.WriteInteger(section, "F.Style", mask);
    }

    private static int ToDelphiColor(Color color)
    {
        // VCL TColor stores system colors as $FF000000 | GetSysColor index.
        // Keep that tag when a loaded Windows system color is saved again;
        // writing its current RGB value would lose the Delphi color identity.
        if (color.IsSystemColor && TryGetSystemColorIndex(color.ToKnownColor(), out int systemIndex))
            return unchecked((int)(0xff00_0000u | (uint)systemIndex));

        return color.R | (color.G << 8) | (color.B << 16);
    }

    private static Color FromDelphiColor(int color)
    {
        uint encoded = unchecked((uint)color);
        if ((encoded & 0xff00_0000u) == 0xff00_0000u && (encoded & 0x00ff_ff00u) == 0 &&
            TryGetSystemColor((int)(encoded & 0xff), out Color systemColor))
            return systemColor;

        return Color.FromArgb(255, color & 0xff, (color >> 8) & 0xff, (color >> 16) & 0xff);
    }

    private static bool TryGetSystemColor(int index, out Color color)
    {
        color = index switch
        {
            0 => SystemColors.ScrollBar,
            1 => SystemColors.Desktop,
            2 => SystemColors.ActiveCaption,
            3 => SystemColors.InactiveCaption,
            4 => SystemColors.Menu,
            5 => SystemColors.Window,
            6 => SystemColors.WindowFrame,
            7 => SystemColors.MenuText,
            8 => SystemColors.WindowText,
            9 => SystemColors.ActiveCaptionText,
            10 => SystemColors.ActiveBorder,
            11 => SystemColors.InactiveBorder,
            12 => SystemColors.AppWorkspace,
            13 => SystemColors.Highlight,
            14 => SystemColors.HighlightText,
            15 => SystemColors.Control,
            16 => SystemColors.ControlDark,
            17 => SystemColors.GrayText,
            18 => SystemColors.ControlText,
            19 => SystemColors.InactiveCaptionText,
            20 => SystemColors.ControlLightLight,
            21 => SystemColors.ControlDarkDark,
            22 => SystemColors.ControlLight,
            23 => SystemColors.InfoText,
            24 => SystemColors.Info,
            26 => SystemColors.HotTrack,
            _ => Color.Empty
        };
        return !color.IsEmpty;
    }

    private static bool TryGetSystemColorIndex(KnownColor knownColor, out int index)
    {
        index = knownColor switch
        {
            KnownColor.ScrollBar => 0,
            KnownColor.Desktop => 1,
            KnownColor.ActiveCaption => 2,
            KnownColor.InactiveCaption => 3,
            KnownColor.Menu => 4,
            KnownColor.Window => 5,
            KnownColor.WindowFrame => 6,
            KnownColor.MenuText => 7,
            KnownColor.WindowText => 8,
            KnownColor.ActiveCaptionText => 9,
            KnownColor.ActiveBorder => 10,
            KnownColor.InactiveBorder => 11,
            KnownColor.AppWorkspace => 12,
            KnownColor.Highlight => 13,
            KnownColor.HighlightText => 14,
            KnownColor.Control => 15,
            KnownColor.ControlDark => 16,
            KnownColor.GrayText => 17,
            KnownColor.ControlText => 18,
            KnownColor.InactiveCaptionText => 19,
            KnownColor.ControlLightLight => 20,
            KnownColor.ControlDarkDark => 21,
            KnownColor.ControlLight => 22,
            KnownColor.InfoText => 23,
            KnownColor.Info => 24,
            KnownColor.HotTrack => 26,
            _ => -1
        };
        return index >= 0;
    }

    private static IEnumerable<Control> EnumerateTreeControls(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
            foreach (Control descendant in EnumerateTreeControls(child))
                yield return descendant;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _host?.DesignSelectionChanged(null);
        base.OnFormClosed(e);
    }

    private sealed class HintBox { public string Value = string.Empty; }

    private void WireDesignControlSelection(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            child.MouseDown += (_, _) =>
            {
                if (!child.IsDisposed)
                    SelectDesignControl(child);
            };
            if (child.HasChildren)
                WireDesignControlSelection(child);
        }
    }
}
