using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.SelGate;

internal static class Program
{
    [STAThread]
    private static async Task<int> Main()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The SelGate listener smoke check targets Windows.");
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        string originalDirectory = Environment.CurrentDirectory;
        string temp = Path.Combine(Path.GetTempPath(), "GameOfGeeM2-SelGate-Smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            int upstreamPort = FindPort();
            int gatePort = FindPort();
            await File.WriteAllTextAsync(Path.Combine(temp, "Config.ini"),
                $"[SelGates_iocp]\r\nCount=1\r\nServerAddr1=127.0.0.1\r\nServerPort1={upstreamPort}\r\nGatePort1={gatePort}\r\n" +
                "[Integer]\r\nClientTimeOutTime2=60000\r\nNomClientPacketSize2=700\r\nMaxClientPacketCount2=20\r\nMaxConnectOfIP=20\r\n" +
                "[Switch]\r\nCheckNullSession=1\r\nKickOverPacketSize=1\r\nDefenceCCPacket=0\r\n");
            Environment.CurrentDirectory = temp;

            using var upstreamListener = new TcpListener(IPAddress.Loopback, upstreamPort);
            upstreamListener.Start();
            using var host = new SelGateStandaloneHost();
            Console.WriteLine("standalone host created");
            var runtime = (SelGateRuntimeComposition)host.Runtime;
            runtime.Config.LoadConfig();
            runtime.CreateServerManagers();
            Console.WriteLine("configuration loaded; starting listener");
            using var form = new TFrmMain(runtime);
            form.InitIOCPServer();
            Console.WriteLine($"listener started on 127.0.0.1:{gatePort}; waiting for upstream");

            using TcpClient upstream = await upstreamListener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            Console.WriteLine("upstream connected");
            string serverHello = await ReadFrameAsync(upstream.GetStream(), (byte)'$').ConfigureAwait(false);
            Console.WriteLine("upstream greeting received");
            Require(serverHello == "%S127.0.0.1$", "upstream selection hello did not match the configured host");

            using var client = new TcpClient(AddressFamily.InterNetwork);
            await client.ConnectAsync(IPAddress.Loopback, gatePort).WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            Console.WriteLine("client connected to SelGate listener");
            await Task.Delay(250).ConfigureAwait(false);
            TUserObj[] accepted = runtime.ServerStack!.UserManager.Users.ToArray();
            Console.WriteLine($"accepted sessions={accepted.Length}; data={accepted.FirstOrDefault()?.Data?.GetType().FullName ?? "<none>"}; game-server={accepted.FirstOrDefault()?.GameServ?.GetType().FullName ?? "<none>"}");
            string registration = await ReadFrameAsync(upstream.GetStream(), (byte)'$').ConfigureAwait(false);
            Console.WriteLine("client registered upstream");
            Require(registration.StartsWith("%O", StringComparison.Ordinal), "accepted client was not registered upstream");
            int slash = registration.IndexOf('/');
            if (slash <= 2 || !int.TryParse(registration.AsSpan(2, slash - 2), out int sessionId))
                throw new InvalidOperationException("registration did not contain a numeric session id");

            byte[] rawHeader = new byte[16];
            BinaryPrimitives.WriteUInt16LittleEndian(rawHeader.AsSpan(8), ServerProtocolConstants.CmQueryCharacter);
            byte[] encodedHeader = EDcode.EncodeBuffer(rawHeader);
            byte[] clientFrame = new byte[encodedHeader.Length + 3];
            clientFrame[0] = (byte)'#'; clientFrame[1] = (byte)'1';
            encodedHeader.CopyTo(clientFrame, 2); clientFrame[^1] = (byte)'!';
            await client.GetStream().WriteAsync(clientFrame).ConfigureAwait(false);

            string forwarded = await ReadFrameAsync(upstream.GetStream(), (byte)'$').ConfigureAwait(false);
            Console.WriteLine("client role query forwarded");
            string expectedPrefix = $"%A{sessionId}/#1";
            Require(forwarded.StartsWith(expectedPrefix, StringComparison.Ordinal) && forwarded.EndsWith("!$", StringComparison.Ordinal),
                "client role-query packet was not forwarded in the SelGate gateway frame");
            Require(Encoding.ASCII.GetBytes(forwarded).AsSpan(expectedPrefix.Length, encodedHeader.Length).SequenceEqual(encodedHeader),
                "SelGate changed the encoded client packet while forwarding it");

            byte[] response = Encoding.ASCII.GetBytes($"%{sessionId}/#1OK!$");
            await upstream.GetStream().WriteAsync(response).ConfigureAwait(false);
            byte[] clientResponse = new byte[5];
            await client.GetStream().ReadExactlyAsync(clientResponse).AsTask().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            Require(Encoding.ASCII.GetString(clientResponse) == "#1OK!", "upstream response was not forwarded to the accepted client");

            Console.WriteLine("SelGate standalone host loopback checks passed.");
            return 0;
        }
        finally
        {
            Environment.CurrentDirectory = originalDirectory;
            try { Directory.Delete(temp, recursive: true); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static int FindPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task<string> ReadFrameAsync(NetworkStream stream, byte terminator)
    {
        using var bytes = new MemoryStream();
        byte[] one = new byte[1];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (bytes.Length < 16 * 1024)
        {
            int read = await stream.ReadAsync(one, timeout.Token).ConfigureAwait(false);
            if (read == 0) throw new EndOfStreamException("The SelGate peer closed before the frame terminator.");
            bytes.WriteByte(one[0]);
            if (one[0] == terminator) return Encoding.Latin1.GetString(bytes.ToArray());
        }
        throw new InvalidDataException("SelGate frame exceeded the smoke-test limit.");
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
