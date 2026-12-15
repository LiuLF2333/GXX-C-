using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var rootFailure = new ExactHost("X:\\not-there", [false]);
Check(!SetMirClientPathConfirmHandler.Execute(rootFailure), "missing root remains open");
Check(rootFailure.Reads == 1 && rootFailure.DirectoryCalls == 1,
    "first DirectoryExists failure short-circuits the Data check");
Check(rootFailure.Events.SequenceEqual(new[]
{
    "text", "exists:X:\\not-there:True", "hwnd", "message:指定的目录不存在|目录不存在|16|4660", "focus"
}), "root failure forwards the exact HWND, message/caption/MB_ICONERROR, then focuses");
Check(rootFailure.ModalResults.Count == 0, "failure never assigns ModalResult");

var dataFailure = new ExactHost("X:\\client", [true, false]);
Check(!SetMirClientPathConfirmHandler.Execute(dataFailure), "missing Data rejects");
Check(dataFailure.Paths.SequenceEqual(new[] { "X:\\client", "X:\\clientData" }),
    "source appends literal Data without inserting a delimiter");
Check(dataFailure.Events.SequenceEqual(new[]
{
    "text", "exists:X:\\client:True", "exists:X:\\clientData:True", "hwnd",
    "message:指定的目录错误|目录错误|16|4660", "focus"
}), "Data failure preserves lookup then HWND/message/focus order");

var trailingSeparator = new ExactHost("X:\\client\\", [true, true]);
Check(SetMirClientPathConfirmHandler.Execute(trailingSeparator), "directory with trailing separator passes");
Check(trailingSeparator.Paths.SequenceEqual(new[] { "X:\\client\\", "X:\\client\\Data" }),
    "caller-supplied separator is retained verbatim");
Check(trailingSeparator.WindowHandleReads == 0, "success does not fetch the window handle");
Check(trailingSeparator.ModalResults.SequenceEqual(new[] { 1 }), "success assigns mrOk once");

Console.WriteLine("btnOKClick exact HWND and path-concatenation differential checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class ExactHost(string text, bool[] results) : ISetMirClientPathConfirmHost
{
    private int _next;
    public List<string> Events { get; } = [];
    public List<string> Paths { get; } = [];
    public List<int> ModalResults { get; } = [];
    public int Reads { get; private set; }
    public int DirectoryCalls => _next;
    public int WindowHandleReads { get; private set; }
    public nint WindowHandle { get { WindowHandleReads++; Events.Add("hwnd"); return (nint)4660; } }

    public string ReadMirClientPathText() { Reads++; Events.Add("text"); return text; }
    public bool DirectoryExists(string path, bool followLinks)
    {
        Paths.Add(path);
        Events.Add($"exists:{path}:{followLinks}");
        return results[_next++];
    }
    public void ShowMessage(nint owner, string message, string caption, int flags) =>
        Events.Add($"message:{message}|{caption}|{flags}|{owner}");
    public void FocusMirClientPathEdit() => Events.Add("focus");
    public void SetModalResult(int result) => ModalResults.Add(result);
}
