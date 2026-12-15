using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException("FAILED: " + message);
}

var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WinSock2.pas"));
Check(source.Contains("function WSAEventSelect", StringComparison.Ordinal), "Delphi source includes WSA event API");
Check(WinSock2.MAX_PROTOCOL_CHAIN == 7 && WinSock2.WSAPROTOCOL_LEN == 255, "protocol constants match source");
Check(WinSock2.WSAELOOP == 10062 && WinSock2.WSAEREMOTE == 10071 && WinSock2.WSANOTINITIALISED == 10093,
    "extended socket errors match WinSock2.pas");
Check(WinSock2.WSAHOST_NOT_FOUND == 11001 && WinSock2.WSA_QOS_RESERVED_PETYPE == 11031,
    "resolver and QoS errors match WinSock2.pas");
Check(WinSock2.WSA_IO_PENDING == 997 && WinSock2.WSA_WAIT_TIMEOUT == 258 && WinSock2.WSA_WAIT_FAILED == 0xFFFFFFFF,
    "overlapped wait constants match WinSock2.pas/WinBase");
Check(WinSock2.EWOULDBLOCK == WinSock2.WSAEWOULDBLOCK && WinSock2.ETIMEDOUT == WinSock2.WSAETIMEDOUT,
    "Berkeley error aliases match source");
Check(WinSock2.SG_UNCONSTRAINED_GROUP == 1 && WinSock2.SG_CONSTRAINED_GROUP == 2, "socket group constants match source");
var events = WinSock2.WsaNetworkEvents.Create();
Check(events.ErrorCode is { Length: WinSock2.FD_MAX_EVENTS }, "network event error array has eight entries");
Check(Marshal.SizeOf<WinSock2.WsaNetworkEvents>() == sizeof(int) * (1 + WinSock2.FD_MAX_EVENTS), "network event packed layout");
Check(source.Contains("function WSAAccept", StringComparison.Ordinal) &&
      source.Contains("function WSAConnect", StringComparison.Ordinal) &&
      source.Contains("function WSARecv", StringComparison.Ordinal) &&
      source.Contains("function WSASend", StringComparison.Ordinal),
    "Delphi source includes Winsock 2 data-path APIs");

(string Name, Type ReturnType, Type[] Parameters)[] imports =
[
    ("gethostbyaddr", typeof(IntPtr), [typeof(IntPtr), typeof(int), typeof(int)]),
    ("__WSAFDIsSet", typeof(int), [typeof(IntPtr), typeof(WinSock2.LegacyFdSet32).MakeByRefType()]),
    ("WSACreateEvent", typeof(IntPtr), Type.EmptyTypes),
    ("WSAEventSelect", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(int)]),
    ("WSAEnumNetworkEvents", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(IntPtr)]),
    ("WSASocketW", typeof(IntPtr), [typeof(int), typeof(int), typeof(int), typeof(IntPtr), typeof(uint), typeof(uint)]),
    ("WSAAccept", typeof(IntPtr), [typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(uint)]),
    ("WSAConnect", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(int), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr)]),
    ("WSARecv", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr)]),
    ("WSASend", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(IntPtr)])
    ,("WSARecvFrom", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr)])
    ,("WSASendTo", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(int), typeof(IntPtr), typeof(IntPtr)])
    ,("WSARecvDisconnect", typeof(int), [typeof(IntPtr), typeof(IntPtr)])
    ,("WSASendDisconnect", typeof(int), [typeof(IntPtr), typeof(IntPtr)])
    ,("WSAJoinLeaf", typeof(IntPtr), [typeof(IntPtr), typeof(IntPtr), typeof(int), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(uint)])
    ,("WSADuplicateSocketW", typeof(int), [typeof(IntPtr), typeof(uint), typeof(IntPtr)])
    ,("WSAEnumProtocolsW", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(IntPtr)])
];
foreach (var item in imports)
{
    var method = typeof(WinSock2).GetMethod(item.Name, BindingFlags.Public | BindingFlags.Static)
        ?? throw new InvalidOperationException("Missing import " + item.Name);
    Check(method.ReturnType == item.ReturnType && method.GetParameters().Select(p => p.ParameterType).SequenceEqual(item.Parameters), "signature " + item.Name);
    var dll = method.GetCustomAttribute<DllImportAttribute>();
    Check(dll is not null && dll.Value == WinSock2.WINSOCK2_DLL && dll.ExactSpelling, "dll mapping " + item.Name);
    Check(string.Equals(dll!.EntryPoint ?? item.Name, item.Name, StringComparison.Ordinal), "entrypoint " + item.Name);
}
var set = WinSock2.LegacyFdSet32.Create();
WinSock2.FD_SET(7, ref set);
Check(WinSock2.FD_ISSET(7, in set), "fd set helper remains usable");

var legacySource = new string[]
{
    "WSAIsBlocking", "WSAUnhookBlockingHook", "WSASetBlockingHook",
    "WSACancelBlockingCall", "WSAAsyncGetServByName", "WSAAsyncGetServByPort",
    "WSAAsyncGetProtoByName", "WSAAsyncGetProtoByNumber", "WSAAsyncGetHostByName",
    "WSAAsyncGetHostByAddr", "WSACancelAsyncRequest"
};
foreach (var name in legacySource)
{
    Check(source.Contains($"function {name}", StringComparison.Ordinal), $"Delphi source includes {name}");
    var method = typeof(WinSock2).GetMethod(name, BindingFlags.Public | BindingFlags.Static)
        ?? throw new InvalidOperationException("Missing legacy import " + name);
    var dll = method.GetCustomAttribute<DllImportAttribute>();
    Check(dll is not null && dll.Value == WinSock2.WINSOCK2_DLL && dll.ExactSpelling,
        "legacy import maps to ws2_32.dll: " + name);
    Check(string.Equals(dll!.EntryPoint ?? name, name, StringComparison.Ordinal),
        "legacy import entry point: " + name);
}
Check(typeof(WinSock2).GetMethod("WSAIsBlocking")!.ReturnType == typeof(bool), "WSAIsBlocking BOOL mapping");
Check(typeof(WinSock2).GetMethod("WSASetBlockingHook")!.ReturnType == typeof(IntPtr), "blocking hook pointer mapping");
Console.WriteLine("Client-HGE WinSock2 extension checks passed.");
