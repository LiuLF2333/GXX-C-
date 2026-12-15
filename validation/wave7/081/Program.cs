using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var cancel = new Host { Result = MainLogConfirmResult.Cancel };
MainLogConfirmClearPolicy.OnDoubleClick(cancel);
Check(cancel.Events.SequenceEqual(new[] { "message:0x21:确认信息:是否确认清除显示的日志信息？" }),
    "cancel shows exact question and does not clear");
Check(cancel.ClearCalls == 0, "cancel never clears the log");

var ok = new Host { Result = MainLogConfirmResult.Ok };
MainLogConfirmClearPolicy.OnDoubleClick(ok);
Check(ok.Events.SequenceEqual(new[] {
    "message:0x21:确认信息:是否确认清除显示的日志信息？", "clear"
}), "IDOK clears only after the confirmation returns");
Check(ok.ClearCalls == 1, "IDOK clears exactly once");

var modalError = new Host { MessageFailure = new IOException("modal") };
try
{
    MainLogConfirmClearPolicy.OnDoubleClick(modalError);
    throw new InvalidOperationException("modal error should propagate");
}
catch (IOException ex) when (ex.Message == "modal") { }
Check(modalError.ClearCalls == 0 && modalError.Events.Count == 1,
    "modal failure propagates before clear");

var clearError = new Host {
    Result = MainLogConfirmResult.Ok,
    ClearFailure = new IOException("clear")
};
try
{
    MainLogConfirmClearPolicy.OnDoubleClick(clearError);
    throw new InvalidOperationException("clear error should propagate");
}
catch (IOException ex) when (ex.Message == "clear") { }
Check(clearError.Events[^1] == "clear" && clearError.ClearCalls == 1,
    "clear error propagates after the affirmative response");

Console.WriteLine("Wave7_081 MainLogConfirmClear checks passed.");

sealed class Host : IMainLogConfirmClearHost
{
    public MainLogConfirmResult Result { get; init; }
    public Exception? MessageFailure { get; init; }
    public Exception? ClearFailure { get; init; }
    public int ClearCalls { get; private set; }
    public List<string> Events { get; } = [];

    public MainLogConfirmResult ShowConfirmation(string text, string caption, int messageBoxFlags)
    {
        Events.Add($"message:0x{messageBoxFlags:X}:{caption}:{text}");
        if (MessageFailure is not null) throw MessageFailure;
        return Result;
    }

    public void ClearVisibleLog()
    {
        ClearCalls++;
        Events.Add("clear");
        if (ClearFailure is not null) throw ClearFailure;
    }
}
