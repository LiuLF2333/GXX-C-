using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public sealed record ConfigClientSpecialCommand(string Caption, string Command);

public sealed record ConfigClientBrightnessRow(int HourIndex, int Brightness, string Text);

public enum ConfigClientEditResult
{
    Applied,
    NoSelection,
    EmptyName,
    DuplicateName,
    EmptyCaption,
    DuplicateCommand
}

/// <summary>
/// Boundaries to the live Delphi globals, INI, persistence routines, network engine and modal UI.
/// A WinForms host can implement these against the actual application services.
/// </summary>
public interface IConfigClientHost
{
    void RefreshClientConfigControls();
    bool ConfirmDiscardChanges();
    void ShowModal();
    void SetLiveConfigValue(string fieldName, object value);
    IReadOnlyList<string> ReadClientItemNames();
    void SaveClientItemNames(IReadOnlyList<string> names);
    IReadOnlyList<ConfigClientSpecialCommand> ReadSpecialCommands();
    void SaveSpecialCommands(IReadOnlyList<ConfigClientSpecialCommand> commands);
    IReadOnlyList<int> ReadBrightnessConfig();
    void WriteBool(string section, string key, bool value);
    void WriteString(string section, string key, string value);
    void WriteInteger(string section, string key, int value);
    void SendServerConfig();
    void SendSpecialCommandList();
}

/// <summary>
/// Behavior slice ported from the large ConfigClient form: dirty-page confirmation, live setting
/// edits, medicine-name ordering and persistence, special-command validation and persistence, and
/// weather/brightness selection. The rest of the original form's many control mappings remain to
/// be connected by the full client UI integration.
/// </summary>
public sealed class ConfigClientEditor
{
    private readonly IConfigClientHost _host;
    private readonly List<string> _clientItemNames = new();
    private readonly List<ConfigClientSpecialCommand> _specialCommands = new();
    private readonly List<ConfigClientBrightnessRow> _brightnessRows = new();

    public ConfigClientEditor(IConfigClientHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public bool IsOpen { get; private set; }
    public bool HasUnsavedConfigChanges { get; private set; }
    public bool NeedsServerConfig { get; private set; }
    public bool ProgramUseSaveEnabled { get; private set; }
    public bool GameAuxiliarySaveEnabled { get; private set; }
    public bool ClientHintWindowsSaveEnabled { get; private set; }
    public bool ClientItemNamesSaveEnabled { get; private set; }
    public bool WeatherSaveEnabled { get; private set; }
    public bool GameAuxiliarySave2Enabled { get; private set; }
    public bool DrugAndRestoreSaveEnabled { get; private set; }
    public bool Option2SaveEnabled { get; private set; }
    public bool SpecialCommandsSaveEnabled { get; private set; }
    public bool SpecialCommandAddEnabled { get; private set; }
    public bool SpecialCommandDeleteEnabled { get; private set; }
    public bool SpecialCommandChangeEnabled { get; private set; }
    public bool ItemNameDeleteEnabled { get; private set; }
    public bool ItemNameMoveUpEnabled { get; private set; }
    public bool ItemNameMoveDownEnabled { get; private set; }
    public int SelectedItemNameIndex { get; private set; } = -1;
    public int SelectedSpecialCommandIndex { get; private set; } = -1;
    public int SelectedBrightnessIndex { get; private set; } = -1;
    public int SelectedBrightness { get; private set; } = -1;
    public int ActivePageIndex { get; private set; }
    public IReadOnlyList<string> ClientItemNames => _clientItemNames;
    public IReadOnlyList<ConfigClientSpecialCommand> SpecialCommands => _specialCommands;
    public IReadOnlyList<ConfigClientBrightnessRow> BrightnessRows => _brightnessRows;

    /// <summary>Equivalent ordering to TFrmConfigClient.Open.</summary>
    public void Open()
    {
        IsOpen = false;
        ResetConfigDirtyState();
        _host.RefreshClientConfigControls();
        _clientItemNames.Clear();
        _clientItemNames.AddRange(_host.ReadClientItemNames());
        ItemNameDeleteEnabled = false;
        ItemNameMoveUpEnabled = false;
        ItemNameMoveDownEnabled = false;
        _specialCommands.Clear();
        _specialCommands.AddRange(_host.ReadSpecialCommands());
        RefreshSpecialCommandSelection();
        LoadBrightnessRows();
        SelectedItemNameIndex = -1;
        SelectedSpecialCommandIndex = -1;
        SelectedBrightnessIndex = -1;
        SpecialCommandsSaveEnabled = false;
        IsOpen = true;
        ActivePageIndex = 0;
        _host.ShowModal();
    }

    /// <summary>Returns false only when the user rejects discarding live edits on page change.</summary>
    public bool TryChangePage(int newPageIndex)
    {
        if (HasUnsavedConfigChanges)
        {
            if (!_host.ConfirmDiscardChanges()) return false;
            ResetConfigDirtyState();
        }
        ActivePageIndex = newPageIndex;
        return true;
    }

    /// <summary>Stores the value live, like the source OnChange handlers, and marks its save groups.</summary>
    public bool SetLiveSetting(string fieldName, object value, bool sendServerConfig)
    {
        ArgumentException.ThrowIfNullOrEmpty(fieldName);
        if (!IsOpen) return false;
        _host.SetLiveConfigValue(fieldName, value);
        MarkConfigDirty(sendServerConfig);
        return true;
    }

    /// <summary>Program-use save writes the original Setup keys in source order.</summary>
    public void SaveProgramUse(IReadOnlyDictionary<string, object> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var booleanKeys = new[]
        {
            "StartGameAuxiliary", "ActionLogButton", "MissionButton", "FriendButton", "ControlHelpButton",
            "RankButton", "WhisperButton", "OpenShopButton", "UserShopButton", "WebButton", "OpenHeroButton",
            "ShowMerchantDlgHelp", "ChallengeButton", "ShowGlory", "ShowHorseButton", "ShowDeputyHeroButton",
            "ShowBagArrange"
        };
        foreach (var key in booleanKeys) _host.WriteBool("Setup", key, ReadBool(values, key));
        _host.WriteString("Setup", "HomePage", ReadString(values, "HomePage"));
        for (var i = 0; i < 6; i++)
            _host.WriteBool("Setup", "DBotFuncs" + i, ReadBool(values, "DBotFuncs" + i));
        foreach (var key in new[] { "ViewFog", "GemUpgrade", "ShowGuildName", "ShopGuiCanMove", "NPCGuiCanMove" })
            _host.WriteBool("Setup", key, ReadBool(values, key));
        _host.SendServerConfig();
        ResetConfigDirtyState();
    }

    public ConfigClientEditResult AddClientItemName(string? text)
    {
        var name = (text ?? string.Empty).Trim();
        if (name.Length == 0) return ConfigClientEditResult.EmptyName;
        if (_clientItemNames.Any(existing => string.Equals(existing, name, StringComparison.CurrentCultureIgnoreCase)))
            return ConfigClientEditResult.DuplicateName;
        _clientItemNames.Add(name);
        ClientItemNamesSaveEnabled = true;
        return ConfigClientEditResult.Applied;
    }

    public void SelectClientItemName(int index)
    {
        SelectedItemNameIndex = index >= 0 && index < _clientItemNames.Count ? index : -1;
        ItemNameDeleteEnabled = SelectedItemNameIndex >= 0;
        ItemNameMoveUpEnabled = SelectedItemNameIndex > 0;
        ItemNameMoveDownEnabled = SelectedItemNameIndex >= 0 && SelectedItemNameIndex < _clientItemNames.Count - 1;
    }

    public bool MoveClientItemNameUp()
    {
        if (SelectedItemNameIndex <= 0 || SelectedItemNameIndex >= _clientItemNames.Count) return false;
        (_clientItemNames[SelectedItemNameIndex - 1], _clientItemNames[SelectedItemNameIndex]) =
            (_clientItemNames[SelectedItemNameIndex], _clientItemNames[SelectedItemNameIndex - 1]);
        SelectClientItemName(SelectedItemNameIndex - 1);
        ClientItemNamesSaveEnabled = true;
        return true;
    }

    public bool MoveClientItemNameDown()
    {
        if (SelectedItemNameIndex < 0 || SelectedItemNameIndex >= _clientItemNames.Count - 1) return false;
        (_clientItemNames[SelectedItemNameIndex + 1], _clientItemNames[SelectedItemNameIndex]) =
            (_clientItemNames[SelectedItemNameIndex], _clientItemNames[SelectedItemNameIndex + 1]);
        SelectClientItemName(SelectedItemNameIndex + 1);
        ClientItemNamesSaveEnabled = true;
        return true;
    }

    public bool DeleteSelectedClientItemName()
    {
        if (SelectedItemNameIndex < 0 || SelectedItemNameIndex >= _clientItemNames.Count) return false;
        _clientItemNames.RemoveAt(SelectedItemNameIndex);
        SelectClientItemName(-1); // VCL DeleteSelected clears ItemIndex.
        ClientItemNamesSaveEnabled = true;
        return true;
    }

    public void SaveClientItemNames()
    {
        _host.SaveClientItemNames(_clientItemNames.ToArray());
        _host.SendServerConfig();
        // The Delphi handler intentionally does not call uModValue here.
    }

    public void SelectSpecialCommand(int index)
    {
        SelectedSpecialCommandIndex = index >= 0 && index < _specialCommands.Count ? index : -1;
        SpecialCommandDeleteEnabled = SelectedSpecialCommandIndex >= 0;
        SpecialCommandChangeEnabled = SelectedSpecialCommandIndex >= 0;
    }

    public ConfigClientEditResult AddSpecialCommand(string? caption, string? command)
    {
        caption ??= string.Empty;
        command ??= string.Empty;
        if (caption.Length == 0) return ConfigClientEditResult.EmptyCaption;
        if (command.Length > 0 && HasDuplicateCommand(command, -1)) return ConfigClientEditResult.DuplicateCommand;
        _specialCommands.Add(new ConfigClientSpecialCommand(caption, command));
        RefreshSpecialCommandSelection();
        SpecialCommandsSaveEnabled = true;
        return ConfigClientEditResult.Applied;
    }

    public ConfigClientEditResult ChangeSelectedSpecialCommand(string? caption, string? command)
    {
        if (SelectedSpecialCommandIndex < 0 || SelectedSpecialCommandIndex >= _specialCommands.Count)
            return ConfigClientEditResult.NoSelection;
        caption ??= string.Empty;
        command ??= string.Empty;
        if (caption.Length == 0) return ConfigClientEditResult.EmptyCaption;
        var current = _specialCommands[SelectedSpecialCommandIndex];
        if (command.Length > 0 && !string.Equals(command, current.Command, StringComparison.Ordinal) &&
            HasDuplicateCommand(command, exceptIndex: -1))
            return ConfigClientEditResult.DuplicateCommand;
        _specialCommands[SelectedSpecialCommandIndex] = new ConfigClientSpecialCommand(caption, command);
        RefreshSpecialCommandSelection();
        SpecialCommandsSaveEnabled = true;
        return ConfigClientEditResult.Applied;
    }

    public bool DeleteSelectedSpecialCommand()
    {
        if (SelectedSpecialCommandIndex < 0 || SelectedSpecialCommandIndex >= _specialCommands.Count) return false;
        _specialCommands.RemoveAt(SelectedSpecialCommandIndex);
        RefreshSpecialCommandSelection();
        SpecialCommandsSaveEnabled = true;
        return true;
    }

    public void SaveSpecialCommands()
    {
        SpecialCommandsSaveEnabled = false;
        _host.SaveSpecialCommands(_specialCommands.ToArray());
        _host.SendSpecialCommandList();
    }

    public void SelectBrightnessRow(int index)
    {
        SelectedBrightnessIndex = index >= 0 && index < _brightnessRows.Count ? index : -1;
        if (SelectedBrightnessIndex >= 0) SelectedBrightness = _brightnessRows[SelectedBrightnessIndex].Brightness;
    }

    public void ChangeSelectedBrightness(int brightness)
    {
        if (SelectedBrightnessIndex < 0 || SelectedBrightnessIndex >= _brightnessRows.Count) return;
        if (brightness is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(brightness));
        var row = _brightnessRows[SelectedBrightnessIndex];
        _brightnessRows[SelectedBrightnessIndex] = row with { Brightness = brightness, Text = FormatBrightness(row.HourIndex, brightness) };
        SelectedBrightness = brightness;
        WeatherSaveEnabled = true;
    }

    public void SaveWeather(bool viewFog)
    {
        _host.WriteBool("Setup", "ViewFog", viewFog);
        for (var i = 0; i < _brightnessRows.Count; i++)
            _host.WriteInteger("Setup", "BrightConfig" + i, _brightnessRows[i].Brightness);
        _host.SendServerConfig();
        ResetConfigDirtyState();
    }

    public static string GetBrightnessText(int brightness) => brightness switch
    {
        0 => "日出",
        1 => "白天",
        2 => "傍晚",
        3 => "黑夜",
        _ => string.Empty // Delphi function leaves Result unassigned for unknown ordinals.
    };

    private void LoadBrightnessRows()
    {
        _brightnessRows.Clear();
        var values = _host.ReadBrightnessConfig();
        for (var i = 0; i < values.Count; i++)
            _brightnessRows.Add(new ConfigClientBrightnessRow(i, values[i], FormatBrightness(i, values[i])));
    }

    private static string FormatBrightness(int hourIndex, int value) => $"{hourIndex}点  {GetBrightnessText(value)}";

    private bool HasDuplicateCommand(string command, int exceptIndex) =>
        _specialCommands.Where((_, index) => index != exceptIndex)
            .Any(item => string.Equals(item.Command, command, StringComparison.CurrentCultureIgnoreCase));

    private void RefreshSpecialCommandSelection()
    {
        SelectedSpecialCommandIndex = -1;
        SpecialCommandAddEnabled = true;
        SpecialCommandDeleteEnabled = false;
        SpecialCommandChangeEnabled = false;
    }

    private void MarkConfigDirty(bool sendServerConfig)
    {
        HasUnsavedConfigChanges = true;
        ProgramUseSaveEnabled = true;
        GameAuxiliarySaveEnabled = true;
        ClientHintWindowsSaveEnabled = true;
        ClientItemNamesSaveEnabled = true;
        WeatherSaveEnabled = true;
        GameAuxiliarySave2Enabled = true;
        DrugAndRestoreSaveEnabled = true;
        Option2SaveEnabled = true;
        NeedsServerConfig |= sendServerConfig;
    }

    private void ResetConfigDirtyState()
    {
        HasUnsavedConfigChanges = false;
        NeedsServerConfig = false;
        ProgramUseSaveEnabled = false;
        GameAuxiliarySaveEnabled = false;
        ClientHintWindowsSaveEnabled = false;
        ClientItemNamesSaveEnabled = false;
        WeatherSaveEnabled = false;
        GameAuxiliarySave2Enabled = false;
        DrugAndRestoreSaveEnabled = false;
        Option2SaveEnabled = false;
    }

    private static bool ReadBool(IReadOnlyDictionary<string, object> values, string key) =>
        values.TryGetValue(key, out var value) && Convert.ToBoolean(value);

    private static string ReadString(IReadOnlyDictionary<string, object> values, string key) =>
        values.TryGetValue(key, out var value) ? Convert.ToString(value) ?? string.Empty : string.Empty;
}
