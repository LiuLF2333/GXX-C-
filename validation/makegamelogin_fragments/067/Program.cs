using GameOfGeeM2.CSharp.MakeGameLogin;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;
using System.Windows.Forms;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var nullRejected = false;
try { TFrmMain_ButtonClientConfigDlgClick.Execute(null!); }
catch (ArgumentNullException) { nullRejected = true; }
Require(nullRejected, "The handler must reject a missing dialog router.");

foreach (bool result in new[] { false, true })
{
    var recordingRouter = new RecordingRouter(result);
    TFrmMain_ButtonClientConfigDlgClick.Execute(recordingRouter);
    Require(recordingRouter.CallCount == 1, "The source handler must route exactly once.");
    Require(recordingRouter.LastResult == result, "The modal result was not returned by the dialog route.");
    // Execute has Delphi's procedure shape: either result is discarded by the button event.
}

var tempConfig = Path.Combine(Path.GetTempPath(), "MakeGameLoginFragment067", Guid.NewGuid().ToString("N"), "Config.ini");
try
{
    ValidateClientConfigDialogDfmParity();
    var dialogHost = new DialogHost(tempConfig);
    var router = new RealDialogRouter(dialogHost);

    var cancel = RunOnSta(() => DriveDialog(router, accept: false));
    Require(!cancel, "Cancel/close must map to a non-mrOK false result.");
    Require(dialogHost.SaveCount == 0, "Cancel must not save configuration.");
    Require(router.CallCount == 1, "The concrete Cancel route was not called exactly once.");

    var accept = RunOnSta(() => DriveDialog(router, accept: true));
    Require(accept, "OK must map to mrOK true.");
    Require(dialogHost.SaveCount == 1, "OK must run the dialog save callback exactly once.");
    Require(router.CallCount == 2, "The concrete OK route was not called exactly once.");
    Require(File.Exists(tempConfig), "The real dialog did not write its Config.ini output.");
}
finally
{
    string? directory = Path.GetDirectoryName(tempConfig);
    if (directory is not null && Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
}

Console.WriteLine("MakeGameLogin fragment 067 dialog routing checks passed");

static bool DriveDialog(RealDialogRouter router, bool accept)
{
    using var timer = new System.Windows.Forms.Timer { Interval = 40 };
    timer.Tick += (_, _) =>
    {
        var dialog = Application.OpenForms.OfType<ClientConfigDlg>().LastOrDefault();
        if (dialog is null) return;
        Require(dialog.AcceptButton is null, "DFM does not assign an Enter default button");
        Require(dialog.CancelButton is null, "DFM has no Cancel button or Esc mapping");
        Button[] buttons = FindButtons(dialog).ToArray();
        Require(buttons.Length == 1 && buttons[0].Text == "确定(&O)", "dialog exposes only the DFM's btnOK");
        timer.Stop();
        if (accept) buttons[0].PerformClick();
        else dialog.Close(); // The DFM has no Cancel control; close the modal form without saving.
    };
    timer.Start();
    TFrmMain_ButtonClientConfigDlgClick.Execute(router);
    return router.LastResult;
}

static void ValidateClientConfigDialogDfmParity()
{
    string workspace = FindWorkspaceRoot();
    string dfm = File.ReadAllText(Path.Combine(workspace, "GameOfGeeM2", "MakeGameLogin", "DelphiSource", "ClientConfigDlg.dfm"));
    int buttonCount = System.Text.RegularExpressions.Regex.Matches(dfm, @"(?im)^\s*object\s+\w+\s*:\s*TButton\s*$").Count;
    Require(buttonCount == 1 && dfm.Contains("object btnOK: TButton", StringComparison.Ordinal), "ClientConfigDlg DFM defines only btnOK");
    Require(!System.Text.RegularExpressions.Regex.IsMatch(dfm, @"(?im)^\s*(?:Default|Cancel)\s*=\s*True\s*$"),
        "ClientConfigDlg DFM defines neither default Enter nor Cancel/Esc mapping");
}

static string FindWorkspaceRoot()
{
    foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
    {
        for (DirectoryInfo? current = new(start); current is not null; current = current.Parent)
        {
            if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "MakeGameLogin", "DelphiSource", "ClientConfigDlg.dfm")))
                return current.FullName;
        }
    }
    throw new DirectoryNotFoundException("Could not locate MakeGameLogin Delphi DFM sources.");
}

static Button? FindButton(Control parent, string caption)
{
    foreach (Control control in parent.Controls)
    {
        if (control is Button button && button.Text == caption) return button;
        Button? nested = FindButton(control, caption);
        if (nested is not null) return nested;
    }
    return null;
}

static IEnumerable<Button> FindButtons(Control parent)
{
    foreach (Control control in parent.Controls)
    {
        if (control is Button button) yield return button;
        foreach (Button nested in FindButtons(control)) yield return nested;
    }
}

static T RunOnSta<T>(Func<T> action)
{
    T? result = default;
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try { result = action(); }
        catch (Exception ex) { failure = ex; }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null) throw failure;
    return result!;
}

sealed class RecordingRouter(bool result) : IClientConfigDialogRouter
{
    public int CallCount { get; private set; }
    public bool LastResult { get; private set; }
    public bool ShowClientConfigDlg()
    {
        CallCount++;
        LastResult = result;
        return result;
    }
}

sealed class RealDialogRouter(IClientConfigDlgHost host) : IClientConfigDialogRouter
{
    public int CallCount { get; private set; }
    public bool LastResult { get; private set; }
    public bool ShowClientConfigDlg()
    {
        CallCount++;
        LastResult = ClientConfigDlg.ShowClientConfigDlg(host);
        return LastResult;
    }
}

sealed class DialogHost(string configFilePath) : IClientConfigDlgHost
{
    public string ConfigFilePath { get; } = configFilePath;
    public int SaveCount { get; private set; }
    public void ConfigurationSaved(ClientConfigDlgState state)
    {
        if (state.gClientConfig.Length != 96 || state.gClientConfigEx.Length != 1 ||
            state.gHumManuallyCustomHits.Length != 5)
            throw new InvalidOperationException("The dialog must preserve its shared setting shape.");
        SaveCount++;
    }
}
