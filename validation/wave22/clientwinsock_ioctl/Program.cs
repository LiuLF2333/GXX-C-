using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge;
static void Check(bool ok,string m){if(!ok)throw new InvalidOperationException("FAILED: "+m);}
var pas=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"WinSock2.pas"));
foreach(var a in new[]{"function WSAGetOverlappedResult","function WSAIoctl","SIO_ADDRESS_LIST_QUERY","SIO_QUERY_TARGET_PNP_HANDLE"})Check(pas.Contains(a,StringComparison.Ordinal),"Delphi anchor "+a);
Check(WinSock2.SIO_ADDRESS_LIST_QUERY==(22u|WinSock2.IOC_WS2|WinSock2.IOC_OUT),"SIO query");
Check(WinSock2.SIO_QUERY_TARGET_PNP_HANDLE==(24u|WinSock2.IOC_WS2|WinSock2.IOC_OUT),"SIO PNP");
var ov=typeof(WinSock2).GetMethod("WSAGetOverlappedResult")!; Check(ov.ReturnType==typeof(bool)&&ov.GetCustomAttribute<DllImportAttribute>()?.EntryPoint=="WSAGetOverlappedResult","overlapped import");
var io=typeof(WinSock2).GetMethod("WSAIoctl")!; Check(io.ReturnType==typeof(int)&&io.GetCustomAttribute<DllImportAttribute>()?.EntryPoint=="WSAIoctl","ioctl import");
Console.WriteLine("Client-HGE WinSock2 ioctl checks passed.");
