using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.LoginSrv;
using Microsoft.Data.Sqlite;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding cp936 = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
string root = Path.Combine(Path.GetTempPath(), "GxxLoginSrvGate-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
string dbPath = Path.Combine(root, "Account.DB");
using var database = new SqliteAccountDB(dbPath,
    path => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()));
database.Init();
if (!database.AddAccount(new AccountInfo
    {
        AccountName = "testuser", Password = "pass123", UserName = "tester", Questions1 = "one",
        Answers1 = "answer", Questions2 = string.Empty, Answers2 = "answer2"
    })) throw new InvalidOperationException("Could not insert SQLite login fixture.");

var dbAdapter = new MasAccountDb(database);
var masHost = new MasHost(dbAdapter);
await using var mas = new MasSockService(new MasSockOptions
{
    BindAddress = IPAddress.Loopback,
    Port = 0,
    AllowedServerAddresses = new HashSet<IPAddress> { IPAddress.Loopback },
    ReadyServerCount = 0,
    UserLimits = [new ServerUserLimit("Realm", "Realm", 100)],
    TextEncoding = cp936,
    UpdateCodec = new Win32AccountInfoUpdateCodec(cp936)
}, masHost);
await mas.StartAsync();

using var gameServer = new TcpClient();
await gameServer.ConnectAsync(mas.LocalEndPoint!);
NetworkStream gameStream = gameServer.GetStream();
await gameStream.WriteAsync(Encoding.ASCII.GetBytes("(1030/Realm/1/0)"));
await Task.Delay(100);

var config = new LSShare.TConfig();
config.ServerNameList.Add("Realm");
var route = new LoginSrvRoute("Realm", "Realm", "127.0.0.1", "127.0.0.1",
    [new LoginSrvGateRoute("127.0.0.1", 6000, true)]);
await using var gate = new LoginSrvGateService(IPAddress.Loopback, 0,
    new HashSet<IPAddress> { IPAddress.Loopback }, database, mas, config, [route], cp936, _ => { });
await gate.StartAsync();

using var client = new TcpClient();
await client.ConnectAsync(gate.LocalEndPoint!);
NetworkStream clientStream = client.GetStream();
await clientStream.WriteAsync(Encoding.ASCII.GetBytes("%O1/127.0.0.1/127.0.0.1$"));

byte[] protocol = EDcode.EncodeMessage(new EDcode.DefaultMessage(20100705, 2000, 0, 0, 0));
await clientStream.WriteAsync(Encoding.ASCII.GetBytes("%A1/#1" + Encoding.ASCII.GetString(protocol) + "!$"));
string certified = await ReadUntilAsync(clientStream, "!$", TimeSpan.FromSeconds(3));
if (!DecodeMessages(certified).Any(m => m.Ident == 500)) throw new InvalidOperationException("CM_PROTOCOL did not return SM_CERTIFICATION_SUCCESS.");

byte[] login = EDcode.EncodeMessage(new EDcode.DefaultMessage(0, 2001, 0, 0, 0));
byte[] badCredentials = EDcode.EncodeString(cp936.GetBytes("testuser/wrong/"));
await clientStream.WriteAsync(Encoding.ASCII.GetBytes("%A1/#1" + Encoding.ASCII.GetString([.. login, .. badCredentials]) + "!$"));
string rejected = await ReadUntilCountAsync(clientStream, "!$", 2, TimeSpan.FromSeconds(3));
EDcode.DefaultMessage badPassword = DecodeMessages(rejected).FirstOrDefault(m => m.Ident == 503);
if (badPassword.Ident != 503 || badPassword.Recog != -1)
    throw new InvalidOperationException("Wrong password did not return Delphi's SM_PASSWD_FAIL(-1).");

byte[] credentials = EDcode.EncodeString(cp936.GetBytes("testuser/pass123/"));
await clientStream.WriteAsync(Encoding.ASCII.GetBytes("%A1/#1" + Encoding.ASCII.GetString([.. login, .. credentials]) + "!$"));
string loggedIn = await ReadUntilCountAsync(clientStream, "!$", 3, TimeSpan.FromSeconds(3));
IReadOnlyList<EDcode.DefaultMessage> loginMessages = DecodeMessages(loggedIn);
EDcode.DefaultMessage ok = loginMessages.FirstOrDefault(m => m.Ident == 529);
if (ok.Ident != 529 || !loginMessages.Any(m => m.Ident == 8889) || !loginMessages.Any(m => m.Ident == 531))
    throw new InvalidOperationException("CM_IDPASSWORD did not return the profile-update prompt, SM_PASSOK_SELECTSERVER, and the compatibility marker.");
byte[] selectName = EDcode.EncodeString(cp936.GetBytes("Realm"));
byte[] select = EDcode.EncodeMessage(new EDcode.DefaultMessage(0, 104, 0, 0, 0));
await clientStream.WriteAsync(Encoding.ASCII.GetBytes("%A1/#1" + Encoding.ASCII.GetString([.. select, .. selectName]) + "!$"));
string selected = await ReadUntilAsync(clientStream, "!$", TimeSpan.FromSeconds(3));
EDcode.DefaultMessage selectOk = DecodeMessages(selected).FirstOrDefault(m => m.Ident == 530);
if (selectOk.Ident != 530 || selectOk.Recog <= 0)
    throw new InvalidOperationException("CM_SELECTSERVER did not return SM_SELECTSERVER_OK with the issued session id.");
int sessionId = checked((int)selectOk.Recog);

string masCommand = await ReadUntilAsync(gameStream, ")", TimeSpan.FromSeconds(3));
if (!masCommand.Contains("(1000/", StringComparison.Ordinal) || !masCommand.Contains("testuser/" + sessionId, StringComparison.Ordinal))
    throw new InvalidOperationException("MAS did not receive SS_OPENSESSION for the logged-in account.");

gate.CloseAccountSession("WrongRealm", "testuser", sessionId);
string closeCommand = await ReadUntilAsync(gameStream, ")", TimeSpan.FromSeconds(3));
if (!closeCommand.Contains($"(1010/testuser/{sessionId})", StringComparison.Ordinal))
    throw new InvalidOperationException("SS_CLOSESESSION was not routed to the server recorded by the active session.");

Console.WriteLine("LoginSrv Gate/MAS/SQLite loopback integration passed: certification, account authentication, session issuance, server selection, and stored-server SS_CLOSESESSION routing.");
await gate.DisposeAsync();
await mas.DisposeAsync();
database.Dispose();
Directory.Delete(root, recursive: true);

static async Task<string> ReadUntilAsync(NetworkStream stream, string suffix, TimeSpan timeout)
{
    using var cancellation = new CancellationTokenSource(timeout);
    var text = new StringBuilder();
    byte[] buffer = new byte[8192];
    while (!text.ToString().Contains(suffix, StringComparison.Ordinal))
    {
        int count = await stream.ReadAsync(buffer, cancellation.Token);
        if (count == 0) throw new IOException("Peer closed before returning the expected frame.");
        text.Append(Encoding.ASCII.GetString(buffer, 0, count));
    }
    return text.ToString();
}

static async Task<string> ReadUntilCountAsync(NetworkStream stream, string suffix, int count, TimeSpan timeout)
{
    using var cancellation = new CancellationTokenSource(timeout);
    var text = new StringBuilder();
    byte[] buffer = new byte[8192];
    while (CountOccurrences(text.ToString(), suffix) < count)
    {
        int read = await stream.ReadAsync(buffer, cancellation.Token);
        if (read == 0) throw new IOException("Peer closed before all expected frames were returned.");
        text.Append(Encoding.ASCII.GetString(buffer, 0, read));
    }
    return text.ToString();
}

static int CountOccurrences(string value, string token)
{
    int count = 0;
    for (int at = 0; (at = value.IndexOf(token, at, StringComparison.Ordinal)) >= 0; at += token.Length) count++;
    return count;
}

static IReadOnlyList<EDcode.DefaultMessage> DecodeMessages(string frames)
{
    var messages = new List<EDcode.DefaultMessage>();
    int offset = 0;
    while ((offset = frames.IndexOf("/#", offset, StringComparison.Ordinal)) >= 0)
    {
        int end = frames.IndexOf('!', offset + 2);
        if (end < 0) break;
        string payload = frames[(offset + 2)..end];
        if (payload.Length >= 22) messages.Add(EDcode.DecodeMessage(Encoding.ASCII.GetBytes(payload.AsSpan(0, 22).ToString())));
        offset = end + 1;
    }
    return messages;
}

sealed class MasAccountDb(SqliteAccountDB db) : IMasSockAccountDatabase
{
    public bool GetAccount(string accountName, out AccountInfo accountInfo) => db.GetAccount(accountName, out accountInfo);
    public bool UpdateAccount(AccountInfo accountInfo, AccountUpdateField updateField) => db.UpdateAccount(accountInfo, updateField);
}

sealed class MasHost(IMasSockAccountDatabase database) : IMasSockHost
{
    public IMasSockAccountDatabase AccountDatabase => database;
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
