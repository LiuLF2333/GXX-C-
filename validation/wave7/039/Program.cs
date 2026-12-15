using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new RecordingHost();
ClientSendBlockSizeChangedPolicy.Apply(host);
Check(host.Events.SequenceEqual(["refresh", "enabled:True"]), "refresh precedes button enable");
Check(host.EnabledCount == 1 && host.LastEnabled, "button is enabled once with true");

var failure = new RecordingHost { RefreshFailure = new InvalidOperationException("refresh") };
Expect<InvalidOperationException>(() => ClientSendBlockSizeChangedPolicy.Apply(failure), "refresh exception propagates");
Check(failure.Events.SequenceEqual(["refresh"]), "button is not touched after refresh failure");

var enableFailure = new RecordingHost { EnableFailure = new InvalidOperationException("enable") };
Expect<InvalidOperationException>(() => ClientSendBlockSizeChangedPolicy.Apply(enableFailure), "enable exception propagates");
Check(enableFailure.Events.SequenceEqual(["refresh", "enabled:True"]), "enable is attempted after refresh");

bool nullRejected = false;
try { ClientSendBlockSizeChangedPolicy.Apply(null!); }
catch (ArgumentNullException) { nullRejected = true; }
Check(nullRejected, "null host is rejected");

Console.WriteLine("Wave7 client-send-block-size event checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class RecordingHost : IClientSendBlockSizeChangedHost
{
    public List<string> Events { get; } = [];
    public int EnabledCount { get; private set; }
    public bool LastEnabled { get; private set; }
    public Exception? RefreshFailure { get; init; }
    public Exception? EnableFailure { get; init; }

    public void RefreshPreAllocatedMemoryHint()
    {
        Events.Add("refresh");
        if (RefreshFailure is not null) throw RefreshFailure;
    }

    public void SetSettingsButtonEnabled(bool enabled)
    {
        Events.Add($"enabled:{enabled}");
        EnabledCount++;
        LastEnabled = enabled;
        if (EnableFailure is not null) throw EnableFailure;
    }
}
