namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VCL, global-state, and private-method effects for uMirUpdateGate.FormCreate.</summary>
public interface IUpdateGateFormCreateHost
{
    void SetOrdinaryTreeRoot(object? value);
    void SetHighSecurityTreeRoot(object? value);
    void SetFormCounter(int value);
    uint GetTickCount();
    void SetFormTick(uint value);
    void SetFormFlag(bool value);
    void ReadConfigIni();

    string? GateAddress { get; }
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
    void SetActivePageIndex(int value);
    void SetStatusPaneTitle(string value);
    void SetFormCaption(string value);
    void SetApplicationTitle(string value);
    string? GetApplicationExecutableName();
    void SetApplicationPath(string value);
    bool StartGatewayIfConfigured();
    void CreateServerManager();
    void LoadServerInfoTree();
    void WireExistingSocketEvents(bool value);
}

/// <summary>Source-ordered behavior port of TfrmMain.FormCreate.</summary>
public static class UpdateGateFormCreatePolicy
{
    public const string NotStartedCaption = "未启动";
    public const string UpdateVersion = "1.0.0";
    public const string WindowTitle = "GxxM2微端网关";

    public static void Execute(IUpdateGateFormCreateHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetOrdinaryTreeRoot(null);
        host.SetHighSecurityTreeRoot(null);
        host.SetFormCounter(0);
        host.SetFormTick(host.GetTickCount());
        host.SetFormFlag(false);
        host.SetFormTick(host.GetTickCount());

        host.ReadConfigIni();
        host.SetGateAddressText(host.GateAddress ?? string.Empty);
        host.SetGatePortText(host.GatePort.ToString(System.Globalization.CultureInfo.InvariantCulture));
        host.SetShowLogChecked(host.ShowLog);
        host.SetCheckTimeValue(host.CheckTime);
        host.SetCheckTimerInterval(host.CheckTime);
        host.SetCheckTimerEnabled(false);

        host.SetGatePortStatusCaption(string.Format(
            System.Globalization.CultureInfo.InvariantCulture, "网关端口：{0}", host.GatePort));
        host.SetGateStateStatusCaption(NotStartedCaption);
        host.SetUpdateTimeCaption(UpdateVersion);
        host.SetActivePageIndex(0);
        host.SetStatusPaneTitle(WindowTitle);
        host.SetFormCaption(WindowTitle + " " + UpdateVersion);
        host.SetApplicationTitle(WindowTitle);

        host.SetApplicationPath(ExtractDelphiFilePath(host.GetApplicationExecutableName()));

        if (host.StartGatewayIfConfigured())
        {
            host.CreateServerManager();
            host.LoadServerInfoTree();
            host.WireExistingSocketEvents(true);
        }
    }

    /// <summary>Windows SysUtils.ExtractFilePath: keep the final directory separator.</summary>
    public static string ExtractDelphiFilePath(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return string.Empty;
        int separator = Math.Max(fileName.LastIndexOf('\\'), fileName.LastIndexOf('/'));
        return separator < 0 ? string.Empty : fileName[..(separator + 1)];
    }
}
