using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.LoginSrv;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var encoding = Encoding.GetEncoding(936);
var codec = new Win32AccountInfoUpdateCodec(encoding);
if (codec.RecordSize != 218) throw new Exception("TAccountInfo2 size mismatch");

byte[] record = new byte[codec.RecordSize];
int offset = 16;
WriteShort("user1", 14); WriteShort("Secret1", 10); WriteShort("User Name", 20);
WriteShort("2000-01-01", 10); WriteShort("Q1", 20); WriteShort("A1", 12);
WriteShort("Q2", 20); WriteShort("A2", 12); WriteShort("1234567890", 13);
WriteShort("a@b.com", 40); WriteShort("", 20);
AccountInfoUpdate parsed = codec.Decode(record);
if (parsed.AccountName != "user1" || parsed.MobilePhone != "1234567890" || parsed.Mail != "a@b.com")
    throw new Exception("Packed short-string decode failed");


var db = new TestDb();
var host = new TestHost(db);
await using var service = new MasSockService(new MasSockOptions
{
    BindAddress = IPAddress.Loopback,
    Port = 0,
    AllowedServerAddresses = new HashSet<IPAddress> { IPAddress.Loopback },
    UserLimits = new[] { new ServerUserLimit("Shard", "Shard", 100) },
    ReadyServerCount = 1,
    TextEncoding = Encoding.ASCII,
    UpdateCodec = codec,
    GetSessionId = _ => 777
}, host);
await service.StartAsync();
var remote = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
await remote.ConnectAsync(service.LocalEndPoint!);

// Delphi StrToIntDef accepts a dollar-prefixed hexadecimal message code.
await SendFragmented("($406/Shard/0/45)");
await WaitUntil(() => service.Servers.Count == 1 && service.GetOnlineHumCount() == 45);
if (!service.CheckReadyServers() || service.ServerStatus("Shard") != 1 || service.IsNotUserFull("Shard") == false)
    throw new Exception("Server-info/status update failed");
string keepAlive = await ReadFrameAsync();
if (keepAlive != "(1040/45)") throw new Exception("Keep-alive broadcast mismatch: " + keepAlive);

await SendFragmented("(1132/user1)");
string openSession = await ReadFrameAsync();
if (openSession != "(1000/user1/777/1/5/127.0.0.1)") throw new Exception("Open-session reply mismatch: " + openSession);

byte[] encodedRecord = EDcode.EncodeString(record);
string changeBody = Encoding.ASCII.GetString(encodedRecord);
await SendFragmented("(1135/" + changeBody + ")");
string updateReply = await ReadFrameAsync();
if (updateReply != "(1136/0/" + changeBody + ")") throw new Exception("Account update reply mismatch");
if (!db.WasUpdated || db.LastUpdate?.UserName != "User Name") throw new Exception("Account update DB mapping failed");

// LoginSrv's SortServerList inserts same-name servers in descending index order.
// Check the observable list order across a lower, higher, then in-between index.
using var peerHigh = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
await peerHigh.ConnectAsync(service.LocalEndPoint!);
await SendFragmentedTo(peerHigh, "(1030/Shard/2/2)");
await WaitUntil(() => service.Servers.Count == 2 && service.Servers.Any(s => s.ServerIndex == 2));
using var peerMiddle = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
await peerMiddle.ConnectAsync(service.LocalEndPoint!);
await SendFragmentedTo(peerMiddle, "(1030/Shard/1/1)");
await WaitUntil(() => service.Servers.Count == 3 && service.Servers.Any(s => s.ServerIndex == 1));
if (!service.Servers.Select(s => s.ServerIndex).SequenceEqual(new[] { 2, 1, 0 }))
    throw new Exception("LoginSrv same-name server order must match Delphi descending insertion");
await SendFragmentedTo(peerMiddle, "(1030/Shard/0/3)");
await WaitUntil(() => service.Servers.Count == 3 &&
    service.Servers.Select(s => s.ServerIndex).SequenceEqual(new[] { 2, 0, 0 }) &&
    service.Servers.Any(s => s.ServerIndex == 0 && s.OnlineCount == 3));
if (!service.Servers.Select(s => s.ServerIndex).SequenceEqual(new[] { 2, 0, 0 }))
    throw new Exception("Repeated ServerInfo update mismatch: " + string.Join(",", service.Servers.Select(s => $"{s.ServerIndex}:{s.OnlineCount}")));

remote.Dispose();
peerHigh.Dispose();
peerMiddle.Dispose();
Console.WriteLine("MasSock packed-record, allowlisted TCP, fragmented framing, server-info, keepalive, session-open, account-update, and Delphi server ordering checks passed.");
return;

void WriteShort(string value, int capacity)
{
    byte[] bytes = encoding.GetBytes(value);
    int length = Math.Min(bytes.Length, capacity);
    record[offset++] = (byte)length;
    bytes.AsSpan(0, length).CopyTo(record.AsSpan(offset));
    offset += capacity;
}

async Task SendFragmented(string value)
{
    byte[] bytes = Encoding.ASCII.GetBytes(value);
    await remote.SendAsync(bytes.AsMemory(0, Math.Min(5, bytes.Length)), SocketFlags.None);
    await Task.Delay(5);
    if (bytes.Length > 5) await remote.SendAsync(bytes.AsMemory(5), SocketFlags.None);
}

async Task SendFragmentedTo(Socket target, string value)
{
    byte[] bytes = Encoding.ASCII.GetBytes(value);
    await target.SendAsync(bytes.AsMemory(0, Math.Min(5, bytes.Length)), SocketFlags.None);
    await Task.Delay(5);
    if (bytes.Length > 5) await target.SendAsync(bytes.AsMemory(5), SocketFlags.None);
}

async Task<string> ReadFrameAsync()
{
    byte[] buffer = new byte[8192];
    using var ms = new MemoryStream();
    while (true)
    {
        int read = await remote.ReceiveAsync(buffer, SocketFlags.None).WaitAsync(TimeSpan.FromSeconds(3));
        if (read == 0) throw new EndOfStreamException();
        ms.Write(buffer, 0, read);
        string all = Encoding.ASCII.GetString(ms.ToArray());
        int end = all.IndexOf(')');
        if (end >= 0) return all[..(end + 1)];
    }
}

static async Task WaitUntil(Func<bool> predicate)
{
    for (int i = 0; i < 100; i++)
    {
        if (predicate()) return;
        await Task.Delay(10);
    }
    throw new TimeoutException();
}

sealed class TestDb : IMasSockAccountDatabase
{
    public bool WasUpdated { get; private set; }
    public AccountInfo? LastUpdate { get; private set; }
    public bool GetAccount(string accountName, out AccountInfo accountInfo)
    {
        accountInfo = new AccountInfo { AccountName = accountName, Password = "OldPass" };
        return accountName == "user1";
    }
    public bool UpdateAccount(AccountInfo accountInfo, AccountUpdateField updateField)
    { WasUpdated = updateField == AccountUpdateField.AllField; LastUpdate = accountInfo; return true; }
}

sealed class TestHost(TestDb db) : IMasSockHost
{
    public IMasSockAccountDatabase AccountDatabase => db;
    public bool DisableIdSamePassword => false;
    public bool DisableQuizSameAnswer => false;
    public bool DisableIdSameL2Password => false;
    public bool DisableL2SamePassword => false;
    public bool DisablePasswordSameCharacter => false;
    public bool DisablePasswordAllNumbers => false;
    public bool DisablePasswordAllLetters => false;
    public IReadOnlyList<string> DisabledPasswordFragments => Array.Empty<string>();
    public void CloseUser(string serverName, string accountName, int sessionId) { }
    public void Log(string message) { }
}
