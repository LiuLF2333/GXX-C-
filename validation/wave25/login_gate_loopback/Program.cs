using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.LoginGate.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Environment.SetEnvironmentVariable("GAMEOFGEE_LOGIN_GATE_DEBUG", "1");

        using var upstreamListener = new TcpListener(IPAddress.Loopback, 0);
        upstreamListener.Start();
        int upstreamPort = ((IPEndPoint)upstreamListener.LocalEndpoint).Port;
        int gatePort = ReserveTcpPort();
        string root = Path.Combine(Path.GetTempPath(), "GeeM2LoginGateSmoke_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string configPath = Path.Combine(root, "Config.ini");
        File.WriteAllText(configPath, $"""
            [LoginGate]
            Title=Wave25 loopback
            ShowLogLevel=8
            Count=1
            ServerAddr1=127.0.0.1
            ServerPort1={upstreamPort}
            GatePort1={gatePort}
            CheckClientSoft=0
            ClientSoftVer=
            [Integer]
            ClientTimeOutTime3=180000
            MaxConnectOfIP=20
            CheckNewIDOfIP=5
            NomClientPacketSize2=700
            MaxClientPacketCount2=20
            [Switch]
            CheckNullSession=0
            CheckNewIDOfIP=0
            DefenceCCPacket=0
            KickOverPacketSize=1
            """);

        LocalLoginGateHost? host = null;
        AppMain? form = null;
        TcpClient? upstream = null;
        TcpClient? user = null;
        try
        {
            Console.WriteLine("Creating LoginGate host...");
            host = new LocalLoginGateHost(configPath);
            form = new AppMain(host);
            Console.WriteLine("Initializing LoginGate form/host...");
            host.Initialize(form, form.Handle);
            Console.WriteLine("Starting configured LoginGate sockets...");
            host.StartService();
            Console.WriteLine("LoginGate started; waiting for upstream connection...");

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            upstream = upstreamListener.AcceptTcpClientAsync(timeout.Token).GetAwaiter().GetResult();
            Console.WriteLine("Upstream accepted; reading user-enter message...");
            NetworkStream upstreamStream = upstream.GetStream();
            upstreamStream.ReadTimeout = 5000;
            user = new TcpClient(AddressFamily.InterNetwork);
            user.ConnectAsync(IPAddress.Loopback, gatePort, timeout.Token).GetAwaiter().GetResult();
            Console.WriteLine("Client accepted; reading session seed...");
            NetworkStream userStream = user.GetStream();
            userStream.ReadTimeout = 5000;
            byte[] loginNotice = ReadUntil(upstreamStream, (byte)'$');
            Require(Encoding.ASCII.GetString(loginNotice).StartsWith("%O", StringComparison.Ordinal), "upstream receives Delphi %O user-enter notice");
            byte[] seed = new byte[EDcode.GetEncodeSize(16)];
            userStream.ReadExactly(seed);
            Require(seed.Length == 22, "session seed is registered in the real send queue before the user callback");

            byte[] command = EDcode.EncodeMessage(new EDcode.DefaultMessage(0, 2009, 0, 0, 0));
            byte[] clientFrame = [.. "#1"u8, .. command, (byte)'!'];
            userStream.Write(clientFrame);

            byte[] forwarded = ReadUntil(upstreamStream, (byte)'$');
            string forwardedText = Encoding.ASCII.GetString(forwarded);
            Require(forwardedText.StartsWith("%A", StringComparison.Ordinal), "client command reaches the upstream game-server socket: " + Convert.ToHexString(forwarded));
            Require(forwardedText.Contains("/#1", StringComparison.Ordinal), "forwarded message retains the Delphi #1 route marker");
            Match idMatch = Regex.Match(forwardedText, "^%A([0-9]+)/#1", RegexOptions.CultureInvariant);
            Require(idMatch.Success, "upstream frame contains the registered socket identifier");
            string socketId = idMatch.Groups[1].Value;

            byte[] serverMessage = EDcode.EncodeMessage(new EDcode.DefaultMessage(42, 503, 0, 0, 0));
            byte[] downlink = Encoding.ASCII.GetBytes("%" + socketId + "/#")
                .Concat(serverMessage).Append((byte)'x').Concat("!$"u8.ToArray()).ToArray();
            upstreamStream.Write(downlink);

            byte[] clientResponse = new byte[serverMessage.Length + 3];
            userStream.ReadExactly(clientResponse);
            Require(clientResponse[0] == (byte)'#' && clientResponse[^1] == (byte)'!', "upstream response is re-framed and delivered to the correct client");
            Require(clientResponse.AsSpan(1, serverMessage.Length).SequenceEqual(serverMessage), "the 22-byte encoded command survives the return path unchanged");

            Console.WriteLine("LoginGate loopback transport passed: %O, client #1..! parsing, %A/#1 relay, and upstream #..! response.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("Loopback failure before shutdown: " + ex);
            throw;
        }
        finally
        {
            try { user?.Dispose(); } catch { }
            try { upstream?.Dispose(); } catch { }
            try { Console.WriteLine("Stopping LoginGate service..."); host?.StopService(); } catch (Exception ex) { Console.WriteLine("StopService: " + ex.Message); }
            try { form?.Dispose(); } catch { }
            try { host?.Dispose(); } catch { }
            try { upstreamListener.Stop(); } catch { }
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    private static int ReserveTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static byte[] ReadUntil(NetworkStream stream, byte terminator)
    {
        var output = new List<byte>();
        byte[] single = new byte[1];
        while (output.Count < 8192)
        {
            int count = stream.Read(single, 0, single.Length);
            if (count == 0) throw new EndOfStreamException("Socket closed before the frame terminator arrived.");
            output.Add(single[0]);
            if (single[0] == terminator) return output.ToArray();
        }
        throw new InvalidDataException("LoginGate frame exceeded the 8 KiB smoke-test limit.");
    }

    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("LoginGate loopback check failed: " + label);
    }
}

