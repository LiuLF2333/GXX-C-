using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Application.SetHighDpiMode(HighDpiMode.SystemAware);
var database = new EmptyDatabase();
var owner = new FakeWindow(new IntPtr(0x1234));
var hosts = new List<RecordingHost>();
var adapter = new HumanExportMenuAdapter(database, window =>
{
    Assert(ReferenceEquals(window, owner), "menu owner forwarded to host factory");
    var host = new RecordingHost(window);
    hosts.Add(host);
    return host;
});

var first = adapter.Show(owner);
var second = adapter.Show(owner);
Assert(first == DialogResult.OK && second == DialogResult.OK, "modal result forwarded");
Assert(hosts.Count == 2, "each menu invocation creates a fresh host");
Assert(hosts[0].ShownForms.Count == 1 && hosts[1].ShownForms.Count == 1, "one fresh modal form per invocation");
Assert(hosts[0].ShownForms[0] is TFrmHumanExport, "human export form created");
Assert(!ReferenceEquals(hosts[0].ShownForms[0], hosts[1].ShownForms[0]), "forms are not reused");
Console.WriteLine("HumanExport menu composition checks passed");

sealed class EmptyDatabase : IHumanExportDataSource
{
    public IReadOnlyList<HumanExportRole> SearchByLevel(int limitCount, int minimumLevel) => Array.Empty<HumanExportRole>();
    public IReadOnlyList<string> GetMobileNumbers(bool onlyBoundMobile) => Array.Empty<string>();
}

sealed class FakeWindow(IntPtr handle) : IWin32Window
{
    public IntPtr Handle { get; } = handle;
}

sealed class RecordingHost(IWin32Window owner) : IHumanExportHost
{
    public List<Form> ShownForms { get; } = new();
    public IntPtr OwnerHandle { get; } = owner.Handle;
    public string? SelectSaveFile(HumanExportSaveDialogOptions options) => null;
    public void SaveLines(string path, IReadOnlyList<string> lines) { }
    public void ShowMessage(string message, string caption, HumanExportMessageKind kind) { }
    public DialogResult ShowModal(Form form)
    {
        if (OwnerHandle != new IntPtr(0x1234)) throw new InvalidOperationException("owner handle retained");
        ShownForms.Add(form);
        form.Dispose();
        return DialogResult.OK;
    }
}
