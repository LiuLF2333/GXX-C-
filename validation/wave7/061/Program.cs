using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new RecordingHost("C:\\Mir\\", [true, true]);
Check(SetMirClientPathConfirmHandler.Execute(host), "valid directory accepts");
Sequence(["text", "exists:C:\\Mir\\:True", "exists:C:\\Mir\\Data:True", "modal:1"], host.Events,
    "valid source order and literal Data concatenation");
Check(host.ModalResults.SequenceEqual([1]), "success sets mrOk exactly once");

host = new RecordingHost("C:\\Missing", [false]);
Check(!SetMirClientPathConfirmHandler.Execute(host), "missing root rejects");
Sequence(["text", "exists:C:\\Missing:True", "message:指定的目录不存在|目录不存在|16", "focus"],
    host.Events, "missing-root error then focus order");
Check(host.ModalResults.Count == 0, "missing root leaves ModalResult untouched");

host = new RecordingHost("C:\\Mir", [true, false]);
Check(!SetMirClientPathConfirmHandler.Execute(host), "missing Data rejects");
Sequence(["text", "exists:C:\\Mir:True", "exists:C:\\MirData:True",
    "message:指定的目录错误|目录错误|16", "focus"], host.Events,
    "Data failure preserves direct concatenation, message and focus order");
Check(host.ModalResults.Count == 0, "invalid client directory leaves ModalResult untouched");

host = new RecordingHost("relative\\", [true, true]);
Check(SetMirClientPathConfirmHandler.Execute(host), "valid relative directory accepts");
Check(host.Paths.SequenceEqual(["relative\\", "relative\\Data"]),
    "caller-provided trailing separator is retained without normalization");
Check(host.TextReadCount == 1, "edit text is read once");

host = new RecordingHost("bad", [false]) { ThrowOnMessage = new InvalidOperationException("message") };
Expect<InvalidOperationException>(() => SetMirClientPathConfirmHandler.Execute(host), "message failure propagates");
Check(!host.Events.Contains("focus") && host.ModalResults.Count == 0,
    "message failure skips focus and modal result mutation");

host = new RecordingHost("bad", [false]) { ThrowOnFocus = new InvalidOperationException("focus") };
Expect<InvalidOperationException>(() => SetMirClientPathConfirmHandler.Execute(host), "focus failure propagates");
Check(host.ModalResults.Count == 0, "focus failure leaves ModalResult unchanged");

Console.WriteLine("SetMirClientPathConfirm checks passed.");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string detail)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{detail}: [{string.Join(",", actual)}]");
}

static void Expect<TException>(Action action, string detail) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}: {detail}");
}

sealed class RecordingHost(string text, bool[] directoryResults) : ISetMirClientPathConfirmHost
{
    private int _directoryCall;
    public List<string> Events { get; } = [];
    public List<string> Paths { get; } = [];
    public List<int> ModalResults { get; } = [];
    public int TextReadCount { get; private set; }
    public Exception? ThrowOnMessage { get; init; }
    public Exception? ThrowOnFocus { get; init; }
    public nint WindowHandle => (nint)123;

    public string ReadMirClientPathText()
    {
        TextReadCount++;
        Events.Add("text");
        return text;
    }

    public bool DirectoryExists(string path, bool followLinks)
    {
        Paths.Add(path);
        Events.Add($"exists:{path}:{followLinks}");
        return directoryResults[_directoryCall++];
    }

    public void ShowMessage(nint owner, string message, string caption, int flags)
    {
        Events.Add($"message:{message}|{caption}|{flags}");
        if (ThrowOnMessage is not null) throw ThrowOnMessage;
    }

    public void FocusMirClientPathEdit()
    {
        Events.Add("focus");
        if (ThrowOnFocus is not null) throw ThrowOnFocus;
    }

    public void SetModalResult(int result)
    {
        Events.Add($"modal:{result}");
        ModalResults.Add(result);
    }
}
