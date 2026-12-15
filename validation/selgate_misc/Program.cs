using System.Text;
using GameOfGeeM2.CSharp.SelGate;

if (SelGateMisc.ReverseIP(0x01020304) != 0x04030201) throw new Exception("ReverseIP byte order");
int consumed = 0; if (SelGateMisc.AnsiStrToVal(Encoding.ASCII.GetBytes("123x"), ref consumed) != 123 || consumed != 3) throw new Exception("ASCII parse");
if (SelGateMisc.AnsiStrToVal(ReadOnlySpan<byte>.Empty, ref consumed) != 0 || consumed != 0) throw new Exception("empty parse");
if (!SelGateMisc.CheckAccountName("abc09[]z") || !SelGateMisc.CheckAccountName("\u00B0\u00A1") || SelGateMisc.CheckAccountName("bad name") || SelGateMisc.CheckAccountName("\u00B0")) throw new Exception("account predicate");

var runtime = new FakeRuntime { ServiceStarted = true, KickOverPacketSize = true, BlockMethod = BlockIpMethod.TemporaryBlock };
var user1 = new FakeSession { HasGameServer = true, GameServerActive = true, NativeIpAddress = unchecked((int)0x01020304), LoginHandleState = 2, ServerObjectId = 44 };
var user2 = new FakeSession { HasGameServer = true, GameServerActive = true, NativeIpAddress = unchecked((int)0x01020304), LoginHandleState = 1 };
runtime.Users = new ISelGateMiscSession?[] { user1, user2 };
SelGateMisc.CloseIPConnect(runtime, user1.NativeIpAddress);
if (!user1.KickPending || user1.OutCalls != 1 || user2.SocketCloses != 1) throw new Exception("close active sessions");
if (SelGateMisc.KickUser(runtime, 123)) throw new Exception("block policy admission");
if (runtime.TempBlocked.Count != 1 || runtime.TempBlocked[0] != 123) throw new Exception("temporary block");

var user3 = new FakeSession { NativeIpAddress = 7 };
SelGateMisc.KickUser(runtime, user3);
if (!user3.KickPending || user3.SocketCloses != 1 || runtime.TempBlocked[^1] != 7) throw new Exception("kick session");
var user4 = new FakeSession { NativeIpAddress = 8 };
SelGateMisc.BlockUser(runtime, user4);
if (!user4.KickPending || user4.SocketCloses != 0 || runtime.TempBlocked[^1] != 8) throw new Exception("block without closing");

runtime.NetComGate = false;
SelGateMisc.SendGameCenterMsg(runtime, 0x1234, "A");
if (runtime.LastWParam != ((0x1234 << 16) | SelGateMiscConstants.tSelGate) || !runtime.LastPayload.SequenceEqual(new byte[] { 0x41, 0 })) throw new Exception("WM_COPYDATA framing");
runtime.NetComGate = true;
SelGateMisc.SendGameCenterMsg(runtime, 0, string.Empty);
if (runtime.LastWParam != SelGateMiscConstants.tSelGate1 || !runtime.LastPayload.SequenceEqual(new byte[] { 0 })) throw new Exception("empty frame");
Console.WriteLine("SelGate Misc boundary tests passed.");

sealed class FakeRuntime : ISelGateMiscRuntime
{
 public bool ServiceStarted {get;set;} public bool KickOverPacketSize {get;set;} public BlockIpMethod BlockMethod {get;set;} public bool NetComGate {get;set;}
 public IReadOnlyList<ISelGateMiscSession?> Users {get;set;}=Array.Empty<ISelGateMiscSession?>(); public Encoding LegacyEncoding=>Encoding.Latin1;
 public List<int> TempBlocked {get;}=new(); public int LastWParam {get;private set;} public byte[] LastPayload {get;private set;}=Array.Empty<byte>(); public nint GameCenterHandle=>new nint(123);
 public void AddToTemporaryBlockList(int ip)=>TempBlocked.Add(ip); public void AddToPermanentBlockList(int ip) { }
 public void FreeSendSocket(ISelGateMiscSession session)=>((FakeSession)session).SocketCloses++;
 public void SendCopyDataMessage(nint handle,int wParam,ReadOnlyMemory<byte> payload){LastWParam=wParam;LastPayload=payload.ToArray();}
}
sealed class FakeSession : ISelGateMiscSession
{
 public bool HasGameServer {get;set;} public bool GameServerActive {get;set;} public int NativeIpAddress {get;set;} public int LoginHandleState {get;set;} public int ServerObjectId {get;set;} public bool KickPending {get;set;} public int OutCalls {get;private set;} public int SocketCloses {get;set;}
 public void SendOutOfConnection(int id){if(id!=ServerObjectId)throw new Exception("wrong server object");OutCalls++;} public void CloseClientSocket()=>SocketCloses++;
}
