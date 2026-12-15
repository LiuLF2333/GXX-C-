using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost { PromptAccepted = false, Input = "ignored" };
Wave7_054_TempAddClick.Execute(host);
Check(host.Events.SequenceEqual(["prompt:永久IP过滤|请输入一个新的IP地址: |如：202.103.100.20"]), "cancel stops after exact prompt arguments");

host = new FakeHost { PromptAccepted = true, Input = "bad-address", Valid = false };
Wave7_054_TempAddClick.Execute(host);
Check(host.Events.SequenceEqual([
    "prompt:永久IP过滤|请输入一个新的IP地址: |如：202.103.100.20",
    "validate:bad-address",
    "message:输入的地址格式错误！"]), "invalid input reports the source message and does not mutate either list");

host = new FakeHost { PromptAccepted = true, Input = "203.0.113.9", Valid = true };
Wave7_054_TempAddClick.Execute(host);
Check(host.Events.SequenceEqual([
    "prompt:永久IP过滤|请输入一个新的IP地址: |如：202.103.100.20",
    "validate:203.0.113.9",
    "ui-add:203.0.113.9",
    "lock",
    "global-add:203.0.113.9",
    "unlock"]), "valid input adds the UI item before the locked global item");

host = new FakeHost { PromptAccepted = true, Input = "198.51.100.11", Valid = true, Failure = "global-add" };
try { Wave7_054_TempAddClick.Execute(host); throw new InvalidOperationException("expected AddAddress failure"); }
catch (TestFailure) { }
Check(host.Events.TakeLast(3).SequenceEqual(["lock", "global-add:198.51.100.11", "throw:global-add"]), "global add failure propagates without unlock");

host = new FakeHost { PromptAccepted = true, Input = "198.51.100.12", Valid = true, Failure = "unlock" };
try { Wave7_054_TempAddClick.Execute(host); throw new InvalidOperationException("expected unlock failure"); }
catch (TestFailure) { }
Check(host.Events.TakeLast(2).SequenceEqual(["unlock", "throw:unlock"]), "unlock failure propagates after the global add");

Console.WriteLine("Wave7 TFrmSafeFilter.mniTempAddClick checks passed.");

sealed class TestFailure : Exception;

sealed class FakeHost : IWave7TempAddHost
{
    public bool PromptAccepted { get; init; }
    public string Input { get; init; } = string.Empty;
    public bool Valid { get; init; }
    public string? Failure { get; init; }
    public List<string> Events { get; } = [];

    public bool TryPrompt(string caption, string prompt, string hint, out string value)
    {
        Events.Add($"prompt:{caption}|{prompt}|{hint}");
        value = Input;
        return PromptAccepted;
    }
    public bool IsValidIpv4(string value) { Events.Add($"validate:{value}"); return Valid; }
    public void ShowInvalidAddress(string message) => Events.Add($"message:{message}");
    public void AddTemporaryListItem(string value) { Events.Add($"ui-add:{value}"); MaybeThrow("ui-add"); }
    public void LockAddressList() { Events.Add("lock"); MaybeThrow("lock"); }
    public void AddAddress(string value) { Events.Add($"global-add:{value}"); MaybeThrow("global-add"); }
    public void UnlockAddressList() { Events.Add("unlock"); MaybeThrow("unlock"); }
    private void MaybeThrow(string step)
    {
        if (Failure == step) { Events.Add($"throw:{step}"); throw new TestFailure(); }
    }
}
