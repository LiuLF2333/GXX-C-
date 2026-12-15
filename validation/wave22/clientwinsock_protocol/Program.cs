using GameOfGeeM2.CSharp.ClientHge;
static void Check(bool ok,string m){if(!ok)throw new InvalidOperationException(m);}
var p=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"WinSock2.pas"));
Check(p.Contains("PFL_MULTIPLE_PROTO_ENTRIES = $00000001"),"source PFL anchor");
Check(WinSock2.PFL_MULTIPLE_PROTO_ENTRIES==1 && WinSock2.PFL_RECOMMENDED_PROTO_ENTRY==2 && WinSock2.PFL_HIDDEN==4 && WinSock2.PFL_MATCHES_PROTOCOL_ZERO==8,"protocol flags");
Check(WinSock2.WSA_FLAG_OVERLAPPED==1 && WinSock2.WSA_FLAG_MULTIPOINT_C_ROOT==2 && WinSock2.WSA_FLAG_MULTIPOINT_C_LEAF==4 && WinSock2.WSA_FLAG_MULTIPOINT_D_ROOT==8 && WinSock2.WSA_FLAG_MULTIPOINT_D_LEAF==16,"socket flags");
Check(WinSock2.MSG_INTERRUPT==0x10 && WinSock2.MSG_MAXIOVLEN==16,"message constants");
Console.WriteLine("Client-HGE WinSock2 protocol flags checks passed.");
