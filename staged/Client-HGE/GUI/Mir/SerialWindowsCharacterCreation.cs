namespace GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

/// <summary>Only the character-creation scene callbacks used by the old character dialog.</summary>
public interface ISerialWindowsCharacterCreationHost
{
    void SelectNewJob(int job);
    void SelectNewSex(int sex);
    void CloseNewCharacter();
    void ConfirmNewCharacter();
}

/// <summary>
/// Exact behavior slice for TSerialWindows.DccCloseClick: routes the seven
/// character-creation controls to TSelectChrScene callbacks. Rendering and the
/// scene's validation/send behavior remain with the client scene host.
/// </summary>
public sealed class TSerialWindowsCharacterCreation
{
    private readonly ISerialWindowsCharacterCreationHost _host;

    public TSerialWindowsCharacterCreation(ISerialWindowsCharacterCreationHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>Dispatches by the Delphi component name; unknown senders are ignored.</summary>
    public void DccCloseClick(string? senderControlName)
    {
        switch (senderControlName)
        {
            case "DccWarrior":
                _host.SelectNewJob(0);
                break;
            case "DccWizzard":
                _host.SelectNewJob(1);
                break;
            case "DccMonk":
                _host.SelectNewJob(2);
                break;
            case "DccMale":
                _host.SelectNewSex(0);
                break;
            case "DccFemale":
                _host.SelectNewSex(1);
                break;
            case "DccClose":
                _host.CloseNewCharacter();
                break;
            case "DccOk":
                _host.ConfirmNewCharacter();
                break;
        }
    }
}
