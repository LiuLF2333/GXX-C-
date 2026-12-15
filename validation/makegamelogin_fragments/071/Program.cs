using GameOfGeeM2.CSharp.MakeGameLogin;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new DialogHost(false);
TFrmMain_ButtonPlugClientClick.Handle(new object(), host);
Check(host.Calls == 1, "event should route to plugin dialog exactly once");

host.Result = true;
TFrmMain_ButtonPlugClientClick.Handle(null, host);
Check(host.Calls == 2, "event should route on each click");

try
{
    TFrmMain_ButtonPlugClientClick.Handle(null, null!);
    throw new Exception("null host should throw");
}
catch (ArgumentNullException) { }
Check(host.Calls == 2, "null host must not dispatch");

var failing = new DialogHost(false) { Exception = new InvalidOperationException("modal failure") };
try
{
    TFrmMain_ButtonPlugClientClick.Handle(null, failing);
    throw new Exception("modal exception should propagate");
}
catch (InvalidOperationException ex) when (ex.Message == "modal failure") { }
Check(failing.Calls == 1, "exception path should still invoke the dialog once");

var modalForm = new TFrmPlugClient(new PlugHost());
var adapter = new PlugClientDialogHostAdapter(modalForm);
Check(adapter is ITFrmMainButtonPlugClientClickHost, "production adapter should implement the event host");
modalForm.Dispose();
Console.WriteLine("MakeGameLogin fragment 071 behavior checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class DialogHost(bool result) : ITFrmMainButtonPlugClientClickHost
{
    public bool Result { get; set; } = result;
    public int Calls { get; private set; }
    public Exception? Exception { get; init; }
    public bool ShowPlugClientDialog()
    {
        Calls++;
        if (Exception is not null) throw Exception;
        return Result;
    }
}

sealed class PlugHost : IPlugClientConfigHost
{
    public string ExecutablePath => @"C:\\Game\\MakeGameLogin.exe";
    public IList<string> PluginPaths { get; } = new List<string> { @"C:\\Game\\Plugin\\one.dll" };
    public IEnumerable<PluginDirectoryEntry> EnumerateEntries(string folder, string wildcard) => Array.Empty<PluginDirectoryEntry>();
    public void ProcessMessages() { }
}
