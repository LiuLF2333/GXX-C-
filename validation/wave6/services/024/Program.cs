using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

var host = new RecordingHost { IsOpen = false };
RunGateStartTogglePolicy.OnClick(host, 0, true);
Check(host.Events.Count == 0, "closed form is a strict no-op without reading the index");

host.IsOpen = true;
RunGateStartTogglePolicy.OnClick(host, 2, true);
Check(host.Flags[2], "clicked checkbox value is assigned to the indexed RunGate flag");
Check(host.Events.SequenceEqual(new[] { "set:2:True", "run-config", "db-config" }),
    "assignment and both config regenerations follow Delphi source order");

host.Events.Clear();
RunGateStartTogglePolicy.OnClick(host, 2, true);
Check(host.Flags[2], "a redundant click still preserves the checked value");
Check(host.Events.SequenceEqual(new[] { "set:2:True", "run-config", "db-config" }),
    "the source regenerates configs even when the value was already true");

host.Events.Clear();
host.FailRunConfig = true;
try
{
    RunGateStartTogglePolicy.OnClick(host, 1, true);
    throw new InvalidOperationException("expected generator exception");
}
catch (ApplicationException ex) when (ex.Message == "run") { }
Check(host.Flags[1], "flag mutation remains after RunGate generation throws");
Check(host.Events.SequenceEqual(new[] { "set:1:True", "run-config" }),
    "RunGate failure propagates and prevents the following DBServer generation");

host.FailRunConfig = false;
host.FailDbConfig = true;
host.Events.Clear();
try
{
    RunGateStartTogglePolicy.OnClick(host, 9, false);
    throw new InvalidOperationException("expected DB config exception");
}
catch (ArgumentOutOfRangeException ex) when (ex.ParamName == "tag") { }
Check(host.Events.Count == 0, "invalid array index fails during assignment before config generation");

host.Events.Clear();
host.FailDbConfig = true;
try
{
    RunGateStartTogglePolicy.OnClick(host, 0, false);
    throw new InvalidOperationException("expected DB config exception");
}
catch (ApplicationException ex) when (ex.Message == "db") { }
Check(!host.Flags[0], "DB generation failure leaves the prior flag assignment intact");
Check(host.Events.SequenceEqual(new[] { "set:0:False", "run-config", "db-config" }),
    "DB generation error propagates after RunGate regeneration");

Console.WriteLine("RunGateStartTogglePolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost : IRunGateStartToggleHost
{
    public bool IsOpen { get; set; }
    public bool[] Flags { get; } = new bool[8];
    public List<string> Events { get; } = [];
    public bool FailRunConfig { get; set; }
    public bool FailDbConfig { get; set; }

    public void SetStart(int tag, bool value)
    {
        if ((uint)tag >= (uint)Flags.Length) throw new ArgumentOutOfRangeException(nameof(tag));
        Flags[tag] = value;
        Events.Add($"set:{tag}:{value}");
    }

    public void GenerateRunGateConfig()
    {
        Events.Add("run-config");
        if (FailRunConfig) throw new ApplicationException("run");
    }

    public void GenerateDbServerConfig()
    {
        Events.Add("db-config");
        if (FailDbConfig) throw new ApplicationException("db");
    }
}
