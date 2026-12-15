using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

var shell = new RecordingShell();
var handler = new TFrmMainHtmlbl1LinkClick(shell);

// Even if the html label supplies a different href, the recovered body always opens the fixed site.
handler.OnLinkClick(new object(), "https://elsewhere.invalid/path?q=1");
Assert(shell.Calls.Count == 1, "one shell call per link event");
var call = shell.Calls[0];
Assert(call.OwnerWindow == 0, "desktop shell invocation has no owner window");
Assert(call.Operation == "open", "shell operation is open");
Assert(call.File == "www.gxxm2.com", "fixed website target is used instead of Link");
Assert(call.Parameters is null && call.WorkingDirectory is null, "no parameters or working directory");
Assert(call.ShowCommand == 1, "SW_SHOWNORMAL is preserved");

handler.OnLinkClick(null, string.Empty);
Assert(shell.Calls.Count == 2 && shell.Calls[1].File == "www.gxxm2.com",
    "empty href still invokes the fixed website target");

Console.WriteLine("Recovered MakeGameLogin fragment 087 checks passed.");

sealed class RecordingShell : IShellExecuteHost
{
    public List<ShellCall> Calls { get; } = [];

    public void ShellExecute(nint ownerWindow, string operation, string file, string? parameters,
        string? workingDirectory, int showCommand) =>
        Calls.Add(new ShellCall(ownerWindow, operation, file, parameters, workingDirectory, showCommand));
}

sealed record ShellCall(nint OwnerWindow, string Operation, string File, string? Parameters,
    string? WorkingDirectory, int ShowCommand);
