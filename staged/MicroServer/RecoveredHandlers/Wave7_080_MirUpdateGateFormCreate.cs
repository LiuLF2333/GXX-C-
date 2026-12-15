using System.Globalization;

namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// Required effects and state for the recovered uMirUpdateGate TfrmMain.FormCreate.
/// The host supplies VCL controls, globals, and private methods from their owning units.
/// </summary>
public interface IMirUpdateGateFormCreateHost
{
    void SetOrdinaryTreeRoot(object? value);
    void SetHighDefenseTreeRoot(object? value);
    void SetPrivateCounter(int value);
    void SetPrivateTickA(uint value);
    void SetPrivateFlag(bool value);
    void SetPrivateTickB(uint value);
    uint GetTickCount();

    void LoadConfiguration();
    string GateAddress { get; }
    int GatePort { get; }
    bool ShowLog { get; }
    int CheckTime { get; }

    void SetGateAddressText(string value);
    void SetGatePortText(string value);
    void SetShowLogChecked(bool value);
    void SetCheckTimeValue(int value);
    void SetCheckTimerInterval(int value);
    void SetCheckTimerEnabled(bool value);
    void SetGatePortStatusCaption(string value);
    void SetGateStateStatusCaption(string value);
    void SetUpdateTimeCaption(string value);
    void SetMainPageIndex(int value);
    void SetStatusTitle(string value);
    void SetFormCaption(string value);
    void SetApplicationTitle(string value);

    string GetApplicationExecutableName();
    string ExtractFilePath(string fileName);
    void SetGlobalApplicationPath(string path);

    bool ShouldStartGateway();
    void CreateAndAssignServerManager();
    void LoadServerInfoIntoTree();
    void BindExistingSocketEvents(bool includeReadEvent);
}

/// <summary>Behavioral port of the Delphi uMirUpdateGate FormCreate event.</summary>
public static class Wave7_080_MirUpdateGateFormCreate
{
    public const string InitialStateCaption = "未启动";
    public const string UpdateVersion = "1.0.0";
    public const string ApplicationTitle = "GxxM2微端网关";

    public static void Execute(IMirUpdateGateFormCreateHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetOrdinaryTreeRoot(null);
        host.SetHighDefenseTreeRoot(null);
        host.SetPrivateCounter(0);
        host.SetPrivateTickA(host.GetTickCount());
        host.SetPrivateFlag(false);
        host.SetPrivateTickB(host.GetTickCount());

        host.LoadConfiguration();

        host.SetGateAddressText(host.GateAddress);
        host.SetGatePortText(host.GatePort.ToString(CultureInfo.CurrentCulture));
        host.SetShowLogChecked(host.ShowLog);
        host.SetCheckTimeValue(host.CheckTime);
        host.SetCheckTimerInterval(host.CheckTime);
        host.SetCheckTimerEnabled(false);

        host.SetGatePortStatusCaption(string.Format(CultureInfo.CurrentCulture, "网关端口：{0}", host.GatePort));
        host.SetGateStateStatusCaption(InitialStateCaption);
        host.SetUpdateTimeCaption(UpdateVersion);
        host.SetMainPageIndex(0);
        host.SetStatusTitle(ApplicationTitle);
        host.SetFormCaption($"{ApplicationTitle} {UpdateVersion}");
        host.SetApplicationTitle(ApplicationTitle);

        string executableName = host.GetApplicationExecutableName();
        host.SetGlobalApplicationPath(host.ExtractFilePath(executableName));

        if (!host.ShouldStartGateway())
            return;

        host.CreateAndAssignServerManager();
        host.LoadServerInfoIntoTree();
        host.BindExistingSocketEvents(includeReadEvent: true);
    }
}
