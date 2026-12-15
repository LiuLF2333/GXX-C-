using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

var host = new RecordingHost { IsOpen = false };
RunGateStartTogglePolicy.OnClick(host, 0, true);
Check(host.Events.Count == 0, "closed form is a strict no-op");

host.IsOpen = true;
RunGateStartTogglePolicy.OnClick(host, 2, true);
Check(host.Flags[2], "checked value is assigned to the indexed RunGate flag");
Check(host.Events.SequenceEqual(new[] { "set:2:True", "run-config", "db-config" }),
    "open click performs only assignment and config generation in Delphi source order");

host.Events.Clear();
host.FailRunConfig = true;
try
{
    RunGateStartTogglePolicy.OnClick(host, 1, false);
    throw new InvalidOperationException("expected generator exception");
}
catch (ApplicationException ex) when (ex.Message == "run") { }
Check(!host.Flags[1], "flag assignment remains after RunGate generation throws");
Check(host.Events.SequenceEqual(new[] { "set:1:False", "run-config" }),
    "RunGate failure propagates and prevents DBServer generation");

host.FailRunConfig = false;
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
    "DB config generation follows RunGate generation and propagates errors");

host.FailDbConfig = false;
host.Events.Clear();
try
{
    RunGateStartTogglePolicy.OnClick(host, 8, true);
    throw new InvalidOperationException("expected indexed assignment exception");
}
catch (ArgumentOutOfRangeException ex) when (ex.ParamName == "tag") { }
Check(host.Events.SequenceEqual(new[] { "set:8:True" }),
    "invalid index fails at assignment before either config is generated");

Console.WriteLine("RunGateStartTogglePolicy wave28 checks passed.");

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
        Events.Add($"set:{tag}:{value}");
        if ((uint)tag >= (uint)Flags.Length) throw new ArgumentOutOfRangeException(nameof(tag));
        Flags[tag] = value;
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
