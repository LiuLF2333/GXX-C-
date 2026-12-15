using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var trace = new List<string>();
var host = new PathHost(trace);
UpdateServerClientPathPersistence.Save(host);
Check(trace.SequenceEqual(new[]
{
    "create:AppPathUpdateServer.ini", "write:Setup:MirClientPath:C:\\Mir", "dispose"
}), "writes the raw concatenated path and always disposes the INI");

trace.Clear();
host.ThrowOnWrite = true;
try { UpdateServerClientPathPersistence.Save(host); throw new Exception("expected write failure"); }
catch (IOException) { }
Check(trace.Last() == "dispose", "write failure still disposes the INI");
Console.WriteLine("Wave7/030 persistence checks passed.");

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

sealed class PathHost(List<string> trace) : IUpdateServerClientPathHost
{
    public string ApplicationPath => "AppPath";
    public string MirClientPath => "C:\\Mir";
    public bool ThrowOnWrite { get; set; }
    public IUpdateServerClientPathIni CreateIni(string fileName)
    {
        trace.Add("create:" + fileName);
        return new Ini(this, trace);
    }
    private sealed class Ini(PathHost owner, List<string> trace) : IUpdateServerClientPathIni
    {
        public void WriteString(string section, string key, string value)
        {
            trace.Add($"write:{section}:{key}:{value}");
            if (owner.ThrowOnWrite) throw new IOException("write");
        }
        public void Dispose() => trace.Add("dispose");
    }
}
