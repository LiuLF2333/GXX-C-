using System.Xml.Linq;
using GameOfGeeM2.CSharp.LoginSrv.App;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string root = FindPortRoot();
string appDirectory = Path.Combine(root, "apps", "LoginSrv");
string appProject = File.ReadAllText(Path.Combine(appDirectory, "LoginSrv.App.csproj"));
string program = File.ReadAllText(Path.Combine(appDirectory, "Program.cs"));
string bootstrap = File.ReadAllText(Path.Combine(appDirectory, "LoginSrvApplicationBootstrap.cs"));
string form = File.ReadAllText(Path.Combine(appDirectory, "LoginSrvMainForm.cs"));
XDocument project = XDocument.Parse(appProject);
string outputType = project.Descendants().FirstOrDefault(element => element.Name.LocalName == "OutputType")?.Value ?? string.Empty;
Check(outputType == "WinExe", "LoginSrv delivery target is a Windows executable");
Check(project.Descendants().Any(element => element.Name.LocalName == "ProjectReference" && element.Attribute("Include")?.Value.EndsWith("LoginSrv.Port.csproj", StringComparison.OrdinalIgnoreCase) == true), "the executable consumes the compiled LoginSrv port");
Check(project.Descendants().Any(element => element.Name.LocalName == "EnableDefaultCompileItems" && element.Value == "false"), "the app target has an explicit compile list");
Check(program.Contains("[STAThread]", StringComparison.Ordinal) && program.Contains("ApplicationConfiguration.Initialize()", StringComparison.Ordinal), "WinForms process starts on STA with runtime initialization");
Check(program.Contains("LoginSrvMainForm(uiHost =>", StringComparison.Ordinal), "the executable wires the concrete LoginSrv form");
Check(bootstrap.Contains("ILoginSrvApplicationHostProvider", StringComparison.Ordinal) && bootstrap.Contains("CreateHost(uiHost)", StringComparison.Ordinal), "deployment configuration/socket/database host is explicitly injected");
Check(bootstrap.Contains("--host-assembly", StringComparison.Ordinal) && bootstrap.Contains("--host-type", StringComparison.Ordinal), "the app has a documented host-provider loading boundary");
Check(bootstrap.Contains("does not implement", StringComparison.Ordinal) && bootstrap.Contains("cannot start without a deployment host", StringComparison.Ordinal), "missing host services fail visibly rather than being stubbed");
Check(form.Contains("LoginSrvMainLifecycle", StringComparison.Ordinal) && form.Contains("_lifecycle ?? throw", StringComparison.Ordinal) && form.Contains(".Start()", StringComparison.Ordinal), "the WinForms startup dispatches to the source-backed lifecycle");
Check(form.Contains("RunAccountDatabaseTick", StringComparison.Ordinal) && form.Contains("_lifecycle?.Dispose()", StringComparison.Ordinal), "database tick and lifecycle teardown are wired");
Check(!bootstrap.Contains("root", StringComparison.OrdinalIgnoreCase) && !bootstrap.Contains("password=", StringComparison.OrdinalIgnoreCase), "no production database credentials are embedded");

bool missingHostRejected = false;
try { _ = LoginSrvApplicationBootstrapLoader.Load(null, null, new FakeUiHost()); }
catch (InvalidOperationException exception) when (exception.Message.Contains("deployment host", StringComparison.Ordinal))
{
    missingHostRejected = true;
}
Check(missingHostRejected, "missing deployment services fail explicitly rather than starting a fake server");

Console.WriteLine("LoginSrv WinExe composition checks passed.");
return;

static string FindPortRoot()
{
    for (DirectoryInfo? current = new(AppContext.BaseDirectory); current is not null; current = current.Parent)
    {
        string candidate = Path.Combine(current.FullName, "apps", "LoginSrv", "LoginSrv.App.csproj");
        if (File.Exists(candidate)) return current.FullName;
    }
    throw new DirectoryNotFoundException("Unable to locate CSharpPort apps/LoginSrv project.");
}

sealed class FakeUiHost : GameOfGeeM2.CSharp.LoginSrv.ILoginSrvUiHost
{
    public void DisableStartTimer() { }
    public nint GetMainWindowHandle() => 0;
    public void SendGameCenterNotice(GameOfGeeM2.CSharp.LoginSrv.LoginSrvStartupNotice notice, string text) { }
    public void ProcessUiMessages() { }
    public bool ApplicationTerminated => false;
    public void SleepOneMillisecond() { }
    public void SetCaption(string caption) { }
    public void AppendLog(string line) { }
    public void EnableExecutionTimer() { }
}
