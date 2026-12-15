using System.Collections.ObjectModel;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public enum ItemSetSaveGroup
{
    Basic,
    AddedValues,
    UnknownItems,
    NewAbilities
}

public sealed record ItemSetControlBinding(string ControlName, string ConfigField, bool IsBoolean);
public sealed record ItemSetConfigWrite(string Key, string ConfigField, bool IsBoolean);

/// <summary>
/// Host boundary for the M2Engine item settings dialog. Config field access maps to g_Config;
/// persistence and server refresh map to Config.Write* and UserEngine.SendServerConfig.
/// </summary>
public interface IItemSetHost
{
    object? ReadConfigField(string fieldName);
    void WriteConfigField(string fieldName, object value);
    void WriteSetupInteger(string key, int value);
    void WriteSetupBoolean(string key, bool value);
    void SendServerConfig();
    void ShowWarning(string message, string caption);
    void ShowModal(ItemSetController dialog);
}

/// <summary>
/// Behavior and data mapping for ItemSet.pas. The Delphi form has 269 scalar controls and
/// four independently saved groups; this controller preserves its immediate g_Config updates,
/// save-button enable semantics, INI key order, and conditional server refresh.
/// </summary>
public sealed class ItemSetController
{
    private readonly IItemSetHost _host;
    private readonly Dictionary<string, object> _controls = new(StringComparer.Ordinal);
    private readonly List<Button> _saveButtons = new();
    private bool _opened;
    private bool _serverConfigPending;
    private int _selectedNewAbilityType = -1;

    public ItemSetController(IItemSetHost host) => _host = host ?? throw new ArgumentNullException(nameof(host));

    public bool IsOpened => _opened;
    public bool IsModified { get; private set; }
    public bool BasicSaveEnabled { get; private set; }
    public bool AddedValuesSaveEnabled { get; private set; }
    public bool UnknownItemsSaveEnabled { get; private set; }
    public bool NewAbilitiesSaveEnabled { get; private set; }
    public bool ServerConfigPending => _serverConfigPending;
    public int SelectedNewAbilityType => _selectedNewAbilityType;
    public IReadOnlyDictionary<string, object> ControlValues => new ReadOnlyDictionary<string, object>(_controls);

    /// <summary>Builds a scrollable WinForms equivalent for the staged settings controller.</summary>
    public Form CreateForm()
    {
        var form = new Form
        {
            Text = "特殊属性物品设置",
            ClientSize = new System.Drawing.Size(478, 367),
            StartPosition = FormStartPosition.CenterParent
        };
        var pages = new TabControl { Dock = DockStyle.Fill };
        form.Controls.Add(pages);
        var saveBar = new Panel { Dock = DockStyle.Bottom, Height = 38 };
        form.Controls.Add(saveBar);

        foreach (var pageName in new[] { "基础选项", "增加属性", "未知物品", "新属性" })
        {
            var page = new TabPage(pageName) { AutoScroll = true };
            pages.TabPages.Add(page);
            if (pageName == "新属性")
                AddNewAbilityEditor(page);
            else
                AddScalarEditor(page, pageName);

            var group = pageName switch
            {
                "基础选项" => ItemSetSaveGroup.Basic,
                "增加属性" => ItemSetSaveGroup.AddedValues,
                "未知物品" => ItemSetSaveGroup.UnknownItems,
                _ => ItemSetSaveGroup.NewAbilities
            };
            var save = new Button { Text = "保存当前设置", Width = 112, Height = 28, Left = 350, Top = 4, Enabled = false, Tag = group };
            save.Click += (_, _) => Save(group);
            _saveButtons.Add(save);
            saveBar.Controls.Add(save);
        }
        return form;
    }

    public void Open()
    {
        _opened = false;
        ClearModified();
        _serverConfigPending = false;
        _selectedNewAbilityType = -1;
        _controls.Clear();

        foreach (var binding in ItemSetCatalog.ControlBindings)
        {
            var value = _host.ReadConfigField(binding.ConfigField);
            if (value is not null)
                _controls[binding.ControlName] = Normalize(value, binding.IsBoolean);
        }

        for (var type = 0; type < ItemSetCatalog.NewAbilityTypeCount; type++)
        {
            for (var attribute = 0; attribute < ItemSetCatalog.NewAbilityAttributeCount; attribute++)
                _ = _host.ReadConfigField($"ItemNewAbil[{type}][{attribute}]");
            _ = _host.ReadConfigField($"ItemNewAbilAddRate[{type}]");
            _ = _host.ReadConfigField($"ItemNewAbilAddValueMaxLimit[{type}]");
            _ = _host.ReadConfigField($"ItemNewAbilAddValueMaxLimit2[{type}]");
            _ = _host.ReadConfigField($"ItemNewAbilAddValueRate[{type}]");
        }

        _opened = true;
        _host.ShowModal(this);
        _opened = false;
    }

    /// <summary>Applies a scalar control change using the event-to-config binding from the Delphi handlers.</summary>
    public bool ChangeControl(string controlName, object value)
    {
        ArgumentNullException.ThrowIfNull(controlName);
        if (!_opened)
            return false;

        var binding = ItemSetCatalog.FindBinding(controlName);
        if (binding is null)
            return false;

        var normalized = Normalize(value, binding.IsBoolean);
        _controls[controlName] = normalized;
        _host.WriteConfigField(binding.ConfigField, normalized);
        if (controlName is "chkDisableRightClickFluteStone" or "seItemFluteStoneCount"
            or "seItemFluteStoneIdxCount" or "seItemFluteStoneOverlapCount" or "chkItemNewAbilAllowUse")
            _serverConfigPending = true;
        MarkModified();
        return true;
    }

    public void SelectNewAbilityType(int index)
    {
        if (index < -1 || index >= ItemSetCatalog.NewAbilityTypeCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        _selectedNewAbilityType = index;
        if (index < 0)
            return;

        for (var attribute = 0; attribute < ItemSetCatalog.NewAbilityAttributeCount; attribute++)
        {
            _controls[$"NewAbility[{attribute}]"] = Convert.ToBoolean(_host.ReadConfigField($"ItemNewAbil[{index}][{attribute}]") ?? false);
        }
        _controls["NewAbilityAddRate"] = ReadInt($"ItemNewAbilAddRate[{index}]");
        _controls["NewAbilityAddValueMaxLimit"] = ReadInt($"ItemNewAbilAddValueMaxLimit[{index}]");
        _controls["NewAbilityAddValueMaxLimit2"] = ReadInt($"ItemNewAbilAddValueMaxLimit2[{index}]");
        _controls["NewAbilityAddValueRate"] = ReadInt($"ItemNewAbilAddValueRate[{index}]");
    }

    public bool ChangeNewAbilityAttribute(int attributeIndex, bool isChecked)
    {
        if (!_opened)
            return false;
        if (!HasSelectedAbilityType())
            return false;
        if ((uint)attributeIndex >= ItemSetCatalog.NewAbilityAttributeCount)
            throw new ArgumentOutOfRangeException(nameof(attributeIndex));

        _host.WriteConfigField($"ItemNewAbil[{_selectedNewAbilityType}][{attributeIndex}]", isChecked);
        _controls[$"NewAbility[{attributeIndex}]"] = isChecked;
        MarkModified();
        return true;
    }

    public bool ChangeNewAbilityValue(string fieldSuffix, int value)
    {
        if (!_opened)
            return false;
        if (!HasSelectedAbilityType())
            return false;
        var field = fieldSuffix switch
        {
            "AddRate" => "ItemNewAbilAddRate",
            "AddValueMaxLimit" => "ItemNewAbilAddValueMaxLimit",
            "AddValueMaxLimit2" => "ItemNewAbilAddValueMaxLimit2",
            "AddValueRate" => "ItemNewAbilAddValueRate",
            _ => throw new ArgumentOutOfRangeException(nameof(fieldSuffix))
        };
        _host.WriteConfigField($"{field}[{_selectedNewAbilityType}]", value);
        _controls[$"NewAbility{fieldSuffix}"] = value;
        MarkModified();
        return true;
    }

    public void Save(ItemSetSaveGroup group)
    {
        var writes = group switch
        {
            ItemSetSaveGroup.Basic => ItemSetCatalog.BasicWrites,
            ItemSetSaveGroup.AddedValues => ItemSetCatalog.AddedValueWrites,
            ItemSetSaveGroup.UnknownItems => ItemSetCatalog.UnknownItemWrites,
            ItemSetSaveGroup.NewAbilities => ItemSetCatalog.NewAbilityWrites,
            _ => throw new ArgumentOutOfRangeException(nameof(group))
        };

        foreach (var write in writes)
        {
            var value = _host.ReadConfigField(write.ConfigField);
            if (write.IsBoolean)
                _host.WriteSetupBoolean(write.Key, Convert.ToBoolean(value ?? false));
            else
                _host.WriteSetupInteger(write.Key, Convert.ToInt32(value ?? 0));
        }

        if (group == ItemSetSaveGroup.NewAbilities)
        {
            for (var type = 0; type < ItemSetCatalog.NewAbilityTypeCount; type++)
            {
                for (var attribute = 0; attribute < ItemSetCatalog.NewAbilityAttributeCount; attribute++)
                {
                    var enabled = Convert.ToBoolean(_host.ReadConfigField($"ItemNewAbil[{type}][{attribute}]") ?? false);
                    _host.WriteSetupBoolean($"ItemNewAbil{type}-{attribute}", enabled);
                }
                WriteArrayInteger("ItemNewAbilAddRate", type);
                WriteArrayInteger("ItemNewAbilAddValueMaxLimit", type);
                WriteArrayInteger("ItemNewAbilAddValueMaxLimit2", type);
                WriteArrayInteger("ItemNewAbilAddValueRate", type);
            }
        }

        if (_serverConfigPending && group is ItemSetSaveGroup.Basic or ItemSetSaveGroup.NewAbilities)
        {
            _host.SendServerConfig();
            _serverConfigPending = false;
        }
        ClearModified();
    }

    public void ChangeNewAbilityAttributeEnablement(bool randomOneChecked, IList<bool> enabled)
    {
        ArgumentNullException.ThrowIfNull(enabled);
        if (enabled.Count != ItemSetCatalog.NewAbilityAttributeCount)
            throw new ArgumentException("Expected 26 new-ability attributes.", nameof(enabled));
        for (var index = 0; index < enabled.Count - 1; index++)
            enabled[index] = !randomOneChecked;
    }

    private bool HasSelectedAbilityType()
    {
        if (_selectedNewAbilityType >= 0)
            return true;
        _host.ShowWarning("请选择一个装备类型！", "提示信息");
        return false;
    }

    private void AddScalarEditor(TabPage page, string pageName)
    {
        var bindings = ItemSetCatalog.ControlBindings.Where(binding => PageFor(binding.ControlName) == pageName).ToArray();
        var y = 12;
        foreach (var binding in bindings)
        {
            var label = new Label { AutoSize = true, Left = 12, Top = y + 4, Text = binding.ControlName };
            page.Controls.Add(label);
            if (binding.IsBoolean)
            {
                var check = new CheckBox { Left = 240, Top = y, Width = 210, Text = "启用", Checked = Convert.ToBoolean(_controls.GetValueOrDefault(binding.ControlName) ?? false), Name = binding.ControlName };
                check.CheckedChanged += (_, _) => ChangeControl(binding.ControlName, check.Checked);
                page.Controls.Add(check);
            }
            else
            {
                var spin = new NumericUpDown { Left = 240, Top = y, Width = 210, Minimum = int.MinValue, Maximum = int.MaxValue, Value = Math.Clamp(Convert.ToDecimal(_controls.GetValueOrDefault(binding.ControlName) ?? 0), int.MinValue, int.MaxValue), Name = binding.ControlName };
                spin.ValueChanged += (_, _) => ChangeControl(binding.ControlName, decimal.ToInt32(spin.Value));
                page.Controls.Add(spin);
            }
            y += 27;
        }
    }

    private void AddNewAbilityEditor(TabPage page)
    {
        var type = new ComboBox { Left = 12, Top = 12, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
        for (var i = 0; i < ItemSetCatalog.NewAbilityTypeCount; i++)
            type.Items.Add($"装备类型 {i}");
        type.SelectedIndexChanged += (_, _) => SelectNewAbilityType(type.SelectedIndex);
        page.Controls.Add(type);

        var checks = new CheckedListBox { Left = 12, Top = 45, Width = 440, Height = 195, CheckOnClick = true };
        for (var i = 0; i < ItemSetCatalog.NewAbilityAttributeCount; i++)
            checks.Items.Add($"属性 {i}");
        checks.ItemCheck += (_, e) => BeginInvokeSafe(page, () => ChangeNewAbilityAttribute(e.Index, e.NewValue == CheckState.Checked));
        page.Controls.Add(checks);

        var labels = new[] { "增加率", "点数上限", "伤害点数上限", "点数增加率" };
        var suffixes = new[] { "AddRate", "AddValueMaxLimit", "AddValueMaxLimit2", "AddValueRate" };
        for (var i = 0; i < labels.Length; i++)
        {
            var y = 248 + i * 27;
            page.Controls.Add(new Label { Left = 12, Top = y + 4, AutoSize = true, Text = labels[i] });
            var spin = new NumericUpDown { Left = 240, Top = y, Width = 210, Minimum = int.MinValue, Maximum = int.MaxValue };
            var suffix = suffixes[i];
            spin.ValueChanged += (_, _) => ChangeNewAbilityValue(suffix, decimal.ToInt32(spin.Value));
            page.Controls.Add(spin);
        }
    }

    private static void BeginInvokeSafe(Control control, Action action)
    {
        if (control.IsHandleCreated)
            control.BeginInvoke(action);
        else
            action();
    }

    private static string PageFor(string controlName)
    {
        if (controlName.StartsWith("EditUnknow", StringComparison.Ordinal))
            return "未知物品";
        if (controlName.StartsWith("EditItemExp", StringComparison.Ordinal)
            || controlName.StartsWith("EditItemPower", StringComparison.Ordinal)
            || controlName.StartsWith("EditAttackPosion", StringComparison.Ordinal)
            || controlName.StartsWith("EditGuildRecall", StringComparison.Ordinal)
            || controlName.StartsWith("EditUserMove", StringComparison.Ordinal)
            || controlName.StartsWith("CheckBoxUserMove", StringComparison.Ordinal)
            || controlName.StartsWith("chkOpenItemFlute", StringComparison.Ordinal)
            || controlName.StartsWith("chkDisableRightClick", StringComparison.Ordinal)
            || controlName.StartsWith("seItemFlute", StringComparison.Ordinal)
            || controlName.StartsWith("seMDParalysis", StringComparison.Ordinal)
            || controlName.StartsWith("seFrozen", StringComparison.Ordinal)
            || controlName.StartsWith("seCobweb", StringComparison.Ordinal)
            || controlName.StartsWith("chkFrozen", StringComparison.Ordinal)
            || controlName.StartsWith("chkCobweb", StringComparison.Ordinal))
            return "基础选项";
        return "增加属性";
    }

    private int ReadInt(string field) => Convert.ToInt32(_host.ReadConfigField(field) ?? 0);

    private void WriteArrayInteger(string field, int index)
    {
        var value = ReadInt($"{field}[{index}]");
        _host.WriteSetupInteger($"{field}{index}", value);
    }

    private void MarkModified()
    {
        IsModified = true;
        BasicSaveEnabled = AddedValuesSaveEnabled = UnknownItemsSaveEnabled = NewAbilitiesSaveEnabled = true;
        foreach (var button in _saveButtons)
            button.Enabled = true;
    }

    private void ClearModified()
    {
        IsModified = false;
        BasicSaveEnabled = AddedValuesSaveEnabled = UnknownItemsSaveEnabled = NewAbilitiesSaveEnabled = false;
        foreach (var button in _saveButtons)
            button.Enabled = false;
    }

    private static object Normalize(object value, bool isBoolean) => isBoolean ? Convert.ToBoolean(value) : Convert.ToInt32(value);
}
