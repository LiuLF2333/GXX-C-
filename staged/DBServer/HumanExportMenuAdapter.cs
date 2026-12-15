using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// Composition seam used by the DBServer main-menu "导出数据" action.
///
/// Delphi's <c>MENU_OUTDATAclick</c> calls <c>ShowFrmHumanExport</c>, which
/// creates a fresh modal form and parents its dialogs to the DBServer main
/// window.  The staged runtime owns the database instance, so this adapter
/// keeps that database stable while creating a new WinForms host for each
/// invocation and forwarding the menu owner to it.
/// </summary>
public sealed class HumanExportMenuAdapter
{
    private readonly IHumanExportDataSource _database;
    private readonly Func<IWin32Window, IHumanExportHost> _hostFactory;

    /// <summary>Provider-backed source used by the menu adapter.</summary>
    public IHumanExportDataSource DataSource => _database;

    public HumanExportMenuAdapter(
        IHumanExportDataSource database,
        Func<IWin32Window, IHumanExportHost> hostFactory)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _hostFactory = hostFactory ?? throw new ArgumentNullException(nameof(hostFactory));
    }

    /// <summary>
    /// Shows one modal export form.  A new host is created for every call so
    /// the save dialog and message boxes are owned by the window that raised
    /// the menu command, matching VCL's modal form lifetime.
    /// </summary>
    public DialogResult Show(IWin32Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var host = _hostFactory(owner) ?? throw new InvalidOperationException("Human export host factory returned null.");
        return TFrmHumanExport.ShowFrmHumanExport(_database, host);
    }

    /// <summary>
    /// Convenience factory for the production WinForms host.  Keeping the
    /// owner in the host, rather than using the active form, prevents dialogs
    /// from appearing behind an embedded DBServer window.
    /// </summary>
    public static HumanExportMenuAdapter CreateWinForms(
        IHumanExportDataSource database,
        Encoding? textEncoding = null) =>
        new(database, owner => new WinFormsHumanExportHost(owner, textEncoding));
}
