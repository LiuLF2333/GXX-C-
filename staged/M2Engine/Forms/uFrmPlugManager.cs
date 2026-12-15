using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>The plugin fields shown by uFrmPlugManager.</summary>
public interface IPlugManagerPlugin
{
    string Description { get; }
    bool IsSystemDefined { get; }
    string GetRegisteredMenus();
    void Dispose();
}

/// <summary>A configured plugin slot. A null Plugin means it is configured but unloaded.</summary>
public sealed class PlugManagerEntry
{
    public PlugManagerEntry(int id, string name, IPlugManagerPlugin? plugin)
    {
        Id = id;
        Name = name ?? string.Empty;
        Plugin = plugin;
    }

    public int Id { get; }
    public string Name { get; }
    public IPlugManagerPlugin? Plugin { get; set; }
}

/// <summary>Adapter for the Delphi global g_PluginManager and configured PlugList.</summary>
public interface IPlugManagerHost
{
    IReadOnlyList<PlugManagerEntry> GetConfiguredPlugins();
    IPlugManagerPlugin? LoadPlugin(int configuredIndex);
    void SetConfiguredPlugin(int configuredIndex, IPlugManagerPlugin? plugin);
    void Remove(IPlugManagerPlugin plugin);
    string GetHookConditionCommandList(IPlugManagerPlugin plugin);
    string GetHookActionCommandList(IPlugManagerPlugin plugin);
}

/// <summary>
/// WinForms port of uFrmPlugManager.pas. The plugin registry and native/plugin lifetime remain
/// owned by the host, while this form preserves the source selection, load, unload and detail rules.
/// </summary>
public sealed class TFrmPlugManager : Form
{
    private readonly IPlugManagerHost _host;
    private readonly List<PlugManagerEntry> _entries;
    private readonly ListView _list = new()
    {
        Left = 9, Top = 19, Width = 216, Height = 391,
        View = View.Details, FullRowSelect = true, GridLines = true,
        HideSelection = false, MultiSelect = false,
        HeaderStyle = ColumnHeaderStyle.Clickable,
        TabIndex = 0
    };
    private readonly TextBox _info = new()
    {
        Left = 9, Top = 19, Width = 435, Height = 420,
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
        WordWrap = false, TabIndex = 0
    };
    private readonly Button _load = new() { Left = 9, Top = 417, Width = 99, Height = 25, Text = "加载插件", Enabled = false, TabIndex = 1 };
    private readonly Button _unload = new() { Left = 126, Top = 417, Width = 99, Height = 25, Text = "卸载插件", Enabled = false, TabIndex = 2 };
    private readonly ContextMenuStrip _popup = new();
    private readonly ToolStripMenuItem _popupLoad = new("加载插件");
    private readonly ToolStripMenuItem _popupUnload = new("卸载插件");
    private int _focusedIndex = -1;

    public TFrmPlugManager(IPlugManagerHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _entries = host.GetConfiguredPlugins().ToList();
        InitializeSourceLayout();
        PopulateList();
        _list.SelectedIndexChanged += (_, _) => OnSelectionChanged();
        _load.Click += (_, _) => LoadSelectedPlugin();
        _unload.Click += (_, _) => UnloadSelectedPlugin();
        _popup.Opening += (_, _) => UpdatePopupState();
        _popupLoad.Click += (_, _) => LoadSelectedPlugin();
        _popupUnload.Click += (_, _) => UnloadSelectedPlugin();
        _list.ContextMenuStrip = _popup;
        UpdateSelection();
    }

    public ListView PluginList => _list;
    public TextBox PluginInfo => _info;
    public Button LoadButton => _load;
    public Button UnloadButton => _unload;
    public IReadOnlyList<PlugManagerEntry> Entries => _entries;
    public int? FocusedPluginIndex => _focusedIndex < 0 ? null : _focusedIndex;

    /// <summary>Applies the source OnFocusChanged behavior for deterministic callers/tests.</summary>
    public void FocusPlugin(int? rowIndex)
    {
        foreach (ListViewItem item in _list.Items)
            item.Selected = false;
        if (rowIndex is int index && index >= 0 && index < _list.Items.Count)
        {
            _list.Items[index].Selected = true;
            _list.Items[index].Focused = true;
            _list.Items[index].EnsureVisible();
            _focusedIndex = index;
        }
        else
            _focusedIndex = -1;
        UpdateSelection();
    }

    private void OnSelectionChanged()
    {
        _focusedIndex = _list.SelectedIndices.Count == 0 ? -1 : _list.SelectedIndices[0];
        UpdateSelection();
    }

    /// <summary>Matches mniLoadPlugClick. A failed load leaves the configured slot unloaded.</summary>
    public bool LoadSelectedPlugin()
    {
        int? row = FocusedPluginIndex;
        if (row is null) return false;
        PlugManagerEntry entry = _entries[row.Value];
        if (entry.Plugin is not null) return false;

        IPlugManagerPlugin? plugin = _host.LoadPlugin(entry.Id);
        entry.Plugin = plugin;
        _host.SetConfiguredPlugin(entry.Id, plugin);
        RefreshRow(row.Value);
        if (plugin is null)
        {
            _info.Clear();
            UpdateSelection();
            return false;
        }

        UpdateSelection();
        return true;
    }

    /// <summary>Matches mniUnloadPlugClick, including Remove before freeing the plugin.</summary>
    public bool UnloadSelectedPlugin()
    {
        int? row = FocusedPluginIndex;
        if (row is null) return false;
        PlugManagerEntry entry = _entries[row.Value];
        IPlugManagerPlugin? plugin = entry.Plugin;
        if (plugin is null || plugin.IsSystemDefined) return false;

        _host.Remove(plugin);
        plugin.Dispose();
        entry.Plugin = null;
        _host.SetConfiguredPlugin(entry.Id, null);
        _load.Enabled = true;
        _unload.Enabled = false;
        RefreshRow(row.Value);
        _info.Clear();
        return true;
    }

    /// <summary>Appends plugin details using the exact section labels and order from Delphi.</summary>
    public void RefreshPluginInfo(IPlugManagerPlugin plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        var lines = new List<string> { plugin.Description };
        string menus = plugin.GetRegisteredMenus();
        if (menus.Length > 0)
        {
            lines.Add(Environment.NewLine + Environment.NewLine);
            lines.Add("--------------------------------------------------------------");
            lines.Add("注册菜单:");
            lines.Add(menus);
        }

        string conditions = _host.GetHookConditionCommandList(plugin);
        if (conditions.Length > 0)
        {
            lines.Add(Environment.NewLine + Environment.NewLine);
            lines.Add("--------------------------------------------------------------");
            lines.Add("自定义NPC检测命令:");
            lines.Add(conditions);
        }

        string actions = _host.GetHookActionCommandList(plugin);
        if (actions.Length > 0)
        {
            lines.Add(Environment.NewLine + Environment.NewLine);
            lines.Add("--------------------------------------------------------------");
            lines.Add("自定义NPC执行命令:");
            lines.Add(actions);
        }
        string details = string.Join(Environment.NewLine, lines);
        if (_info.Text.Length > 0 && !_info.Text.EndsWith(Environment.NewLine, StringComparison.Ordinal))
            _info.AppendText(Environment.NewLine);
        _info.AppendText(details + Environment.NewLine);
    }

    private void PopulateList()
    {
        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            for (int index = 0; index < _entries.Count; index++)
            {
                PlugManagerEntry entry = _entries[index];
                var item = new ListViewItem((index + 1).ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(entry.Name);
                _list.Items.Add(item);
                ApplyRowStyle(index);
            }
        }
        finally { _list.EndUpdate(); }
    }

    private void RefreshRow(int index)
    {
        if (index < 0 || index >= _list.Items.Count) return;
        ApplyRowStyle(index);
        _list.Invalidate(_list.Items[index].Bounds);
    }

    private void ApplyRowStyle(int index)
    {
        PlugManagerEntry entry = _entries[index];
        ListViewItem item = _list.Items[index];
        item.BackColor = index % 2 == 1 ? Color.FromArgb(255, 251, 240) : SystemColors.Window;
        item.ForeColor = entry.Plugin is null
            ? Color.Red
            : entry.Plugin.IsSystemDefined ? Color.Blue : SystemColors.WindowText;
    }

    private void UpdateSelection()
    {
        _info.Clear();
        int? row = FocusedPluginIndex;
        if (row is null)
        {
            _load.Enabled = false;
            _unload.Enabled = false;
            return;
        }

        IPlugManagerPlugin? plugin = _entries[row.Value].Plugin;
        _load.Enabled = plugin is null;
        _unload.Enabled = plugin is not null && !plugin.IsSystemDefined;
        if (plugin is not null) RefreshPluginInfo(plugin);
    }

    private void UpdatePopupState()
    {
        int? row = FocusedPluginIndex;
        if (row is null)
        {
            _popupLoad.Enabled = false;
            _popupUnload.Enabled = false;
            return;
        }

        IPlugManagerPlugin? plugin = _entries[row.Value].Plugin;
        _popupLoad.Enabled = plugin is null;
        _popupUnload.Enabled = plugin is not null && !plugin.IsSystemDefined;
    }

    private void InitializeSourceLayout()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(699, 449);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = "插件管理";
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        var infoGroup = new GroupBox { Left = 238, Top = 0, Width = 461, Height = 449, Text = "插件信息", TabIndex = 0 };
        var listGroup = new GroupBox { Left = 0, Top = 0, Width = 234, Height = 449, Text = "插件列表", TabIndex = 1 };
        _list.Columns.Add("编号", 40);
        _list.Columns.Add("插件名称", 172);
        _list.ContextMenuStrip = _popup;
        listGroup.Controls.Add(_list);
        listGroup.Controls.Add(_load);
        listGroup.Controls.Add(_unload);
        infoGroup.Controls.Add(_info);
        Controls.Add(infoGroup);
        Controls.Add(listGroup);
        Controls.Add(new Panel { Left = 234, Top = 0, Width = 4, Height = 449, BorderStyle = BorderStyle.None });
        ResumeLayout(false);
        PerformLayout();
    }
}
