using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var previous = new Host("C:\\Program\\", "D:\\Client\\", new Ini());
var changed = new Host("C:\\Program\\", "D:\\Selected\\", new Ini());
SaveAfterClientPathSelection(previous, changed);
Check(changed.Events.SequenceEqual(new[]
{
    "create:C:\\Program\\UpdateServer.ini",
    "write:Setup:MirClientPath:D:\\Selected\\",
    "dispose"
}), "the post-selection call persists the newly selected path using Method_7EC020 order");
Check(previous.Events.Count == 0, "the prior application configuration is not persisted");

var noSeparator = new Host("C:\\Program", "D:\\Client", new Ini());
UpdateServerClientPathPersistence.Save(noSeparator);
Check(noSeparator.Events[0] == "create:C:\\ProgramUpdateServer.ini",
    "path assembly is literal concatenation, not Path.Combine or delimiter insertion");

var createFailure = new Host("app", "path", new Ini(createThrows: true));
TryFailure(() => UpdateServerClientPathPersistence.Save(createFailure), "create");
Check(createFailure.Events.SequenceEqual(new[] { "create:appUpdateServer.ini" }),
    "Create happens before the try/finally scope, so failed construction cannot dispose an absent object");

var writeFailure = new Host("app/", "path", new Ini(writeThrows: true));
TryFailure(() => UpdateServerClientPathPersistence.Save(writeFailure), "write");
Check(writeFailure.Events.SequenceEqual(new[]
{
    "create:app/UpdateServer.ini", "write:Setup:MirClientPath:path", "dispose"
}), "write failure propagates after finally attempts disposal");

var disposeFailure = new Host("app/", "path", new Ini(disposeThrows: true));
TryFailure(() => UpdateServerClientPathPersistence.Save(disposeFailure), "dispose");
Check(disposeFailure.Events.SequenceEqual(new[]
{
    "create:app/UpdateServer.ini", "write:Setup:MirClientPath:path", "dispose"
}), "dispose failure propagates out of finally");

Console.WriteLine("Method_7EC020 exact-handler differential checks passed.");

static void SaveAfterClientPathSelection(IUpdateServerClientPathHost prior, IUpdateServerClientPathHost selected)
{
    // Decompiled FormCreate calls Method_7EC020 immediately after assigning g_Config.MirClientPath.
    _ = prior;
    UpdateServerClientPathPersistence.Save(selected);
}

static void TryFailure(Action action, string expected)
{
    try { action(); }
    catch (InvalidOperationException e) when (e.Message == expected) { return; }
    throw new InvalidOperationException($"Expected {expected} failure");
}

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class Host(string applicationPath, string mirClientPath, Ini ini) : IUpdateServerClientPathHost
{
    public string ApplicationPath { get; } = applicationPath;
    public string MirClientPath { get; } = mirClientPath;
    public List<string> Events { get; } = new();
    public IUpdateServerClientPathIni CreateIni(string fileName)
    {
        Events.Add("create:" + fileName);
        if (ini.CreateThrows) throw new InvalidOperationException("create");
        ini.Events = Events;
        return ini;
    }
}

sealed class Ini(bool createThrows = false, bool writeThrows = false, bool disposeThrows = false) : IUpdateServerClientPathIni
{
    public List<string> Events { get; set; } = new();
    public bool CreateThrows { get; } = createThrows;
    public bool WriteThrows { get; } = writeThrows;
    public bool DisposeThrows { get; } = disposeThrows;
    public void WriteString(string section, string key, string value)
    {
        Events.Add($"write:{section}:{key}:{value}");
        if (WriteThrows) throw new InvalidOperationException("write");
    }
    public void Dispose()
    {
        Events.Add("dispose");
        if (DisposeThrows) throw new InvalidOperationException("dispose");
    }
}
