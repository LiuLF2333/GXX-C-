using GameOfGeeM2.CSharp.GameCenter;

sealed class ProbeIni : IGameCenterMainIni, IGameCenterSectionKeyReader
{
    readonly Dictionary<(string,string), string> values = new();
    readonly Dictionary<string, string[]> keys = new(StringComparer.OrdinalIgnoreCase);
    public int ReadInteger(string s,string k,int d) => int.TryParse(ReadString(s,k,""),out var v) ? v : d;
    public bool ReadBool(string s,string k,bool d) => ReadInteger(s,k,d?1:0)!=0;
    public string ReadString(string s,string k,string d) => values.TryGetValue((s,k),out var v)?v:d;
    public IReadOnlyList<string> ReadSections() => values.Keys.Select(x=>x.Item1).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public void WriteInteger(string s,string k,int v)=>WriteString(s,k,v.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public void WriteBool(string s,string k,bool v)=>WriteInteger(s,k,v?1:0);
    public void WriteString(string s,string k,string v){values[(s,k)]=v;}
    public IReadOnlyList<string> ReadSectionKeys(string section)=>keys.TryGetValue(section,out var k)?k:Array.Empty<string>();
    public void SetKeys(string section,params string[] k)=>keys[section]=k;
}

static class Program
{
    public static void Main()
    {
        var config = new GameCenterConfig { SqliteDbName = @"D:\Old\Mud2\DB\a.db" };
        var main = new ProbeIni(); main.SetKeys("ClearServer", "MyGetTxt", "MyGetFile");
        main.WriteString("ClearServer", "MyGetTxt", @"D:\Old\Logs");
        main.WriteString("ClearServer", "MyGetFile", @"D:\Other\keep.txt");
        var opened = new Dictionary<string, ProbeIni>(StringComparer.OrdinalIgnoreCase);
        ProbeIni Open(string path) { var p = new ProbeIni(); opened[path]=p; return p; }
        GameCenterPathSetupPolicy.Apply(config, main, @"D:\Old\", @"C:\Game\", p => true, Open);
        if (config.SqliteDbName != @"C:\Game\Mud2\DB\a.db") throw new Exception("sqlite path was not replaced");
        if (main.ReadString("ClearServer", "MyGetTxt", "") != @"C:\Game\Logs") throw new Exception("ClearServer replacement failed");
        if (main.ReadString("ClearServer", "MyGetFile", "") != @"D:\Other\keep.txt") throw new Exception("unmatched ClearServer path changed");
        Console.WriteLine("GameCenter path setup checks passed");
    }
}
