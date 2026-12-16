using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine.Forms;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
int expectedAcp = OperatingSystem.IsWindows() ? checked((int)GetACP()) : Encoding.Latin1.CodePage;

ValidateDelphiAnchors();
ValidateEncodingAndTruncation(expectedAcp);
ValidateReentrantDispatchSnapshot();
ValidateFrameBufferAndSessions();
ValidateServerAndKickFrames();
ValidateHandlerFailureBoundary();
await ValidateAsyncEmptyFrameContinuation();
await ValidateSplitMultibyteDecodeAcrossReads();
await ValidateDecoderResetAcrossReconnect();
await ValidateAnsiIniReading();
await ValidateCloseDuringConnectRace();
Console.WriteLine("Wave 38 / 005 IdSrvClient Release checks passed.");

static void ValidateDelphiAnchors()
{
    string pas = Read("IdSrvClient.pas");
    string dfm = Read("IdSrvClient.dfm");
    string definitions = Read("M2Definition.pas");
    string constants = Read("Common.pas");
    string globals = Read("Grobal2.pas");

    Check(dfm.Contains("Enabled = False", StringComparison.Ordinal) &&
          dfm.Contains("Interval = 30000", StringComparison.Ordinal),
        "Delphi reconnect timer starts disabled and has a 30-second interval");
    Check(pas.Contains("Timer1.Enabled := True;", StringComparison.Ordinal) &&
          pas.Contains("if not IDSocket.Active then", StringComparison.Ordinal),
        "Initialize enables the source timer and timer reconnects inactive socket");
    int clearBuffer = pas.IndexOf("Config.sIDSocketRecvText := '';", StringComparison.Ordinal);
    int dispatch = pas.IndexOf("sSocketText := ArrestStringEx(sSocketText, '(', ')', sData);", StringComparison.Ordinal);
    int restoreBuffer = pas.IndexOf("Config.sIDSocketRecvText := sSocketText + Config.sIDSocketRecvText;", StringComparison.Ordinal);
    int decodeException = pas.IndexOf("MainOutMessage(sExceptionMsg);", dispatch, StringComparison.Ordinal);
    Check(clearBuffer >= 0 && dispatch > clearBuffer && restoreBuffer > dispatch && decodeException > dispatch,
        "Delphi clears the shared batch before dispatch and restores remainder only on normal completion");
    Check(pas.Contains("if Pos(')', Config.sIDSocketRecvText) <= 0 then", StringComparison.Ordinal) &&
          pas.Contains("if sData = '' then", StringComparison.Ordinal),
        "Delphi Run gates on a closing delimiter and stops on an empty extracted frame");
    int newSession = pas.IndexOf("procedure TFrmIDSoc.NewSession", StringComparison.Ordinal);
    Check(newSession >= 0 &&
          pas.IndexOf("SessInfo.sAccount := sAccount;", newSession, StringComparison.Ordinal) > newSession &&
          pas.IndexOf("SessInfo.sIPaddr := sIPaddr;", newSession, StringComparison.Ordinal) > newSession,
        "Delphi NewSession assigns account and IP into fixed short-string fields");
    Check(pas.Contains("if g_Config.boIDSocketConnected then", StringComparison.Ordinal) &&
          pas.Contains("    ClearSession();", StringComparison.Ordinal) &&
          pas.Contains("SS_OPENSESSION", StringComparison.Ordinal) &&
          pas.Contains("SS_CLOSESESSION", StringComparison.Ordinal),
        "Delphi clears sessions after an established connection drops and dispatches session frames");
    Check(definitions.Contains("sAccount: string[ACCOUNT_LEN]", StringComparison.Ordinal) &&
          definitions.Contains("sIPaddr: string[15]", StringComparison.Ordinal) &&
          globals.Contains("ACCOUNT_LEN = 10", StringComparison.Ordinal),
        "session account and address storage capacities match the source declarations");
    Check(constants.Contains("SS_OPENSESSION = 1000", StringComparison.Ordinal) &&
          constants.Contains("SS_CLOSESESSION = 1010", StringComparison.Ordinal) &&
          constants.Contains("SS_KEEPALIVE = 1040", StringComparison.Ordinal) &&
          constants.Contains("SS_SERVERLOAD = 1130", StringComparison.Ordinal),
        "managed wire constants are traceable to Delphi protocol constants");

    static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
}

static void ValidateEncodingAndTruncation(int expectedAcp)
{
    using (var defaultClient = new IdSrvClient(new MemoryHost()))
    {
        Encoding actual = GetAnsiEncoding(defaultClient);
        int expected = OperatingSystem.IsWindows() ? expectedAcp : Encoding.Latin1.CodePage;
        Check(actual.CodePage == expected,
            "default encoding uses GetACP on Windows and Latin-1 fallback elsewhere");
    }

    Encoding gbk = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    const string account = "\u7532\u4e59\u4e19\u4e01\u620a\u5df1";
    const string ip = account + "\u5e9aXYZ";
    const string storedAccount = "\u7532\u4e59\u4e19\u4e01\u620a";
    const string storedIp = storedAccount + "\u5df1\u5e9aX";
    Check(gbk.GetByteCount(account) == 12 && gbk.GetByteCount(ip) == 17,
        "multibyte vectors exceed the short-string byte capacities");

    var host = new MemoryHost();
    using var client = new IdSrvClient(host, gbk);
    Check(ReferenceEquals(GetAnsiEncoding(client), gbk),
        "constructor-injected ANSI encoding is retained");
    AppendReceive(client, $"(1000/{account}/77/2/5/{ip})");
    client.Run();
    IdSessionInfo[] sessions = client.SnapshotSessions().ToArray();
    Check(sessions.Length == 1 &&
          sessions[0].Account == storedAccount &&
          sessions[0].IpAddress == storedIp,
        "NewSession truncates string[10] account and string[15] IP by ANSI bytes");
    Check(client.GetAdmission(storedAccount, "ignored", 77, out int mode, out int payment) is { } admitted &&
          ReferenceEquals(admitted, sessions[0]) && mode == 5 && payment == 3,
        "ANSI-truncated session remains addressable by its stored account");
}

static void ValidateReentrantDispatchSnapshot()
{
    var host = new MemoryHost();
    using var client = new IdSrvClient(host);
    bool reentered = false;
    host.OnTotalHumanCount = _ =>
    {
        if (reentered) return;
        reentered = true;
        client.Run();
    };
    AppendReceive(client, "(1040/1)(1040/2)");
    client.Run();
    Check(host.CountWrites.SequenceEqual([1, 2]) && host.TotalHumanCount == 2 &&
          ReceiveText(client).Length == 0,
        "clearing the receive buffer before dispatch prevents same-thread reentrant duplicate dispatch");
}

static void ValidateFrameBufferAndSessions()
{
    var host = new MemoryHost();
    using var client = new IdSrvClient(host);

    AppendReceive(client, "(1040/12");
    client.Run();
    Check(host.TotalHumanCount == 0 && ReceiveText(client) == "(1040/12",
        "incomplete frames remain buffered until their closing delimiter arrives");
    AppendReceive(client, ")");
    client.Run();
    Check(host.TotalHumanCount == 12 && ReceiveText(client).Length == 0,
        "a split frame is decoded once its final delimiter arrives");
    AppendReceive(client, "()(1040/15)");
    client.Run();
    Check(host.TotalHumanCount == 15 && ReceiveText(client).Length == 0,
        "an empty frame does not block a following complete frame in the same batch");

    AppendReceive(client, "noise(1000/account/42/2/7/127.0.0.1)");
    client.Run();
    Check(client.GetSessionCount() == 1, "open-session frame creates a session");
    IdSessionInfo? session = client.GetAdmission("account", "ignored", 42, out int mode, out int payment);
    Check(session is { IpAddress: "127.0.0.1", Payment: 2, PayMode: 7 } && mode == 7 && payment == 3,
        "admission lookup and payment remapping match the Delphi cases");

    client.SendHumanLogOutMsg("account", 42);
    Check(client.GetAdmission("account", "ignored", 42, out _, out _) is null,
        "soft logout marks matching session closed");
    AppendReceive(client, "(1000/account/43/0/4/10.0.0.8)");
    client.Run();
    Check(client.GetAdmission("account", "ignored", 43, out mode, out payment) is { Close: false } &&
          mode == 4 && payment == 1 && client.GetSessionCount() == 1,
        "new login replaces an existing account session and resets its close state");

    AppendReceive(client, "unfinished");
    client.Run();
    Check(ReceiveText(client) == "unfinished", "noise without a complete frame remains pending");
    AppendReceive(client, "(1040/13)");
    client.Run();
    Check(host.TotalHumanCount == 13 && ReceiveText(client).Length == 0,
        "frame extraction consumes leading noise through the closing delimiter");
    AppendReceive(client, "(1040/14)tail");
    client.Run();
    Check(host.TotalHumanCount == 14 && ReceiveText(client) == "tail",
        "frame extraction retains text after the closing delimiter");
}

static void ValidateServerAndKickFrames()
{
    var host = new MemoryHost();
    using var client = new IdSrvClient(host);
    AppendReceive(client, "(1130/1/2/3/4/5)");
    client.Run();
    Check(host.ServerLoad == (1, 2, 3, 4, 5), "server-load frame fields are forwarded in source order");

    AppendReceive(client, "(1000/acct/91/0/0/127.0.0.1)(1110/acct/91)");
    client.Run();
    Check(host.ExpiredAccounts.SequenceEqual(["acct"]) && host.Kicks.SequenceEqual([("acct", 91)]) &&
          client.GetSessionCount() == 0,
        "kick frame expires player and removes matching session on a non-test server");

    host.TestServer = true;
    AppendReceive(client, "(1000/test/92/0/0/127.0.0.1)(1110/test/92)");
    client.Run();
    Check(client.GetSessionCount() == 1 && host.ExpiredAccounts.Count == 1 && host.Kicks.Count == 1,
        "test server ignores kick frame after parsing it");

    AppendReceive(client, "(1010/ignored/92)");
    client.Run();
    Check(client.GetSessionCount() == 0 && host.Kicks[^1] == ("test", 92),
        "close-session frame deletes the matching session and notifies the host");
}

static void ValidateHandlerFailureBoundary()
{
    var host = new MemoryHost { ThrowOnNextCountWrite = true };
    using var client = new IdSrvClient(host);
    AppendReceive(client, "(1040/1)(1040/2)");
    client.Run();
    Check(host.Logs.Contains("[Exception] TFrmIdSoc.DecodeSocStr", StringComparer.Ordinal) &&
          host.TotalHumanCount == 0 && ReceiveText(client).Length == 0,
        "a frame-handler failure logs once and drops the current receive batch like Delphi Run");
    AppendReceive(client, "(1040/3)");
    client.Run();
    Check(host.TotalHumanCount == 3, "frame processing continues on the next receive batch after a failure");
}

static async Task ValidateAsyncEmptyFrameContinuation()
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
    string configPath = Path.Combine(Path.GetTempPath(), $"wave38-005-{Guid.NewGuid():N}.ini");
    File.WriteAllText(configPath, $"[Server]\r\nIDSAddr=127.0.0.1\r\nIDSPort={port}\r\n");
    var host = new MemoryHost();
    try
    {
        await using (var client = new IdSrvClient(host))
        {
            client.Initialize(configPath);
            using TcpClient peer = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
            using var runCancellation = new CancellationTokenSource();
            Task runTask = client.RunAsync(runCancellation.Token);
            byte[] payload = Encoding.ASCII.GetBytes("()(1040/12)");
            await peer.GetStream().WriteAsync(payload, CancellationToken.None);
            await peer.GetStream().FlushAsync(CancellationToken.None);
            await WaitUntilAsync(() => host.TotalHumanCount == 12, TimeSpan.FromSeconds(5),
                "async receive dispatches a complete frame after an empty frame without another socket write");
            Check(ReceiveText(client).Length == 0,
                "async receive consumes the empty frame and clears the completed frame");
            runCancellation.Cancel();
            await runTask.WaitAsync(TimeSpan.FromSeconds(5));

            byte[] next = Encoding.ASCII.GetBytes("(1040/13)");
            await peer.GetStream().WriteAsync(next, CancellationToken.None);
            await peer.GetStream().FlushAsync(CancellationToken.None);
            await WaitUntilAsync(() => host.TotalHumanCount == 13, TimeSpan.FromSeconds(5),
                "cancelling RunAsync does not stop or duplicate the reconnect receive pump");
        }
    }
    finally
    {
        try { File.Delete(configPath); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

static async Task ValidateSplitMultibyteDecodeAcrossReads()
{
    Encoding gbk = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
    string configPath = Path.Combine(Path.GetTempPath(), $"wave38-005-split-{Guid.NewGuid():N}.ini");
    File.WriteAllText(configPath, $"[Server]\r\nIDSAddr=127.0.0.1\r\nIDSPort={port}\r\n");
    var host = new MemoryHost();
    try
    {
        await using (var client = new IdSrvClient(host, gbk))
        {
            client.Initialize(configPath);
            using TcpClient peer = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
            byte[] encodedName = gbk.GetBytes("\u7532");
            Check(encodedName.Length == 2, "the split-character fixture uses a double-byte code-page entry");

            byte[] first = ConcatBytes(Encoding.ASCII.GetBytes("(1000/"), encodedName.AsSpan(0, 1));
            await peer.GetStream().WriteAsync(first, CancellationToken.None);
            await peer.GetStream().FlushAsync(CancellationToken.None);
            await Task.Delay(200).ConfigureAwait(false);
            Check(client.GetSessionCount() == 0,
                "an incomplete double-byte ANSI character does not fabricate a leading replacement character");

            byte[] second = ConcatBytes(encodedName.AsSpan(1),
                Encoding.ASCII.GetBytes("/77/2/5/127.0.0.1)"));
            await peer.GetStream().WriteAsync(second, CancellationToken.None);
            await peer.GetStream().FlushAsync(CancellationToken.None);
            await WaitUntilAsync(() => client.GetSessionCount() == 1, TimeSpan.FromSeconds(5),
                "a stateful decoder completes a double-byte ANSI character split across two socket reads");
            IdSessionInfo? session = client.GetAdmission("\u7532", "ignored", 77, out int mode, out int payment);
            Check(session is { Account: "\u7532", IpAddress: "127.0.0.1", PayMode: 5, Payment: 2 } &&
                  mode == 5 && payment == 3,
                "the decoded split character and following frame fields reach the session");
        }
    }
    finally
    {
        try { File.Delete(configPath); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

static async Task ValidateDecoderResetAcrossReconnect()
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
    string configPath = Path.Combine(Path.GetTempPath(), $"wave38-005-reset-{Guid.NewGuid():N}.ini");
    File.WriteAllText(configPath, $"[Server]\r\nIDSAddr=127.0.0.1\r\nIDSPort={port}\r\n");
    var host = new MemoryHost();
    try
    {
        await using (var client = new IdSrvClient(host))
        {
            client.Initialize(configPath);
            using (TcpClient firstPeer = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5)))
            {
                await WaitUntilAsync(() => host.Connected, TimeSpan.FromSeconds(5),
                    "the first loopback connection becomes active");
                byte[] incompleteLeadByte = [0xD6];
                await firstPeer.GetStream().WriteAsync(incompleteLeadByte, CancellationToken.None);
                await firstPeer.GetStream().FlushAsync(CancellationToken.None);
                await Task.Delay(150).ConfigureAwait(false);
                firstPeer.Dispose();
            }

            await WaitUntilAsync(() => !host.Connected &&
                                      host.ConnectedEventsSnapshot().Contains(true),
                TimeSpan.FromSeconds(5), "the first connection disconnects");
            Check(ReceiveText(client).Length == 0,
                "disconnect resets the stateful decoder and clears an undecoded partial character");

            using TcpClient secondPeer = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
            byte[] frame = Encoding.ASCII.GetBytes("(1040/7)");
            await secondPeer.GetStream().WriteAsync(frame, CancellationToken.None);
            await secondPeer.GetStream().FlushAsync(CancellationToken.None);
            await WaitUntilAsync(() => host.TotalHumanCount == 7, TimeSpan.FromSeconds(5),
                "the reconnected socket decodes its first frame with a clean decoder and receive buffer");
        }
    }
    finally
    {
        try { File.Delete(configPath); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

static async Task ValidateAnsiIniReading()
{
    Encoding gbk = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    string configPath = Path.Combine(Path.GetTempPath(), $"wave38-005-ini-{Guid.NewGuid():N}.ini");
    File.WriteAllBytes(configPath, gbk.GetBytes("[Server]\r\nIDSAddr=\u670d\u52a1\u5668\r\nIDSPort=5601\r\n"));
    var captured = new TaskCompletionSource<(string Address, int Port)>(TaskCreationOptions.RunContinuationsAsynchronously);
    var host = new MemoryHost();
    try
    {
        await using var client = new IdSrvClient(host, gbk, (address, port, _) =>
        {
            captured.TrySetResult((address, port));
            return Task.FromException<Socket>(new SocketException((int)SocketError.ConnectionRefused));
        });
        client.Initialize(configPath);
        (string Address, int Port) observed = await captured.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(observed == ("\u670d\u52a1\u5668", 5601),
            "Initialize reads the INI using the configured ANSI code page rather than UTF-8");
    }
    finally
    {
        try { File.Delete(configPath); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

static async Task ValidateCloseDuringConnectRace()
{
    var host = new MemoryHost();
    var connectStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var completeConnect = new TaskCompletionSource<Socket>(TaskCreationOptions.RunContinuationsAsynchronously);
    int attempts = 0;
    await using (var client = new IdSrvClient(host, null, async (_, _, _) =>
    {
        Interlocked.Increment(ref attempts);
        connectStarted.TrySetResult();
        return await completeConnect.Task.ConfigureAwait(false);
    }))
    {
        client.Initialize(string.Empty);
        await connectStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Task reconnectTask = IdSrvField("_reconnectTask").GetValue(client) as Task
            ?? throw new InvalidOperationException("reconnect loop task was not started");
        client.Close();
        Check(!host.Connected, "Close publishes disconnected state while connect is still in flight");

        using var candidate = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        var candidateHandle = candidate.SafeHandle;
        completeConnect.SetResult(candidate);
        await reconnectTask.WaitAsync(TimeSpan.FromSeconds(5));
        bool[] connectedEvents = host.ConnectedEventsSnapshot();
        Check(attempts == 1, "the blocked connect attempt completes after Close");
        Check(!host.Connected && connectedEvents.All(static connected => !connected),
            "a late in-flight connect completion cannot publish connected=true after Close");
        Check(candidateHandle.IsClosed,
            "a late connected socket is disposed instead of published after Close");
    }
}

static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout, string description)
{
    DateTime deadline = DateTime.UtcNow + timeout;
    while (!condition())
    {
        if (DateTime.UtcNow >= deadline) throw new InvalidOperationException("Failed: " + description);
        await Task.Delay(20).ConfigureAwait(false);
    }
}

static void AppendReceive(IdSrvClient client, string text)
{
    FieldInfo field = IdSrvField("_receiveText");
    field.SetValue(client, (string?)field.GetValue(client) + text);
}

static string ReceiveText(IdSrvClient client)
{
    return (string?)IdSrvField("_receiveText").GetValue(client) ?? string.Empty;
}

static byte[] ConcatBytes(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
{
    byte[] result = new byte[first.Length + second.Length];
    first.CopyTo(result);
    second.CopyTo(result.AsSpan(first.Length));
    return result;
}

static Encoding GetAnsiEncoding(IdSrvClient client) =>
    (Encoding?)IdSrvField("_ansiEncoding").GetValue(client)
    ?? throw new InvalidOperationException("ANSI encoding was not found");

static FieldInfo IdSrvField(string name) =>
    typeof(IdSrvClient).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new InvalidOperationException($"IdSrvClient field {name} was not found");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("Failed: " + name);
}

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();

sealed class MemoryHost : IIdSrvClientHost
{
    private readonly object _sync = new();
    private readonly List<bool> _connectedEvents = new();
    private int _totalHumanCount;
    private bool _throwOnNextCountWrite;
    private bool _connected;
    private Action<int>? _onTotalHumanCount;

    public bool TestServer { get; set; }
    public bool IsTestServer => TestServer;
    public bool ViewAdmissionFailure => true;
    public string ServerName => "validation";
    public int ServerIndex => 1;
    public int TotalHumanCount { get { lock (_sync) return _totalHumanCount; } }
    public bool Connected { get { lock (_sync) return _connected; } }
    public bool ThrowOnNextCountWrite
    {
        get { lock (_sync) return _throwOnNextCountWrite; }
        set { lock (_sync) _throwOnNextCountWrite = value; }
    }
    public Action<int>? OnTotalHumanCount
    {
        get { lock (_sync) return _onTotalHumanCount; }
        set { lock (_sync) _onTotalHumanCount = value; }
    }
    public (int Current, int Last, int Total, int Gross, int Reset) ServerLoad { get; private set; }
    public List<string> Logs { get; } = new();
    public List<int> CountWrites { get; } = new();
    public List<string> ExpiredAccounts { get; } = new();
    public List<(string Account, int SessionId)> Kicks { get; } = new();
    public void SetConnected(bool connected)
    {
        lock (_sync)
        {
            _connected = connected;
            _connectedEvents.Add(connected);
        }
    }
    public bool[] ConnectedEventsSnapshot()
    {
        lock (_sync) return _connectedEvents.ToArray();
    }
    public void WriteLog(string message) { lock (_sync) Logs.Add(message); }
    public void KickUser(string account, int sessionId) => Kicks.Add((account, sessionId));
    public void HumanExpire(string account) => ExpiredAccounts.Add(account);
    public void SetServerLoad(int currentMonthly, int lastMonthly, int totalUsage, int grossTotal, int grossReset) =>
        ServerLoad = (currentMonthly, lastMonthly, totalUsage, grossTotal, grossReset);
    public IIdSrvPlayer? GetPlayObjectByUserName(string userName) => null;
    public IIdSrvPlayer? ResolvePlayObject(long nativeToken) => null;
    public IIdSrvNpc? ResolveNpc(long nativeToken) => null;
    int IIdSrvClientHost.TotalHumanCount
    {
        set
        {
            Action<int>? callback;
            lock (_sync)
            {
                if (_throwOnNextCountWrite)
                {
                    _throwOnNextCountWrite = false;
                    throw new InvalidOperationException("synthetic host failure");
                }
                _totalHumanCount = value;
                CountWrites.Add(value);
                callback = _onTotalHumanCount;
            }
            callback?.Invoke(value);
        }
    }
}
