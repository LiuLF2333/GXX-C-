using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;

#pragma warning disable WFO1000 // The form is constructed by the Delphi host adapter.
namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Host boundary for the custom-magic editor's engine globals and persistence hooks.</summary>
public interface ICustomMagicEditorHost
{
    IReadOnlyList<CustomMagicConfig> GetCustomMagicConfigsSnapshot();
    bool SendCustomMagicConfig { get; set; }
    void PersistSendCustomMagicConfig(bool value);
    string LastClientConfigFileName { get; }
    void RestoreApplicationDirectory();
    void PersistClientConfigFileName(string fileName);
    IClientCustomMagicConfigCodec ClientConfigCodec { get; }
    LegacyBufferCrc ClientConfigCrc { get; }
    void RebuildCustomMagicListText();
    void ResetMagicCooldownList();
    void SendServerConfig();
}

/// <summary>
/// Behavior slice of M2Engine/Forms/uFrmCustomMagic.pas. It supplies a searchable-by-section
/// editor for the existing INI-backed configs, dirty tracking, source-compatible save side effects,
/// and client-config export. The original unit's hundreds of specialized controls and virtual-tree
/// editors remain to be integrated.
/// </summary>
public sealed class CustomMagicEditorSession
{
    private readonly ICustomMagicEditorHost _host;
    private readonly IReadOnlyList<CustomMagicConfig> _configs;

    public CustomMagicEditorSession(ICustomMagicEditorHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _configs = host.GetCustomMagicConfigsSnapshot().ToArray();
    }

    public IReadOnlyList<CustomMagicConfig> Configs => _configs;
    public CustomMagicConfig? CurrentConfig { get; private set; }
    public string? CurrentSection { get; private set; }
    public bool HasChanges { get; private set; }

    public void SelectConfig(CustomMagicConfig? config)
    {
        if (config is not null && !_configs.Contains(config))
            throw new ArgumentException("The config is not in this editor snapshot.", nameof(config));
        CurrentConfig = config;
        CurrentSection = null;
    }

    public IReadOnlyList<string> GetSections()
    {
        if (CurrentConfig is null) return Array.Empty<string>();
        return CurrentConfig.Ini.Sections.ToArray();
    }

    public void SelectSection(string section)
    {
        ArgumentNullException.ThrowIfNull(section);
        if (CurrentConfig is null || !CurrentConfig.Ini.Sections.Contains(section, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentOutOfRangeException(nameof(section));
        CurrentSection = section;
    }

    public IReadOnlyList<KeyValuePair<string, string>> GetEntries()
    {
        if (CurrentConfig is null || CurrentSection is null) return Array.Empty<KeyValuePair<string, string>>();
        return CurrentConfig.Ini.Entries(CurrentSection).ToArray();
    }

    /// <summary>Applies an edited INI value, preserving the field's boolean/integer/string kind.</summary>
    public void SetValue(string key, string value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        if (CurrentConfig is null || CurrentSection is null)
            throw new InvalidOperationException("Select a magic and section before editing.");

        MagicIniDocument ini = CurrentConfig.Ini;
        if (!ini.Contains(CurrentSection, key)) throw new ArgumentOutOfRangeException(nameof(key));
        string previous = ini.GetString(CurrentSection, key);
        if (bool.TryParse(previous, out _) || previous is "0" or "1" && IsKnownBooleanKey(key))
        {
            if (!bool.TryParse(value, out bool flag) && !(value is "0" or "1"))
                throw new FormatException($"'{value}' is not a Delphi boolean value.");
            ini.SetBoolean(CurrentSection, key, bool.TryParse(value, out flag) ? flag : value == "1");
        }
        else if (int.TryParse(previous, out _))
        {
            if (!int.TryParse(value, out int number)) throw new FormatException($"'{value}' is not a 32-bit integer.");
            ini.SetInteger(CurrentSection, key, number);
        }
        else
        {
            ini.SetString(CurrentSection, key, value);
        }

        CurrentConfig.SetChanged();
        HasChanges = true;
    }

    /// <summary>Matches btnSaveClick: save dirty INIs, rebuild text/cooldowns, clear form dirty state, then notify server.</summary>
    public int Save()
    {
        int saved = 0;
        foreach (CustomMagicConfig config in _configs)
        {
            if (!config.IsChanged) continue;
            config.SaveToIniFile();
            saved++;
        }
        _host.RebuildCustomMagicListText();
        _host.ResetMagicCooldownList();
        HasChanges = false;
        _host.SendServerConfig();
        return saved;
    }

    public void SetSendCustomMagicConfig(bool value)
    {
        _host.SendCustomMagicConfig = value;
        _host.PersistSendCustomMagicConfig(value);
    }

    public void ExportClientConfigs(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        _host.PersistClientConfigFileName(fileName);
        CustomMagicClientConfigWriter.SaveCustomMagicClientConfigs(
            _configs, fileName, _host.ClientConfigCodec, _host.ClientConfigCrc);
    }

    private static bool IsKnownBooleanKey(string key)
    {
        string[] explicitBooleanKeys =
        [
            "MagicLock", "MagicLockSelf", "SwitchModeNoClose", "MagicActionContinue", "MagicAutoOpen", "NotRaiseHand",
            "Fly_FireGunMode", "NoChangeDir", "DisableInSafeZone", "NeedItemUseBagItem", "AttackTeleportAttack",
            "AttackTeleportAfterDamage", "AttackTeleportRunHum", "AttackTeleportRunMon", "AttackTeleportRunNpc",
            "AttackTeleportRunGuard", "AttackTeleportRunObstacle", "AttackTeleportWarDisHumRun",
            "AttackTeleportCannotRunItem", "AttackTeleportRush", "HighLevel4", "AttackTargetStatus",
            "ProtectAddHPSlow", "ProtectTargetStatus", "Self_SyncHumAction", "Self_PlayDelayAction",
            "Self_PlayFailNoDraw", "FastMove_NoHitAction", "Target_KeepPlay"
        ];

        if (explicitBooleanKeys.Contains(key, StringComparer.OrdinalIgnoreCase) ||
            CustomMagicMetadata.BreakDefenseIniNames.Contains(key, StringComparer.OrdinalIgnoreCase))
            return true;

        const string protectAddPrefix = "ProtectAdd";
        if (key.StartsWith(protectAddPrefix, StringComparison.OrdinalIgnoreCase) &&
            CustomMagicMetadata.MagicProtectAddAttributesIniNames.Contains(
                key[protectAddPrefix.Length..], StringComparer.OrdinalIgnoreCase))
            return true;

        foreach (string prefix in new[] { "AttackSub_E_", "ProtectAdd_E_" })
        {
            if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                CustomMagicMetadata.ItemElementsIniNames.Contains(key[prefix.Length..], StringComparer.OrdinalIgnoreCase))
                return true;
        }

        const string checkedPrefix = "Checked";
        if (key.StartsWith(checkedPrefix, StringComparison.OrdinalIgnoreCase) &&
            key.Length > checkedPrefix.Length &&
            key.AsSpan(checkedPrefix.Length).IndexOfAnyExceptInRange('0', '9') < 0)
            return true;

        return key.StartsWith("Is", StringComparison.OrdinalIgnoreCase) ||
            key.StartsWith("Enable", StringComparison.OrdinalIgnoreCase) ||
            key.EndsWith("Unit", StringComparison.OrdinalIgnoreCase) ||
            key.EndsWith("ShowHint", StringComparison.OrdinalIgnoreCase) ||
            key.EndsWith("CalcDir", StringComparison.OrdinalIgnoreCase) ||
            key.EndsWith("LockDraw", StringComparison.OrdinalIgnoreCase) ||
            key.EndsWith("MultiPlay", StringComparison.OrdinalIgnoreCase) ||
            key.EndsWith("Continue", StringComparison.OrdinalIgnoreCase) ||
            key.EndsWith("NoClose", StringComparison.OrdinalIgnoreCase) ||
            key.EndsWith("NoDraw", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Compact WinForms shell for the migrated editor slice.</summary>
public sealed class CustomMagicEditorForm : Form
{
    private readonly ICustomMagicEditorHost _host;
    private readonly CustomMagicEditorSession _session;
    private readonly ListBox _magics = new() { Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed };
    private readonly ComboBox _sections = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly DataGridView _values = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoGenerateColumns = false };
    private readonly CheckBox _send = new() { AutoSize = true, Text = "发送自定义技能配置到客户端" };
    private readonly Button _save = new() { Text = "保存", Enabled = false, AutoSize = true };

    public CustomMagicEditorForm(ICustomMagicEditorHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _session = new CustomMagicEditorSession(host);
        Text = "自定义技能配置";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(700, 420);
        Size = new Size(900, 600);

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 245 };
        split.Panel1.Controls.Add(_magics);
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.Controls.Add(_sections, 0, 0);
        _values.Columns.Add(new DataGridViewTextBoxColumn { Name = "Key", HeaderText = "配置项", ReadOnly = true, Width = 240, SortMode = DataGridViewColumnSortMode.NotSortable });
        _values.Columns.Add(new DataGridViewTextBoxColumn { Name = "Value", HeaderText = "值", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable });
        right.Controls.Add(_values, 0, 1);
        split.Panel2.Controls.Add(right);
        Controls.Add(split);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(4) };
        var export = new Button { Text = "生成登录器集成文件", AutoSize = true };
        bottom.Controls.Add(export);
        bottom.Controls.Add(_save);
        bottom.Controls.Add(_send);
        Controls.Add(bottom);

        _send.Checked = host.SendCustomMagicConfig;
        _magics.Items.AddRange(_session.Configs.Cast<object>().ToArray());
        _magics.DrawItem += DrawMagic;
        _magics.SelectedIndexChanged += MagicSelected;
        _sections.SelectedIndexChanged += SectionSelected;
        _values.CellValidating += ValidateCell;
        _values.CellValidated += ApplyCell;
        _values.DataError += (_, e) => { e.ThrowException = false; };
        _send.CheckedChanged += (_, _) => _session.SetSendCustomMagicConfig(_send.Checked);
        _save.Click += (_, _) => { _values.EndEdit(); _session.Save(); _save.Enabled = false; _magics.Invalidate(); };
        export.Click += Export;
    }

    public CustomMagicEditorSession Session => _session;

    private void MagicSelected(object? sender, EventArgs e)
    {
        var config = _magics.SelectedItem as CustomMagicConfig;
        _session.SelectConfig(config);
        _sections.Items.Clear();
        if (config is null) { _values.Rows.Clear(); return; }
        _sections.Items.AddRange(_session.GetSections().Cast<object>().ToArray());
        if (_sections.Items.Count > 0) _sections.SelectedIndex = 0;
    }

    private void SectionSelected(object? sender, EventArgs e)
    {
        if (_sections.SelectedItem is not string section) return;
        _session.SelectSection(section);
        _values.Rows.Clear();
        foreach (var entry in _session.GetEntries()) _values.Rows.Add(entry.Key, entry.Value);
    }

    private void ValidateCell(object? sender, DataGridViewCellValidatingEventArgs e)
    {
        if (e.ColumnIndex != _values.Columns["Value"]!.Index || _session.CurrentConfig is null || _session.CurrentSection is null) return;
        string key = Convert.ToString(_values.Rows[e.RowIndex].Cells["Key"].Value) ?? string.Empty;
        try { _session.SetValue(key, Convert.ToString(e.FormattedValue) ?? string.Empty); }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException or InvalidOperationException)
        {
            e.Cancel = true;
            _values.Rows[e.RowIndex].ErrorText = ex.Message;
        }
    }

    private void ApplyCell(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.ColumnIndex == _values.Columns["Value"]!.Index)
        {
            _values.Rows[e.RowIndex].ErrorText = string.Empty;
            _save.Enabled = _session.HasChanges;
            _magics.Invalidate();
        }
    }

    private void DrawMagic(object? sender, DrawItemEventArgs e)
    {
        e.DrawBackground();
        if ((uint)e.Index < (uint)_magics.Items.Count && _magics.Items[e.Index] is CustomMagicConfig config)
        {
            Color color = config.IsChanged ? Color.Red : e.ForeColor;
            TextRenderer.DrawText(e.Graphics, config.MagicName, e.Font, e.Bounds, color, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }
        e.DrawFocusRectangle();
    }

    private void Export(object? sender, EventArgs e)
    {
        using var dialog = new SaveFileDialog { Filter = "技能配置文件(*.dat)|*.dat", Title = "生成登录器配置文件", FileName = _host.LastClientConfigFileName };
        try
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string fileName = Path.ChangeExtension(dialog.FileName, ".dat");
            _session.ExportClientConfigs(fileName);
            MessageBox.Show(this, "已经生成自定义技能登录器配置文件", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally
        {
            // The Delphi dialog can change the process working directory.
            _host.RestoreApplicationDirectory();
        }
    }
}
