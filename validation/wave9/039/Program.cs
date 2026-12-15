using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var calls = new List<string>();
bool ran = Wave9_039_SmsWakeCyclePolicy.Run(
    terminatedBeforeGuard: false,
    waitForEvent: () => { calls.Add("wait"); calls.Add("terminate-during-wait"); },
    executeBody: () => calls.Add("dequeue-and-process"),
    setInExecuteLoop: value => calls.Add(value ? "in-loop" : "out-loop"));
Check(ran, "an iteration already past the loop guard runs even if termination is requested while waiting");
Check(calls.SequenceEqual(new[] { "wait", "terminate-during-wait", "in-loop", "dequeue-and-process", "out-loop" }),
    "wait, loop-state, body and finally order match Delphi");

calls.Clear();
ran = Wave9_039_SmsWakeCyclePolicy.Run(
    terminatedBeforeGuard: true,
    waitForEvent: () => calls.Add("wait"),
    executeBody: () => calls.Add("body"),
    setInExecuteLoop: value => calls.Add(value ? "in-loop" : "out-loop"));
Check(!ran && calls.Count == 0, "termination before the loop guard skips the wait and body");

calls.Clear();
bool threw = false;
try
{
    Wave9_039_SmsWakeCyclePolicy.Run(false, () => calls.Add("wait"),
        () => { calls.Add("body"); throw new InvalidOperationException("body failure"); },
        value => calls.Add(value ? "in-loop" : "out-loop"));
}
catch (InvalidOperationException ex) when (ex.Message == "body failure") { threw = true; }
Check(threw, "body exception propagates out of the worker iteration");
Check(calls.SequenceEqual(new[] { "wait", "in-loop", "body", "out-loop" }),
    "finally restores the loop-state flag on failure");

var controlledEvent = new ControlledSmsEvent();
var runtime = new ControlledRuntime();
var request = new ControlledRequest();
var worker = new AliyunSendSmsThread(
    new SendSmsConfig { SignName = "sign", TemplateCodeBind = "bind", TemplateCodeCheck = "check" },
    runtime,
    request,
    () => 123456,
    controlledEvent);
await controlledEvent.WaitUntilBlockedAsync();
worker.AddTask("first", null);
worker.AddTask("second", null);
worker.Terminate();
await worker.DisposeAsync();
Check(request.CallCount == 1 && request.LastMobile == "1234567890",
    "the actual worker dequeues one queued task when Terminate releases an in-flight wait");
Check(runtime.FirstPlayer.MobileVerifyCode == "123456" && runtime.FirstPlayer.PromptCount == 1,
    "the in-flight task runs through the real worker's success path");
Check(controlledEvent.WaitCount == 1,
    "termination after entering WaitAsync completes the current cycle without starting another wait");
Console.WriteLine("Wave9/039 SMS wake cycle checks passed.");

sealed class ControlledSmsEvent : ISendSmsWorkerEvent
{
    private readonly TaskCompletionSource _waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int WaitCount { get; private set; }
    private int _setCount;
    public Task WaitAsync()
    {
        WaitCount++;
        _waiting.TrySetResult();
        return _release.Task;
    }
    public void Set()
    {
        // Hold the worker through the two AddTask signals, then let the
        // termination signal release the blocked wait as a Windows event does.
        if (Interlocked.Increment(ref _setCount) == 3) _release.TrySetResult();
    }
    public Task WaitUntilBlockedAsync() => _waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));
    public void Dispose() { }
}

sealed class ControlledPlayer : ISendSmsPlayer
{
    public bool IsGhost => false;
    public string MobileNumber => "1234567890";
    public bool MobileBound => false;
    public string MobileVerifyCode { get; set; } = string.Empty;
    public uint MobileVerifyTick { get; set; }
    public int PromptCount { get; private set; }
    public void SendVerifyCodePrompt() => PromptCount++;
}

sealed class ControlledRuntime : ISendSmsRuntime
{
    public bool FunctionNpcAvailable { get; set; } = true;
    public ControlledPlayer FirstPlayer { get; } = new();
    public ISendSmsPlayer? GetPlayObject(object player) => Equals(player, "first") ? FirstPlayer : new ControlledPlayer();
    public uint GetTickCount() => 1234;
    public void Log(string message) { }
    public void ResetScriptGotoCount(ISendSmsPlayer player) { }
    public void RunSendFailureScript(ISendSmsPlayer player, string label) { }
}

sealed class ControlledRequest : ISendSmsRequest
{
    public string SignName { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public string RequestDescription => string.Empty;
    public int CallCount { get; private set; }
    public string? LastMobile { get; private set; }
    public bool Request(string mobileNumber, string templateParameters, out string errorCode, out string errorMessage)
    {
        CallCount++;
        LastMobile = mobileNumber;
        errorCode = string.Empty;
        errorMessage = string.Empty;
        return true;
    }
}
