using GameOfGeeM2.CSharp.DBServer;

var host = new FakeHost();
host.Files.Add(@"C:\DB\PlugList.txt");
host.Lines.AddRange([" ; comment", "  ", "missing.dll", "valid.dll", "partial.dll", "valid.dll"]);
host.Files.Add(@"C:\DB\missing.dll"); // file exists but LoadLibrary fails
host.Files.Add(@"C:\DB\valid.dll");
host.Files.Add(@"C:\DB\partial.dll");
host.LoadResults[@"C:\DB\missing.dll"] = 32;
host.LoadResults[@"C:\DB\valid.dll"] = 101;
host.LoadResults[@"C:\DB\partial.dll"] = 102;
host.MissingExports.Add((102, "Convert"));

using (var manager = new TPlugInManage(@"C:\DB\", host))
{
    manager.LoadPlugIn();
    Assert(manager.PlugList.Count == 2, "only complete libraries are retained; repeated entries remain repeated");
    Assert(manager.PlugList[0].DllName == @"C:\DB\valid.dll", "paths use literal base-path concatenation");
    Assert(manager.PlugList[0].Description == string.Empty, "unused sDesc remains empty");
    Assert(host.Freed.SequenceEqual([102]), "incomplete plugin unloads immediately");
    string[] expectedExports = ["OldVersion", "NewVersion", "OldVersionSize", "NewVersionSize", "Convert"];
    Assert(host.RequestedExports.Count == 15 && host.RequestedExports.Chunk(5).All(group => group.SequenceEqual(expectedExports)), "all five exports are queried in source order for each loaded library");
    Assert(manager.PlugList[0].OldVersion() == 0x2024 && manager.PlugList[0].NewVersionSize() == 4096, "typed stdcall callbacks retained");
    nint oldData = 0x1234, newData = 0x5678;
    manager.PlugList[0].Convert(oldData, newData);
    Assert(host.LastConvert == (oldData, newData), "Convert pointer arguments forwarded unchanged");
    manager.UnLoadPlugIn();
    Assert(manager.PlugList.Count == 0 && host.Freed.SequenceEqual([102, 101, 101]), "unload frees each module then clears list");
    manager.UnLoadPlugIn();
    Assert(host.Freed.Count == 3, "empty unload is a no-op");
}

host = new FakeHost();
using (var manager = new TPlugInManage(@"D:\None\", host)) manager.LoadPlugIn();
Assert(host.LinesRead == 0, "missing PlugList.txt is a no-op");

host = new FakeHost();
host.Files.Add(@"X:\DB\PlugList.txt");
host.Lines.Add("broken.dll");
host.Files.Add(@"X:\DB\broken.dll");
host.LoadResults[@"X:\DB\broken.dll"] = 0; // source rejects handles <= 32
using (var manager = new TPlugInManage(@"X:\DB\", host)) manager.LoadPlugIn();
Assert(host.RequestedExports.Count == 0 && host.Freed.Count == 0, "failed LoadLibrary result is ignored");

host = new FakeHost();
host.Files.Add(@"N:\DB\PlugList.txt");
string nonBreakingSpaceEntry = "\u00a0plugin.dll\u00a0";
string nonBreakingSpacePath = @"N:\DB\" + nonBreakingSpaceEntry;
host.Lines.Add(nonBreakingSpaceEntry);
host.Files.Add(nonBreakingSpacePath);
host.LoadResults[nonBreakingSpacePath] = 103;
using (var manager = new TPlugInManage(@"N:\DB\", host))
{
    manager.LoadPlugIn();
    Assert(manager.PlugList.Count == 1 && manager.PlugList[0].DllName == nonBreakingSpacePath,
        "Delphi Trim preserves NBSP around a plugin path");
}

Console.WriteLine("Plugin loader checks passed: source paths/order, Delphi whitespace, required exports, failed/partial library cleanup, callback lifetime and unload.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IPluginLibraryHost
{
    public HashSet<string> Files { get; } = new(StringComparer.Ordinal);
    public List<string> Lines { get; } = new();
    public Dictionary<string, nint> LoadResults { get; } = new(StringComparer.Ordinal);
    public HashSet<(nint Module, string Export)> MissingExports { get; } = new();
    public List<nint> Freed { get; } = new();
    public List<string> RequestedExports { get; } = new();
    public int LinesRead { get; private set; }
    public (nint OldData, nint NewData)? LastConvert { get; private set; }

    public bool FileExists(string path) => Files.Contains(path);
    public IEnumerable<string> ReadPlugList(string path) { LinesRead++; return Lines; }
    public nint LoadLibrary(string path) => LoadResults.GetValueOrDefault(path);

    public TDelegate? GetProcAddress<TDelegate>(nint module, string exportName) where TDelegate : Delegate
    {
        RequestedExports.Add(exportName);
        if (MissingExports.Contains((module, exportName))) return null;
        Delegate callback = exportName switch
        {
            "OldVersion" => (TFunctionValue)(() => 0x2024),
            "NewVersion" => (TFunctionValue)(() => 0x2025),
            "OldVersionSize" => (TFunctionValue)(() => 2048),
            "NewVersionSize" => (TFunctionValue)(() => 4096),
            "Convert" => (TConvert)((oldPointer, newPointer) => LastConvert = (oldPointer, newPointer)),
            _ => throw new InvalidOperationException($"Unexpected export {exportName}.")
        };
        return (TDelegate)callback;
    }

    public void FreeLibrary(nint module) => Freed.Add(module);
}
