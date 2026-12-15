using System;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// Small composition seam for DBServer's MENU_TEST_SELGATE command.
/// The Delphi form resolves a route through DBShare and opens RouteManage
/// from the modal form; both services belong to the application host. This
/// binding keeps those dependencies explicit while providing the same action
/// shape expected by <see cref="DbServerRuntimeHooks.ShowSelectGateTest"/>.
/// </summary>
public sealed class DbServerSelectGateRuntimeBinding
{
    private readonly DbServerSelectGateDialogAdapter _dialog;

    public DbServerSelectGateRuntimeBinding(
        Func<string, (string GameGateIp, int Port)> resolveRoute,
        Action<IWin32Window?> openRouteManager,
        Action<Form, IWin32Window>? showModal = null)
    {
        ArgumentNullException.ThrowIfNull(resolveRoute);
        ArgumentNullException.ThrowIfNull(openRouteManager);
        var hostFactory = new Func<ITestSelGateHost>(() =>
            new DelegateTestSelGateHost(resolveRoute, openRouteManager));
        _dialog = new DbServerSelectGateDialogAdapter(hostFactory, showModal);
    }

    /// <summary>Returns a hook suitable for <see cref="DbServerRuntimeHooks"/>.</summary>
    public Action<IWin32Window> ShowSelectGateTest => _dialog.Show;

    public void Show(IWin32Window owner) => _dialog.Show(owner);
}
