using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.GameCenter;

if (Marshal.SizeOf<InstanceInfo>() != (IntPtr.Size == 8 ? 12 : 8))
    throw new Exception("packed instance record layout mismatch");

var platform = new FakePlatform();
using (var first = new CheckPrevious(platform))
{
    if (first.RestoreIfRunning((nint)100, applicationPath: @"C:\apps\Game.exe"))
        throw new Exception("first process should continue");
    if (platform.Read().PreviousHandle != (nint)100 || platform.Read().RunCounter != 1)
        throw new Exception("first process initialization");
}
if (platform.Read().RunCounter != 0) throw new Exception("shutdown must decrement one slot");

var platform2 = new FakePlatform();
using (var first = new CheckPrevious(platform2))
{
    if (first.RestoreIfRunning((nint)200, maxInstances: 2, applicationPath: @"C:\apps\Game.exe"))
        throw new Exception("first process should run");
    using (var second = new CheckPrevious(platform2))
    {
        if (second.RestoreIfRunning((nint)300, maxInstances: 2, applicationPath: @"C:\apps\Game.exe"))
            throw new Exception("second process should fit under limit");
        var state = platform2.Read();
        if (state.RunCounter != 2 || state.PreviousHandle != (nint)300)
            throw new Exception("multi-instance update");
    }
    if (platform2.Read().RunCounter != 1) throw new Exception("secondary shutdown decrement");

    using var third = new CheckPrevious(platform2);
    if (!third.RestoreIfRunning((nint)400, maxInstances: 1, applicationPath: @"C:\apps\Game.exe"))
        throw new Exception("limit should trigger previous-window activation");
    if (platform2.RestoreCount != 1 || platform2.ForegroundCount != 1)
        throw new Exception("previous window focus");
}

Console.WriteLine("CheckPrevious boundary smoke passed");

sealed class FakePlatform : IInstanceMappingPlatform
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, InstanceInfo> State = new(StringComparer.Ordinal);
    private string? _lastName;
    public int RestoreCount { get; private set; }
    public int ForegroundCount { get; private set; }
    public InstanceInfo Read() { lock (Gate) return State[_lastName!]; }

    public IInstanceMapping CreateOrOpen(string name, int byteLength, out bool alreadyExists)
    {
        lock (Gate)
        {
            _lastName = name;
            alreadyExists = State.ContainsKey(name);
            if (!alreadyExists) State.Add(name, default);
            return new FakeMapping(name);
        }
    }

    public IInstanceMapping? Open(string name, int byteLength)
    {
        lock (Gate)
        {
            _lastName = name;
            return State.ContainsKey(name) ? new FakeMapping(name) : null;
        }
    }

    public bool IsIconic(nint windowHandle) => true;
    public void Restore(nint windowHandle) => RestoreCount++;
    public void SetForeground(nint windowHandle) => ForegroundCount++;

    private sealed class FakeMapping(string name) : IInstanceMapping
    {
        public InstanceInfo Read() { lock (Gate) return State[name]; }
        public void Write(InstanceInfo info) { lock (Gate) State[name] = info; }
        public void Dispose() { }
    }
}
