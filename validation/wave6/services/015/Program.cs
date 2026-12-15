using GameOfGeeM2.CSharp.Launcher.RecoveredSlices;

var host = new FakeHost();
Check(LauncherFileSizePolicy.GetFileSize("missing.dat", host) == 0, "missing file reports zero");
Check(host.Events.SequenceEqual(["exists:missing.dat"]), "missing file is not opened");

host.Events.Clear();
host.Exists = true;
host.Stream = new TrackingStream(12_345);
Check(LauncherFileSizePolicy.GetFileSize("client.dat", host) == 12_345, "existing file returns 64-bit stream size");
Check(host.Events.SequenceEqual(["exists:client.dat", "open-shared:client.dat"]), "existence check precedes shared-read open");
Check(host.Stream.Disposed, "stream is disposed after reading size");

host.Events.Clear();
host.Stream = new TrackingStream(8);
host.OpenFailure = new IOException("sharing/open failure");
bool propagated = false;
try { LauncherFileSizePolicy.GetFileSize("race.dat", host); }
catch (IOException exception) when (exception.Message == "sharing/open failure") { propagated = true; }
Check(propagated, "open failure propagates unchanged after existence check");
Check(host.Events.SequenceEqual(["exists:race.dat", "open-shared:race.dat"]), "failed open follows existence probe");

Console.WriteLine("LauncherFileSizePolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : ILauncherFileSizeHost
{
    public bool Exists { get; set; }
    public TrackingStream Stream { get; set; } = new(0);
    public Exception? OpenFailure { get; set; }
    public List<string> Events { get; } = [];

    public bool FileExists(string fileName)
    {
        Events.Add($"exists:{fileName}");
        return Exists;
    }

    public Stream OpenReadShared(string fileName)
    {
        Events.Add($"open-shared:{fileName}");
        if (OpenFailure is not null) throw OpenFailure;
        return Stream;
    }
}

sealed class TrackingStream(long length) : MemoryStream(new byte[checked((int)length)])
{
    public bool Disposed { get; private set; }
    protected override void Dispose(bool disposing)
    {
        Disposed = true;
        base.Dispose(disposing);
    }
}
