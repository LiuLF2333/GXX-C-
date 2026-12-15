using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.LoginGate.App;
using GateEDcode = GameOfGeeM2.CSharp.LoginGate.EDcode;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        string root = Path.Combine(Path.GetTempPath(), "GeeM2LoginGateLoginSrv_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        int[] ports = ReserveTcpPorts(3);
        int loginSrvGatePort = ports[0];
        int loginSrvMasPort = ports[1];
        int gatePort = ports[2];
        string loginSrvExe = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../../apps/LoginSrv/bin/Release/net10.0-windows/GameOfGeeM2.LoginSrv.exe"));
        if (!File.Exists(loginSrvExe)) throw new FileNotFoundException("Build apps/LoginSrv/LoginSrv.App.csproj first.", loginSrvExe);
        Process? loginSrv = null;
        LocalLoginGateHost? gateHost = null;
        AppMain? form = null;
        TcpClient? user = null;
        try
        {
            var startInfo = new ProcessStartInfo(loginSrvExe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetDirectoryName(loginSrvExe)!
            };
            startInfo.ArgumentList.Add("--local-test-root");
            startInfo.ArgumentList.Add(root);
            startInfo.ArgumentList.Add("--seed-account");
            startInfo.ArgumentList.Add("smokeusr");
            startInfo.ArgumentList.Add("--seed-password");
            startInfo.ArgumentList.Add("smokepwd");
            // LoginSrv used to bind a fixed 15500 port. Parallel local smoke
            // runs could observe another process on that port and mistake it
            // for this child, then get EOF during CM_PROTOCOL. Give every run
            // its own gate and MAS ports instead.
            startInfo.Environment["GAMEOFGEE_LOGINSRV_TEST_PORT"] = loginSrvGatePort.ToString(CultureInfo.InvariantCulture);
            startInfo.Environment["GAMEOFGEE_LOGINSRV_TEST_MAS_PORT"] = loginSrvMasPort.ToString(CultureInfo.InvariantCulture);
            loginSrv = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start the LoginSrv loopback test host.");
            WaitForListener(loginSrv, IPAddress.Loopback, loginSrvGatePort, TimeSpan.FromSeconds(20));

            string configPath = Path.Combine(root, "LoginGate.ini");
            File.WriteAllText(configPath, $"""
                [LoginGate]
                Title=LoginGate LoginSrv integration
                ShowLogLevel=8
                Count=1
                ServerAddr1=127.0.0.1
                ServerPort1={loginSrvGatePort}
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

            gateHost = new LocalLoginGateHost(configPath);
            form = new AppMain(gateHost);
            gateHost.Initialize(form, form.Handle);
            gateHost.StartService();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));

            user = new TcpClient(AddressFamily.InterNetwork);
            user.ConnectAsync(IPAddress.Loopback, gatePort, timeout.Token).GetAwaiter().GetResult();
            NetworkStream stream = user.GetStream();
            stream.ReadTimeout = 8000;
            byte[] seed = new byte[22];
            stream.ReadExactly(seed);
            byte[] decodedSeed = GateEDcode.DecodeBuffer(seed);
            Require(decodedSeed.Length >= 16, "LoginGate delivered its 16-byte protocol seed");
            uint password = BitConverter.ToUInt32(decodedSeed, 0) ^ BitConverter.ToUInt32(decodedSeed, 4) ^
                            BitConverter.ToUInt32(decodedSeed, 8) ^ BitConverter.ToUInt32(decodedSeed, 12);

            SendClientCommand(stream, new GateEDcode.DefaultMessage(20100705, 2000, 0, 0, 0), ReadOnlySpan<byte>.Empty);
            GateEDcode.DefaultMessage certification = ReadClientCommand(stream);
            Require(certification.Ident == 500, $"LoginSrv certifies the source protocol version (got {certification.Ident})");

            byte[] credentialText = Encoding.ASCII.GetBytes("smokeusr/smokepwd/");
            byte[] encodedCredentials = GateEDcode.EncodeString(credentialText);
            byte[] ciphertext = UnitDes.EncryptDes(encodedCredentials, password.ToString(CultureInfo.InvariantCulture));
            byte[] outerBody = GateEDcode.EncodeString(ciphertext);
            SendClientCommand(stream, new GateEDcode.DefaultMessage(TSessionObj.ComputeClientBodyCheck(outerBody, password), 2001, 0, 0, 0), outerBody);
            GateEDcode.DefaultMessage loginResult = ReadClientCommand(stream);
            Require(loginResult.Ident == 529, $"seeded SQLite account authenticates and receives server-selection menu (got {loginResult.Ident}, recog {loginResult.Recog})");

            Console.WriteLine("LoginGate -> LoginSrv SQLite smoke passed: TCP gateway open, protocol certification, encrypted ID/password login, and SM_PASSWORD_OK_SELECTSERVER.");
        }
        finally
        {
            try { user?.Dispose(); } catch { }
            try { gateHost?.StopService(); } catch { }
            try { form?.Dispose(); } catch { }
            try { gateHost?.Dispose(); } catch { }
            if (loginSrv is { HasExited: false })
            {
                try { loginSrv.Kill(entireProcessTree: true); loginSrv.WaitForExit(5000); } catch { }
            }
            loginSrv?.Dispose();
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    private static void SendClientCommand(NetworkStream stream, GateEDcode.DefaultMessage command, ReadOnlySpan<byte> body)
    {
        byte[] header = GateEDcode.EncodeMessage(command);
        byte[] frame = new byte[2 + header.Length + body.Length + 1];
        frame[0] = (byte)'#';
        frame[1] = (byte)'1';
        header.CopyTo(frame.AsSpan(2));
        body.CopyTo(frame.AsSpan(2 + header.Length));
        frame[^1] = (byte)'!';
        stream.Write(frame);
    }

    private static GateEDcode.DefaultMessage ReadClientCommand(NetworkStream stream)
    {
        byte[] frame = ReadUntil(stream, (byte)'!');
        Require(frame.Length >= 24 && frame[0] == (byte)'#', "client response uses the LoginGate #..! envelope");
        return GateEDcode.DecodeMessage(frame.AsSpan(1, 22));
    }

    private static byte[] ReadUntil(NetworkStream stream, byte terminator)
    {
        var output = new List<byte>();
        byte[] single = new byte[1];
        while (output.Count < 8192)
        {
            int count = stream.Read(single, 0, 1);
            if (count == 0) throw new EndOfStreamException("Socket closed before the expected frame arrived.");
            output.Add(single[0]);
            if (single[0] == terminator) return output.ToArray();
        }
        throw new InvalidDataException("LoginGate response exceeded the loopback test frame limit.");
    }

    private static void WaitForListener(Process process, IPAddress address, int port, TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;
        Exception? last = null;
        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited) throw new InvalidOperationException($"LoginSrv exited before binding its gate listener (exit code {process.ExitCode}).");
            using var probe = new TcpClient(AddressFamily.InterNetwork);
            try { probe.Connect(address, port); return; }
            catch (SocketException ex) { last = ex; Thread.Sleep(100); }
        }
        throw new TimeoutException($"LoginSrv did not bind {address}:{port}; main window '{process.MainWindowTitle}' ({process.MainWindowHandle}).", last);
    }

    private static int[] ReserveTcpPorts(int count)
    {
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        var listeners = new List<TcpListener>(count);
        try
        {
            var ports = new int[count];
            for (int i = 0; i < count; i++)
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                listeners.Add(listener);
                ports[i] = ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            return ports;
        }
        finally
        {
            foreach (TcpListener listener in listeners) listener.Stop();
        }
    }

    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("LoginGate/LoginSrv integration check failed: " + label);
    }
}

