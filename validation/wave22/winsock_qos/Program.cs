using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string pascalPath = Path.Combine(AppContext.BaseDirectory, "WinSock2.pas");
Check(File.Exists(pascalPath), "WinSock2.pas source fixture exists");
string pascal = File.ReadAllText(pascalPath);
Check(pascal.Contains("TFlowSpec = packed record", StringComparison.Ordinal), "Delphi FLOWSPEC anchor");
Check(pascal.Contains("QOS = packed record", StringComparison.Ordinal), "Delphi QOS anchor");
Check(pascal.Contains("WSABUF = packed record", StringComparison.Ordinal), "Delphi WSABUF anchor");

Check(Marshal.SizeOf<WinSock2.WsaBuf>() == 4 + IntPtr.Size, "WSABUF pointer-sized layout");
Check(Marshal.SizeOf<WinSock2.FlowSpec>() == 32, "FLOWSPEC packed size");
Check(Marshal.OffsetOf<WinSock2.FlowSpec>(nameof(WinSock2.FlowSpec.ServiceType)).ToInt32() == 20, "FLOWSPEC ServiceType offset");
Check(Marshal.SizeOf<WinSock2.Qos>() == 64 + 4 + IntPtr.Size, "QOS packed size");
Check(Marshal.OffsetOf<WinSock2.Qos>(nameof(WinSock2.Qos.ProviderSpecific)).ToInt32() == 64, "QOS provider buffer offset");
Check(WinSock2.SERVICETYPE_NOTRAFFIC == 0 && WinSock2.SERVICETYPE_NOCHANGE == 6 &&
      WinSock2.SERVICE_IMMEDIATE_TRAFFIC_CONTROL == 0x80000000u, "service type constants");

Console.WriteLine("Client-HGE WinSock2 QOS layout checks passed.");
