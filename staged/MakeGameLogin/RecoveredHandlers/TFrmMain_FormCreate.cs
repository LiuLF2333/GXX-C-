using System.Globalization;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Coverage boundary for the statically recovered portion of FormCreate.</summary>
public enum FormCreateCoverage
{
    StaticSequenceCompleteProtectedTailNotExecuted
}

/// <summary>
/// Host operations needed to reproduce recovered VCL/Delphi initialization. Implementations
/// bind these operations to real controls and shared globals; this fragment invents no
/// behavior for the VM-protected tail.
/// </summary>
public interface ITFrmMainFormCreateHost : IGlobalStringListAccess
{
    string ApplicationExeName { get; }
    string ResourcesDirectoryName { get; }

    DateTime GetExeBuildTime();
    string GetFileVersionString(string fileName);
    string GetSoftVersion(object form);
    string ExtractFilePath(string fileName);

    void SetMainFormGlobal(object form);
    void SetFormCaption(object form, string caption);
    void SetNewLoginGateKeyEnabled(object form, bool enabled);
    int StatusPanelCount(object form);
    void AddStatusPanel(object form);
    void SetStatusPanelText(object form, int index, string text);
    void SetStatusSimplePanel(object form, bool simplePanel);
    void SetStatusVisible(object form, bool visible);
    void SetVersionLabelCaption(object form, string caption);
    void SetVersionLabelVisible(object form, bool visible);

    object CreateDragFromShell(object form);
    void SetSelfFieldObject(object form, int fieldOffset, object value);
    void RegisterDragFromShell(object dragObject, object form);

    object CreateStringList();
    void SetGlobalStringList(int index, object list);
    void SetClientSettingGJUseItemsList(object list);
    void SetClientSettingBossList(object list);

    void SetMainPageIndex(object form, int index);
    void SetConfigPageIndex(object form, int index);
    void UpdateConfigPage(object form);
    void SetApplicationDirectory(string directory);
    void SetGamePlanText(object form, string path);

    bool DirectoryExists(string path);
    void ForceDirectories(string path);

    void SetControlEnabled(object form, string controlName, bool enabled);
    void SetStartTimerEnabled(object form, bool enabled);

    object CreateMemoryStream();
    object? GetGlobalStream(int index);
    void SetGlobalStream(int index, object stream);
    void SetGlobalUpdateStream(object stream);

    void LoadUpgradeConfigFromIni();
    void LoadServerListConfigFromIni();
    void AttachLbl3MouseEnter(object form);
    void AttachLbl3MouseLeave(object form);
}

/// <summary>
/// Replays only the recovered TFrmMain.FormCreate operations in source order.
/// The VMProtect transfer following LoadServerListConfigFromIni is deliberately excluded.
/// </summary>
public static class TFrmMainFormCreate
{
    public const int DragFromShellFieldOffset = 0x5A4;
    public const int LoginSkinStreamFieldOffset = 0x5A0;
    public const int GlobalStringListCount = 11;
    public const int GlobalStreamCount = 6;

    public static FormCreateCoverage Execute(object form, ITFrmMainFormCreateHost host)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(host);

        host.SetMainFormGlobal(form);
        host.SetFormCaption(form, "登录器生成器");
        host.SetNewLoginGateKeyEnabled(form, false);

        var buildDate = host.GetExeBuildTime();
        var exeVersion = host.GetFileVersionString(host.ApplicationExeName);
        var buildText = buildDate.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture);

        while (host.StatusPanelCount(form) < 2)
            host.AddStatusPanel(form);
        host.SetStatusPanelText(form, 0, "BuildTime：" + buildText);
        host.SetStatusPanelText(form, 1, "ver：" + exeVersion);
        host.SetStatusSimplePanel(form, false);
        host.SetStatusVisible(form, true);
        host.SetVersionLabelCaption(form, "软件版本: " + host.GetSoftVersion(form));
        host.SetVersionLabelVisible(form, true);

        var drag = host.CreateDragFromShell(form);
        host.SetSelfFieldObject(form, DragFromShellFieldOffset, drag);
        host.RegisterDragFromShell(drag, form);

        for (var index = 0; index < GlobalStringListCount; index++)
            host.SetGlobalStringList(index, host.CreateStringList());
        host.SetClientSettingGJUseItemsList(GetRequiredGlobalStringList(host, 8));
        host.SetClientSettingBossList(GetRequiredGlobalStringList(host, 9));

        host.SetMainPageIndex(form, 0);
        host.SetConfigPageIndex(form, 0);
        host.UpdateConfigPage(form);

        var appDirectory = host.ExtractFilePath(host.ApplicationExeName);
        host.SetApplicationDirectory(appDirectory);
        host.SetGamePlanText(form, appDirectory + "NewopUI.Pak");

        EnsureDirectory(host, appDirectory + "补丁文件夹\\Config");
        EnsureDirectory(host, appDirectory + "补丁文件夹\\Data");
        EnsureDirectory(host, appDirectory + "补丁文件夹\\Map");
        EnsureDirectory(host, appDirectory + "补丁文件夹\\Wav");
        EnsureDirectory(host, appDirectory + "补丁文件夹\\" + host.ResourcesDirectoryName);
        EnsureDirectory(host, host.ResourcesDirectoryName + "\\Data");
        EnsureDirectory(host, host.ResourcesDirectoryName + "\\Map");
        EnsureDirectory(host, host.ResourcesDirectoryName + "\\Wav");
        EnsureDirectory(host, host.ResourcesDirectoryName + "\\Graphics");
        EnsureDirectory(host, appDirectory + "补丁文件夹\\Plugin");

        host.SetControlEnabled(form, "LabelBackgroundImage", true);
        host.SetControlEnabled(form, "EditBackgroundImage", true);
        host.SetControlEnabled(form, "EditBackgroundImage", true);
        host.SetControlEnabled(form, "LabelBackgroundImage", true);
        host.SetControlEnabled(form, "edtGamePlan", true);
        host.SetControlEnabled(form, "chkGamePlan", true);
        host.SetStartTimerEnabled(form, true);

        host.SetSelfFieldObject(form, LoginSkinStreamFieldOffset, host.CreateMemoryStream());
        for (var index = 0; index < GlobalStreamCount; index++)
        {
            if (host.GetGlobalStream(index) is null)
                host.SetGlobalStream(index, host.CreateMemoryStream());
        }
        host.SetGlobalUpdateStream(host.CreateMemoryStream());

        host.LoadUpgradeConfigFromIni();
        host.LoadServerListConfigFromIni();

        host.AttachLbl3MouseEnter(form);
        host.AttachLbl3MouseLeave(form);

        // Static evidence ends here. The remaining original code enters VMProtect code;
        // neither its HTML literal use nor any further side effects are recovered.
        return FormCreateCoverage.StaticSequenceCompleteProtectedTailNotExecuted;
    }

    private static object GetRequiredGlobalStringList(ITFrmMainFormCreateHost host, int index)
    {
        // FormCreate assigned the object immediately above; retrieving it through this
        // narrow adapter keeps the identity wiring explicit without maintaining a shadow copy.
        if (host.GetGlobalStringList(index) is not { } list)
            throw new InvalidOperationException("The host must expose the just-assigned shared TStringList instance.");
        return list;
    }

    private static void EnsureDirectory(ITFrmMainFormCreateHost host, string path)
    {
        if (!host.DirectoryExists(path))
            host.ForceDirectories(path);
    }
}

/// <summary>Identity readback for the two cross-unit TStringList aliases.</summary>
public interface IGlobalStringListAccess
{
    object? GetGlobalStringList(int index);
}
