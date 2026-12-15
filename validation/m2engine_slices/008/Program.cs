using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new TestHost();

// The form population phase must be inert while boOpened is false.
host.IsOpened = false;
Check(!GameConfigIntervalPolicy.ApplyChange(host, GameConfigInterval.Hit, 700), "closed event reports no update");
Check(host.Calls.Count == 0, "closed event exits before shared state/dirty calls");

host.IsOpened = true;
var cases = new (GameConfigInterval Interval, int Input, int Expected)[]
{
    (GameConfigInterval.Hit, -1, 0),
    (GameConfigInterval.MagicHit, 0, 0),
    (GameConfigInterval.Run, 1, 1),
    (GameConfigInterval.Walk, 1999, 1999),
    (GameConfigInterval.Turn, 2000, 2000),
    (GameConfigInterval.DigUp, 2001, 2000)
};
foreach (var item in cases)
{
    int before = host.Calls.Count;
    Check(GameConfigIntervalPolicy.ApplyChange(host, item.Interval, item.Input), $"{item.Interval} accepted while open");
    Check(host.Calls.Count == before + 3, $"{item.Interval} makes exactly three ordered host calls");
    Check(host.Calls[before] == $"set:{item.Interval}:{item.Expected}", $"{item.Interval} constrained value assigned first");
    Check(host.Calls[before + 1] == "send", $"{item.Interval} requests config broadcast second");
    Check(host.Calls[before + 2] == "dirty", $"{item.Interval} calls ModValue/dirty third");
}

// Source handlers do not compare the new value to the current config; repeated events still
// set boSendServerConfig and call ModValue, even if the accepted numeric value is unchanged.
host.Calls.Clear();
GameConfigIntervalPolicy.ApplyChange(host, GameConfigInterval.Hit, 700);
GameConfigIntervalPolicy.ApplyChange(host, GameConfigInterval.Hit, 700);
Check(host.Calls.SequenceEqual(["set:Hit:700", "send", "dirty", "set:Hit:700", "send", "dirty"]),
    "repeated equal values preserve repeated event side effects");

Check(GameConfigIntervalPolicy.MinimumValue == 0 && GameConfigIntervalPolicy.MaximumValue == 2000,
    "DFM range endpoints are exposed as policy constants");
try
{
    GameConfigIntervalPolicy.ApplyChange(host, (GameConfigInterval)99, 20);
    throw new InvalidOperationException("Invalid interval identifier should throw.");
}
catch (ArgumentOutOfRangeException) { }
Console.WriteLine("GameConfig interval policy checks passed.");

sealed class TestHost : IGameConfigIntervalHost
{
    public bool IsOpened { get; set; }
    public List<string> Calls { get; } = new();
    public void SetInterval(GameConfigInterval interval, int value) => Calls.Add($"set:{interval}:{value}");
    public void RequestServerConfig() => Calls.Add("send");
    public void MarkModified() => Calls.Add("dirty");
}
