using System.Buffers.Binary;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.MicroServer;

string[] cases =
[
    "192.168.1.5",
    "127.1",
    "192.168.1.5 ",
    "192.168.1.5 extra",
    "192.168 .1.5",
    "192.168.1 .5",
    " 192.168.1.5",
    "192.168.1.5\t",
    "255.255.255.255",
];

foreach (string address in cases)
{
    uint native = NativeInetAddr(address);
    bool nativeValid = native != uint.MaxValue;
    bool portValid = IpFilter.TryIpToValue(address, out uint port);
    uint nativeHostOrder = BinaryPrimitives.ReverseEndianness(native);
    Check(portValid == nativeValid && (!portValid || port == nativeHostOrder),
        $"port matches Winsock inet_addr/ntohl for {Display(address)}: native={nativeValid}/{nativeHostOrder:X8}, port={portValid}/{port:X8}");
}

var files = new MemoryFiles();
files.Lines = ["192.168.1.5 extra", "192.168.1.6 # note", " 192.168.1.7"];
var filter = new IpFilter(files);
filter.LoadIps("unused");
Check(filter.IpFilterCount == 3, "line trimming precedes Winsock parsing, which accepts trailing text");
Check(!filter.Accept("192.168.1.5") && !filter.Accept("192.168.1.6") && !filter.Accept("192.168.1.7"),
    "loaded entries use Delphi Trim before the same Winsock parser as connection addresses");

Console.WriteLine("uIpFilter Winsock inet_addr whitespace checks passed.");

static uint NativeInetAddr(string address) => NativeWinsock.InetAddr(address);

static string Display(string value) => value.Replace("\t", "<TAB>", StringComparison.Ordinal);

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class MemoryFiles : IIpFilterFileSource
{
    public IReadOnlyList<string> Lines { get; set; } = [];
    public bool Exists(string path) => path.EndsWith(IpFilter.IpFilterFileName, StringComparison.Ordinal);
    public IReadOnlyList<string> ReadLines(string path) => Lines;
}

static class NativeWinsock
{
    [DllImport("ws2_32.dll", EntryPoint = "inet_addr", CharSet = CharSet.Ansi)]
    internal static extern uint InetAddr(string address);
}
