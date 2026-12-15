using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Application.SetHighDpiMode(HighDpiMode.SystemAware);
var owner = new FakeWindow(new IntPtr(0x4567));
var database = new RecordingDatabase();
var hosts = new List<RecordingHost>();
var adapter = new HumanExportMenuAdapter(database, window =>
{
    Assert(ReferenceEquals(window, owner), "menu owner must reach host factory");
    var host = new RecordingHost(window);
    hosts.Add(host);
    return host;
});

Assert(adapter.Show(owner) == DialogResult.OK, "normal modal result");
Assert(hosts.Count == 1 && hosts[0].ModalForms.Count == 1, "one modal form created");
Assert(hosts[0].ModalForms[0].IsDisposed, "modal form disposed after normal return");

var throwingHost = new RecordingHost(owner) { ThrowOnShow = true };
var throwingAdapter = new HumanExportMenuAdapter(database, _ => throwingHost);
try
{
    throwingAdapter.Show(owner);
    throw new InvalidOperationException("throwing host did not propagate");
}
catch (InvalidOperationException error) when (error.Message == "host failure")
{
    Assert(throwingHost.ModalForms.Single().IsDisposed, "modal form disposed after host exception");
}

var order = new List<string>();
database.Events = order;
var exportHost = new RecordingHost(owner)
{
    SavePath = "ignored-name",
    Events = order
};
using (var form = new TFrmHumanExport(database, exportHost))
{
    form.LimitCountEditor.Value = 3;
    form.MinimumLevelEditor.Value = 7;
    form.ExportHumans();
}
Assert(order.SequenceEqual(["query", "select", "save", "message"]), "query precedes save dialog and write");
Assert(database.LastLimit == 3 && database.LastMinimumLevel == 7, "spin values forwarded unchanged");
Console.WriteLine("HumanExport lifecycle checks passed");

sealed class FakeWindow(IntPtr handle) : IWin32Window
{
    public IntPtr Handle { get; } = handle;
}

sealed class RecordingDatabase : IHumanExportDataSource
{
    public List<string>? Events { get; set; }
    public int LastLimit { get; private set; }
    public int LastMinimumLevel { get; private set; }
    public IReadOnlyList<HumanExportRole> SearchByLevel(int limitCount, int minimumLevel)
    {
        Events?.Add("query");
        LastLimit = limitCount;
        LastMinimumLevel = minimumLevel;
        return [new HumanExportRole("角色", "账号")];
    }
    public IReadOnlyList<string> GetMobileNumbers(bool onlyBoundMobile) => ["13800138000"];
}

sealed class RecordingHost(IWin32Window owner) : IHumanExportHost
{
    public readonly List<Form> ModalForms = [];
    public readonly IntPtr OwnerHandle = owner.Handle;
    public bool ThrowOnShow { get; init; }
    public string? SavePath { get; init; }
    public List<string>? Events { get; init; }
    public string? SelectSaveFile(HumanExportSaveDialogOptions options)
    {
        Events?.Add("select");
        return SavePath;
    }
    public void SaveLines(string path, IReadOnlyList<string> lines) => Events?.Add("save");
    public void ShowMessage(string message, string caption, HumanExportMessageKind kind) => Events?.Add("message");
    public DialogResult ShowModal(Form form)
    {
        if (OwnerHandle != new IntPtr(0x4567)) throw new InvalidOperationException("owner handle must be retained");
        ModalForms.Add(form);
        if (ThrowOnShow) throw new InvalidOperationException("host failure");
        return DialogResult.OK;
    }
}
