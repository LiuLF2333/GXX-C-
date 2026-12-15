using System;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// Composes the Delphi <c>TfrmTestSelGate.Create(Owner).ShowModal</c> menu
/// action.  The route lookup and route-manager window remain host supplied,
/// while this adapter owns the modal form lifetime and owner forwarding.
/// </summary>
public sealed class DbServerSelectGateDialogAdapter
{
    private readonly Func<ITestSelGateHost> _hostFactory;
    private readonly Action<Form, IWin32Window> _showModal;

    public DbServerSelectGateDialogAdapter(
        Func<ITestSelGateHost> hostFactory,
        Action<Form, IWin32Window>? showModal = null)
    {
        _hostFactory = hostFactory ?? throw new ArgumentNullException(nameof(hostFactory));
        _showModal = showModal ?? ShowModal;
    }

    public void Show(IWin32Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var host = _hostFactory() ?? throw new InvalidOperationException("The DBServer select-gate host factory returned null.");
        using var dialog = new TfrmTestSelGate(host);
        _showModal(dialog, owner);
    }

    private static void ShowModal(Form form, IWin32Window owner) => form.ShowDialog(owner);
}
