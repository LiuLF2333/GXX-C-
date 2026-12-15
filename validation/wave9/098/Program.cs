using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var success = new Host();
Wave9_098_UserLeaveSequencePolicy.Execute(success);
Check(success.Events.SequenceEqual(new[] { "reset", "logout", "delete-ip", "clear-lock", "delete-session" }),
    "normal cleanup order");

var noThread = new Host { ProcessMessageThreadExists = false };
Wave9_098_UserLeaveSequencePolicy.Execute(noThread);
Check(noThread.Events.SequenceEqual(new[] { "reset", "logout", "delete-ip", "clear-lock" }),
    "nil process-message thread skips only final removal");

foreach (var failure in new[]
{
    (Event: "reset", Stage: 1),
    (Event: "logout", Stage: 1),
    (Event: "delete-ip", Stage: 2),
    (Event: "clear-lock", Stage: 3),
    (Event: "delete-session", Stage: 4)
})
{
    var host = new Host { ThrowOn = failure.Event };
    Wave9_098_UserLeaveSequencePolicy.Execute(host);
    Check(host.Events.Last() == $"log:TSessionObj.UserLeave: {failure.Stage} {failure.Event}",
        $"exception is caught/logged at stage {failure.Stage}");
    Check(!host.Events.SkipWhile(item => item != failure.Event).Skip(1).Any(item => item is "delete-ip" or "clear-lock" or "delete-session"),
        $"failure at {failure.Event} short-circuits later cleanup");
}

Console.WriteLine("Wave9/098 UserLeave sequence checks passed.");

sealed class Host : IWave9_098_UserLeaveHost
{
    public List<string> Events { get; } = [];
    public bool ProcessMessageThreadExists { get; init; } = true;
    public string? ThrowOn { get; init; }
    public bool HasProcessMessageThread => ProcessMessageThreadExists;
    private void Do(string name)
    {
        Events.Add(name);
        if (ThrowOn == name) throw new InvalidOperationException(name);
    }
    public void ResetHandleLogin() => Do("reset");
    public void SendLogoutToGameServer() => Do("logout");
    public void DeleteConnectOfIp() => Do("delete-ip");
    public void ClearPendingSendsUnderLock() => Do("clear-lock");
    public void DeleteSessionFromProcessMessageThread() => Do("delete-session");
    public void Log(string message) => Events.Add($"log:{message}");
}
