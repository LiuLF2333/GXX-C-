using System;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Host boundary for the checkbox handlers in ConfigClient.pas. These callbacks update the
/// corresponding live configuration flag and then call ModValue; UI controls and global config
/// remain owned by the Windows Forms/server host.
/// </summary>
public interface IConfigClientToolbarButtonHost
{
    bool IsOpened { get; }
    bool GetChecked(string controlName);
    void SetConfigBoolean(string fieldName, bool value);
    void MarkModified();
}

/// <summary>
/// Port of the six contiguous toolbar visibility checkbox handlers in source order:
/// ControlHelp, Rank, Whisper, ActionLog, Mission, and Web.
/// </summary>
public sealed class ConfigClientToolbarButtons
{
    private readonly IConfigClientToolbarButtonHost _host;

    public ConfigClientToolbarButtons(IConfigClientToolbarButtonHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public bool CheckBoxControlHelpButtonClick() => Apply("CheckBoxControlHelpButton", "boControlHelpButton");
    public bool CheckBoxRankButtonClick() => Apply("CheckBoxRankButton", "boRankButton");
    public bool CheckBoxWhisperButtonClick() => Apply("CheckBoxWhisperButton", "boWhisperButton");
    public bool CheckBoxActionLogButtonClick() => Apply("CheckBoxActionLogButton", "boActionLogButton");
    public bool CheckBoxMissionButtonClick() => Apply("CheckBoxMissionButton", "boMissionButton");
    public bool CheckBoxWebButtonClick() => Apply("CheckBoxWebButton", "boWebButton");

    private bool Apply(string controlName, string configField)
    {
        // Delphi handlers all test boOpened first and return before reading Checked when closed.
        if (!_host.IsOpened) return false;

        bool checkedValue = _host.GetChecked(controlName);
        _host.SetConfigBoolean(configField, checkedValue);
        _host.MarkModified(); // exact source successor: ModValue().
        return true;
    }
}
