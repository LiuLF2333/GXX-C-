using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WinSock2.pas"));
foreach (var anchor in new[] { "LUP_RETURN_ALL", "WSALookupServiceBeginW", "WSALookupServiceNextW", "WSAEnumNameSpaceProvidersW", "WSASetServiceW" })
    Check(source.Contains(anchor, StringComparison.Ordinal), "Delphi source anchor " + anchor);
Check(WinSock2ServiceDiscovery.LUP_RETURN_ALL == 0x0FF0 && WinSock2ServiceDiscovery.LUP_RES_SERVICE == 0x8000, "lookup flags");
Check(WinSock2ServiceDiscovery.RNRSERVICE_REGISTER == 0 && WinSock2ServiceDiscovery.COMP_NOTLESS == 1, "service enums");
Check(Marshal.SizeOf<WinSock2ServiceDiscovery.WsaVersion>() == 8, "WSAVersion packed size");
Check(Marshal.SizeOf<WinSock2ServiceDiscovery.WsaQuerySetW>() == 10 * IntPtr.Size + 5 * sizeof(uint), "WSAQuerySetW pointer/field layout");

var expected = new Dictionary<string, Type>
{
    ["WSALookupServiceBeginW"] = typeof(int), ["WSALookupServiceNextW"] = typeof(int), ["WSALookupServiceEnd"] = typeof(int),
    ["WSAInstallServiceClassW"] = typeof(int), ["WSARemoveServiceClass"] = typeof(int),
    ["WSAGetServiceClassInfoW"] = typeof(int), ["WSAEnumNameSpaceProvidersW"] = typeof(int),
    ["WSAGetServiceClassNameByClassIdW"] = typeof(int), ["WSASetServiceW"] = typeof(int)
};
foreach (var pair in expected)
{
    var method = typeof(WinSock2ServiceDiscovery).GetMethod(pair.Key, BindingFlags.Public | BindingFlags.Static);
    Check(method is not null && method.ReturnType == pair.Value, "managed service import " + pair.Key);
    var dll = method!.GetCustomAttribute<DllImportAttribute>();
    Check(dll is not null && dll.Value == WinSock2.WINSOCK2_DLL && dll.ExactSpelling && dll.EntryPoint == pair.Key, "WinSock export " + pair.Key);
}
Console.WriteLine("Client-HGE WinSock2 service discovery checks passed.");
