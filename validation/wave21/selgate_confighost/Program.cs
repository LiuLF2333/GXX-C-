using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.SelGate;

sealed class Ini : ISelGateIniFile
{
    readonly Dictionary<(string,string),string> Values = new();
    public int Writes;
    public string ReadString(string s,string k,string d) => Values.TryGetValue((s,k),out var v) ? v : d;
    public void WriteString(string s,string k,string v){ Values[(s,k)] = v; Writes++; }
    public int ReadInteger(string s,string k,int d) => int.TryParse(ReadString(s,k,""),out var v) ? v : d;
    public void WriteInteger(string s,string k,int v) => WriteString(s,k,v.ToString());
    public bool ReadBool(string s,string k,bool d) => int.TryParse(ReadString(s,k,""),out var v) ? v != 0 : d;
    public void WriteBool(string s,string k,bool v) => WriteString(s,k,v ? "1" : "0");
    public double ReadFloat(string s,string k,double d) => double.TryParse(ReadString(s,k,""),out var v) ? v : d;
    public void WriteFloat(string s,string k,double v) => WriteString(s,k,v.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public void Dispose() { }
}
sealed class Storage : IIpAddrFilterStorage
{
    readonly Dictionary<string,List<string>> Files = new(StringComparer.OrdinalIgnoreCase);
    public bool Exists(string f) => Files.ContainsKey(f);
    public IReadOnlyList<string> ReadLines(string f) => Files.TryGetValue(f,out var x) ? x : Array.Empty<string>();
    public void WriteLines(string f,IReadOnlyList<string> lines) => Files[f] = new List<string>(lines);
}
static class Program
{
    static void Main()
    {
        var ini = new Ini(); var storage = new Storage();
        using var host = new SelGateConfigHost(ini, storage, "ip.txt", "area.txt");
        host.Load();
        if (!storage.Exists("ip.txt") || !storage.Exists("area.txt")) throw new Exception("block lists not initialized");
        host.Config.Title = "测试"; host.Filter.AddToBlockIpList("1.2.3.4"); host.Save(0);
        if (!storage.ReadLines("ip.txt").Contains("1.2.3.4")) throw new Exception("block list not saved");
        if (ini.ReadString("Strings", "Title", "") != "测试") throw new Exception("config not saved");
        VerifyDefaultStorageUsesProcessAcp();
        Console.WriteLine("SelGate config host checks passed");
    }

    private static void VerifyDefaultStorageUsesProcessAcp()
    {
        if (!OperatingSystem.IsWindows()) return;
        string path = Path.Combine(Path.GetTempPath(), "selgate-acp-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            var storage = new FileIpAddrFilterStorage();
            storage.WriteLines(path, new[] { "中文" });
            byte[] actual = File.ReadAllBytes(path);
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            Encoding acp = Encoding.GetEncoding(checked((int)GetACP()));
            byte[] expected = acp.GetBytes("中文");
            if (actual.Length < expected.Length || !actual.AsSpan(0, expected.Length).SequenceEqual(expected))
                throw new Exception("default SelGate block-list storage is not process ACP");
            if (!storage.ReadLines(path).SequenceEqual(new[] { "中文" }))
                throw new Exception("default SelGate block-list storage round-trip failed");
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
