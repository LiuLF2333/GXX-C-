using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.LogDataServer;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var root = Path.Combine(Path.GetTempPath(), "gxx-logdata-runtime-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var statuses = new List<string>();
    await using (var runtime = new LogDataServerRuntime(new LogDataServerOptions
    {
        BaseDirectory = root,
        UdpPort = 0,
        EnableControlServer = true,
        ControlPort = 0,
        ControlPassword = "secret",
        UdpBindAddress = IPAddress.Loopback,
        ControlBindAddress = IPAddress.Loopback,
        AnsiEncoding = Encoding.ASCII,
        Status = statuses.Add
    }))
    {
        await runtime.StartAsync();
        Check(runtime.IsRunning, "runtime reports running after both listeners bind");
        var udpEndpoint = runtime.UdpLocalEndPoint ?? throw new InvalidOperationException("UDP endpoint not published");
        var tcpEndpoint = runtime.ControlLocalEndPoint ?? throw new InvalidOperationException("TCP endpoint not published");

        using (var udp = new UdpClient(AddressFamily.InterNetwork))
        {
            byte[] datagram = Encoding.ASCII.GetBytes("7\t70\t1\t1\tTestMap\t11\t12\tHero\t1\tSword\t5\tTarget\t6\t7\tloopback smoke");
            await udp.SendAsync(datagram, udpEndpoint);
        }

        using (var tcp = new TcpClient(AddressFamily.InterNetwork))
        {
            await tcp.ConnectAsync(tcpEndpoint.Address, tcpEndpoint.Port);
            byte[] badPassword = BuildFrame(LDShare.CMSG_CHECK_PASSWORD, Encoding.ASCII.GetBytes("not-a-password"));
            await tcp.GetStream().WriteAsync(badPassword);
            byte[] response = new byte[LDShare.ControlMessageHeaderSize];
            await tcp.GetStream().ReadExactlyAsync(response).AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            Check(BinaryPrimitives.ReadUInt32LittleEndian(response) == LDShare.ControlMsgHeaderIdent,
                "TCP query server returns a framed password result");
            Check(BinaryPrimitives.ReadUInt32LittleEndian(response.AsSpan(4)) == LDShare.SMSG_CHECK_PASSWORD_FAIL,
                "TCP password rejection uses the Delphi response command");
        }

        await WaitUntilAsync(() => Directory.EnumerateFiles(root, "*.nlf", SearchOption.AllDirectories).Any());
        var logFile = Directory.EnumerateFiles(root, "*.nlf", SearchOption.AllDirectories).Single();
        var entries = LogManageForm.ReadLogFile(logFile).Select(item => item.Entry).ToArray();
        if (entries.Length != 1 || entries[0].ServerNumber != 70 || entries[0].MapName != "TestMap" ||
            entries[0].ObjectName != "Hero" || entries[0].Description != "loopback smoke")
            Console.WriteLine($"UDP file decode: count={entries.Length}; rows={string.Join(" | ", entries.Select(e => $"server={e.ServerNumber}, map={e.MapName}, object={e.ObjectName}, desc={e.Description}"))}; status={string.Join(";", statuses)}");
        Check(entries.Length == 1 && entries[0].ServerNumber == 70 && entries[0].MapName == "TestMap" &&
              entries[0].ObjectName == "Hero" && entries[0].Description == "loopback smoke",
            "UDP log datagram is persisted as a Delphi-compatible NLF record");

        // Remote search must ignore arbitrary .nlf files even when their
        // records are otherwise valid; Delphi filters for the log- prefix.
        var importedLog = Path.Combine(Path.GetDirectoryName(logFile)!, "imported.nlf");
        File.Copy(logFile, importedLog);
        using (var tcp = new TcpClient(AddressFamily.InterNetwork))
        {
            await tcp.ConnectAsync(tcpEndpoint.Address, tcpEndpoint.Port);
            var passwordBytes = Encoding.Unicode.GetBytes("secret");
            Array.Resize(ref passwordBytes, "secret".Length); // Delphi MD5String hashes Length(string) bytes of PChar.
            var passwordHash = Convert.ToHexStringLower(System.Security.Cryptography.MD5.HashData(passwordBytes));
            await tcp.GetStream().WriteAsync(BuildFrame(LDShare.CMSG_CHECK_PASSWORD, Encoding.ASCII.GetBytes(passwordHash)));
            var auth = await ReadFrameAsync(tcp.GetStream());
            Check(auth.Command == LDShare.SMSG_CHECK_PASSWORD_OK, "correct legacy MD5 password authenticates a remote query session");

            var today = (int)DateTime.Today.ToOADate();
            var search = new TControlSearchInfo { SearchStartDay = today, SearchEndDay = today };
            Array.Fill(search.SearchActions, true);
            await tcp.GetStream().WriteAsync(BuildFrame(LDShare.CMSG_SEARCH_LOG, search.Encode(Encoding.ASCII)));
            var returnedRows = 0;
            var sawEnd = false;
            using var searchTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!sawEnd)
            {
                var responseFrame = await ReadFrameAsync(tcp.GetStream(), searchTimeout.Token);
                if (responseFrame.Command == LDShare.SMSG_SEARCH_LOG)
                {
                    Check(responseFrame.Payload.Length % LDShare.ControlLogDataSize == 0, "remote search response contains whole Delphi records");
                    returnedRows += responseFrame.Payload.Length / LDShare.ControlLogDataSize;
                }
                else if (responseFrame.Command == LDShare.SMSG_SEARCH_LOG_END) sawEnd = true;
            }
            Check(returnedRows == 1, "remote query returns log- files and skips other .nlf files");
        }

        await runtime.StopAsync();
        Check(!runtime.IsRunning, "runtime stops cleanly after socket traffic");
        Check(statuses.Any(line => line.Contains("已停止", StringComparison.Ordinal)), "shutdown status is emitted");
    }

    using var occupied = new TcpListener(IPAddress.Loopback, 0);
    occupied.Start();
    int occupiedPort = ((IPEndPoint)occupied.LocalEndpoint).Port;
    await using (var failed = new LogDataServerRuntime(new LogDataServerOptions
    {
        BaseDirectory = root,
        UdpPort = 0,
        ControlPort = occupiedPort,
        EnableControlServer = true,
        UdpBindAddress = IPAddress.Loopback,
        ControlBindAddress = IPAddress.Loopback
    }))
    {
        bool threw = false;
        try { await failed.StartAsync(); }
        catch (SocketException) { threw = true; }
        Check(threw, "occupied TCP port fails startup instead of reporting success");
        Check(!failed.IsRunning && failed.UdpLocalEndPoint is null,
            "failed two-listener startup rolls back its previously bound UDP socket");
    }

    Console.WriteLine("Wave25 LogDataServer runtime checks passed");
}
finally
{
    Directory.Delete(root, recursive: true);
}

static byte[] BuildFrame(uint command, byte[] payload)
{
    var frame = new byte[LDShare.ControlMessageHeaderSize + payload.Length];
    BinaryPrimitives.WriteUInt32LittleEndian(frame, LDShare.ControlMsgHeaderIdent);
    BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), command);
    BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(8), checked((uint)payload.Length));
    payload.CopyTo(frame, LDShare.ControlMessageHeaderSize);
    return frame;
}

static async Task<(uint Command, byte[] Payload)> ReadFrameAsync(NetworkStream stream, CancellationToken cancellationToken = default)
{
    var header = new byte[LDShare.ControlMessageHeaderSize];
    await stream.ReadExactlyAsync(header, cancellationToken);
    Check(BinaryPrimitives.ReadUInt32LittleEndian(header) == LDShare.ControlMsgHeaderIdent, "response frame has the Delphi control header");
    var length = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8));
    Check(length <= 8 * 1024 * 1024, "response frame stays within supported control payload size");
    var payload = new byte[(int)length];
    if (length > 0) await stream.ReadExactlyAsync(payload, cancellationToken);
    return (BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4)), payload);
}

static async Task WaitUntilAsync(Func<bool> predicate)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    while (!predicate()) await Task.Delay(20, timeout.Token);
}

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}
