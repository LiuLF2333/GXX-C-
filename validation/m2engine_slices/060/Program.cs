using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var host = new FakeAdminHost(permissionLevel: 4);

// Insufficient privilege wins over malformed parameter validation and does not mutate mode.
HandleCommandPolicy.ExecuteChangeAdminMode(new("GAMEMASTER", 5, "?", true), host);
Check(host.Events.SequenceEqual(["message:permission"]), "permission check runs first");
Check(!host.AdminMode, "denied command leaves state unchanged");

host.Events.Clear();
host.PermissionLevel = 5; // exact threshold is sufficient (source checks only <)
HandleCommandPolicy.ExecuteChangeAdminMode(new("GAMEMASTER", 5, "?anything", true), host);
Check(host.Events.SequenceEqual(["unknown:GAMEMASTER:"]), "leading question mark uses unknown-format path with empty help");
Check(!host.AdminMode, "malformed parameter does not mutate state");

host.Events.Clear();
HandleCommandPolicy.ExecuteChangeAdminMode(new("GAMEMASTER", 5, "ordinary", true), host);
Check(host.Events.SequenceEqual(["set:True", "message:entered"]), "state set precedes enabled status message");
Check(host.AdminMode, "enabled argument is applied exactly");

host.Events.Clear();
HandleCommandPolicy.ExecuteChangeAdminMode(new("GAMEMASTER", 5, string.Empty, false), host);
Check(host.Events.SequenceEqual(["set:False", "message:exited"]), "empty parameter is accepted and disabled message follows mutation");
Check(!host.AdminMode, "disabled mode applied");

host.Events.Clear();
HandleCommandPolicy.ExecuteChangeAdminMode(new("GAMEMASTER", 5, " ?not-leading", true), host);
Check(host.Events.SequenceEqual(["set:True", "message:entered"]), "only first character is checked; leading whitespace is not trimmed");

Console.WriteLine("HandleCommandPolicy compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"Failed: {message}");
}

sealed class FakeAdminHost(int permissionLevel) : IAdminModeCommandHost
{
    public int PermissionLevel { get; set; } = permissionLevel;
    public bool AdminMode { get; private set; }
    public List<string> Events { get; } = [];
    public string PermissionDeniedMessage => "permission";
    public string AdminModeEnteredMessage => "entered";
    public string AdminModeExitedMessage => "exited";
    public void ShowMessage(string text) => Events.Add($"message:{text}");
    public void ShowUnknownCommandFormat(string commandName, string helpText) => Events.Add($"unknown:{commandName}:{helpText}");
    public void SetAdminMode(bool enabled) { AdminMode = enabled; Events.Add($"set:{enabled}"); }
}
