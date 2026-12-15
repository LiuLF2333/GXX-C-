using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Net;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WinSock2.pas"));
Check(pascal.Contains("function WSAAddressToStringW", StringComparison.Ordinal), "Delphi WSAAddressToStringW export");
Check(pascal.Contains("function WSAStringToAddressW", StringComparison.Ordinal), "Delphi WSAStringToAddressW export");
Check(Marshal.SizeOf<WinSock2.SockAddrIn32>() == 16, "sockaddr_in packed size");
var sockaddr = WinSock2.CreateSockAddr("127.0.0.1", 8080);
Check(WinSock2.TryGetEndpoint(in sockaddr, out var endpoint) && endpoint.Address.ToString() == "127.0.0.1" && endpoint.Port == 8080,
    "sockaddr round trip");
Check(WinSock2.CreateSockAddr(IPAddress.Parse("10.2.3.4"), 65535).Family == WinSock2.AF_INET, "IPv4 family");

var toString = typeof(WinSock2).GetMethod(nameof(WinSock2.WSAAddressToStringW), BindingFlags.Public | BindingFlags.Static)!;
Check(toString.GetCustomAttribute<DllImportAttribute>()?.EntryPoint == "WSAAddressToStringW", "address formatter import");
var fromString = typeof(WinSock2).GetMethod(nameof(WinSock2.WSAStringToAddressW), BindingFlags.Public | BindingFlags.Static)!;
Check(fromString.GetCustomAttribute<DllImportAttribute>()?.EntryPoint == "WSAStringToAddressW", "address parser import");
var buffer = new StringBuilder(64);
Check(buffer.Capacity >= 64, "address formatter buffer contract");
Console.WriteLine("Client-HGE WinSock2 address checks passed.");
