using System.Windows.Forms;
using GameOfGeeM2.CSharp.MakeGameLogin;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host boundary for the PlugClientConfig unit's modal dialog entry point.</summary>
public interface ITFrmMainButtonPlugClientClickHost
{
    bool ShowPlugClientDialog();
}

/// <summary>Adapter that routes the main-form event to the application-owned plugin dialog.</summary>
public sealed class PlugClientDialogHostAdapter(TFrmPlugClient applicationForm, IWin32Window? owner = null)
    : ITFrmMainButtonPlugClientClickHost
{
    private readonly TFrmPlugClient _applicationForm = applicationForm ?? throw new ArgumentNullException(nameof(applicationForm));
    private readonly IWin32Window? _owner = owner;

    public bool ShowPlugClientDialog() => TFrmPlugClient.ShowPlugClientDlg(_applicationForm, _owner);
}

/// <summary>
/// Port of TFrmMain.ButtonPlugClientClick. The Delphi handler forwards exactly once to
/// ShowPlugClientDlg; that entry point loads the shared plugin list and displays its owned
/// form modally. The modal result is intentionally discarded by this event handler.
/// </summary>
public static class TFrmMain_ButtonPlugClientClick
{
    public static void Handle(object? sender, ITFrmMainButtonPlugClientClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = host.ShowPlugClientDialog();
    }
}
