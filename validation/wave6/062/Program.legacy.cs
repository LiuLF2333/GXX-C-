using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost { IsInitialized = false };
RobotManagerRunPolicy.Run(host);
Check(host.Events.Count == 0, "uninitialized manager returns before lock or enumeration");

host = new FakeHost { IsInitialized = true, Present = [true, false, true] };
RobotManagerRunPolicy.Run(host);
Check(host.Events.SequenceEqual(["lock", "count:3", "has:0", "run:0", "has:1", "has:2", "run:2", "unlock"]),
    "initialized run locks and visits object entries in list order");

host = new FakeHost { IsInitialized = true, Present = [true, true, true] };
host.OnRun = index => { if (index == 0) host.IsInitialized = false; };
RobotManagerRunPolicy.Run(host);
Check(host.Events.SequenceEqual(["lock", "count:3", "has:0", "run:0", "unlock"]),
    "initialization is rechecked before each subsequent entry");

host = new FakeHost { IsInitialized = true, Present = [true, true] };
host.OnRun = _ => throw new InvalidOperationException("robot failed");
RobotManagerRunPolicy.Run(host);
Check(host.Events.SequenceEqual(["lock", "count:2", "has:0", "run:0",
    $"log:{RobotManagerRunPolicy.ExceptionMessage}", "log:robot failed", "unlock"]),
    "one robot failure logs the prefix and exception, then releases the list lock");

host = new FakeHost { IsInitialized = true };
host.OnCount = () => throw new InvalidOperationException("count failed");
RobotManagerRunPolicy.Run(host);
Check(host.Events.SequenceEqual(["lock", "count:0", $"log:{RobotManagerRunPolicy.ExceptionMessage}", "log:count failed", "unlock"]),
    "count failure is handled by the same exception branch and still unlocks");

Console.WriteLine("RobotManagerRunPolicy checks passed.");

sealed class FakeHost : IRobotManagerRunHost
{
    public bool IsInitialized { get; set; }
    public bool[] Present { get; set; } = [];
    public List<string> Events { get; } = [];
    public Action<int>? OnRun { get; set; }
    public Action? OnCount { get; set; }
    public int Count { get { Events.Add("count:" + Present.Length); OnCount?.Invoke(); return Present.Length; } }
    public void Lock() => Events.Add("lock");
    public void Unlock() => Events.Add("unlock");
    public bool HasRobotAt(int index) { Events.Add($"has:{index}"); return Present[index]; }
    public void RunRobotAt(int index) { Events.Add($"run:{index}"); OnRun?.Invoke(index); }
    public void MainOutMessage(string message) => Events.Add("log:" + message);
}
