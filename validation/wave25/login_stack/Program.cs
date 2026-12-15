using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using GameOfGeeM2.CSharp.LoginGate;
using GameOfGeeM2.CSharp.LoginGate.App;
using GameOfGeeM2.CSharp.LoginSrv;
using Microsoft.Data.Sqlite;
using GateEDcode = GameOfGeeM2.CSharp.LoginGate.EDcode;
using CommonUnitDes = GameOfGeeM2.CSharp.Common.UnitDes;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding ansi = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        string root = Path.Combine(Path.GetTempPath(), "GeeM2LoginStack-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string databasePath = Path.Combine(root, "Account.DB");
        string loginGateConfig = Path.Combine(root, "LoginGate.ini");
        int gatePort = ReservePort();
        string? failure = null;

        using var database = new SqliteAccountDB(databasePath,
            path => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()));
        database.Init();
        if (!database.AddAccount(new AccountInfo
        {
            AccountName = "testuser", Password = "pass123", UserName = "tester",
            Questions1 = "q1", Answers1 = "a1", Questions2 = "q2", Answers2 = "a2"
        })) throw new InvalidOperationException("Could not create the SQLite login fixture.");

        var masHost = new MasHost(new MasAccountDb(database));
        var mas = new MasSockService(new MasSockOptions
        {
            BindAddress = IPAddress.Loopback,
            Port = 0,
            AllowedServerAddresses = new HashSet<IPAddress> { IPAddress.Loopback },
            ReadyServerCount = 0,
            UserLimits = [new ServerUserLimit("Realm", "Realm", 100)],
            TextEncoding = ansi,
            UpdateCodec = new Win32AccountInfoUpdateCodec(ansi)
        }, masHost);

        LoginSrvGateService? loginSrv = null;
        LocalLoginGateHost? loginGate = null;
        AppMain? gateForm = null;
        TcpClient? client = null;
        try
        {
            mas.StartAsync().GetAwaiter().GetResult();
            var config = new LSShare.TConfig();
            config.ServerNameList.Add("Realm");
            var route = new LoginSrvRoute("Realm", "Realm", "127.0.0.1", "127.0.0.1",
                [new LoginSrvGateRoute("127.0.0.1", gatePort, true)]);
            loginSrv = new LoginSrvGateService(IPAddress.Loopback, 0,
                new HashSet<IPAddress> { IPAddress.Loopback }, database, mas, config, [route], ansi, _ => { });
            loginSrv.StartAsync().GetAwaiter().GetResult();
            int loginSrvPort = loginSrv.LocalEndPoint!.Port;

            File.WriteAllText(loginGateConfig, $"""
                [LoginGate]
                Title=End-to-end loopback
                ShowLogLevel=8
                Count=1
                ServerAddr1=127.0.0.1
                ServerPort1={loginSrvPort}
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

            loginGate = new LocalLoginGateHost(loginGateConfig);
            gateForm = new AppMain(loginGate);
            loginGate.Initialize(gateForm, gateForm.Handle);
            loginGate.StartService();
            Thread.Sleep(500); // Wait for LoginGate's reconnecting upstream worker to become active before accepting a client.

            client = new TcpClient(AddressFamily.InterNetwork);
            client.ConnectAsync(IPAddress.Loopback, gatePort).GetAwaiter().GetResult();
            NetworkStream clientStream = client.GetStream();
            clientStream.ReadTimeout = 5000;
            byte[] seedEncoded = new byte[GateEDcode.GetEncodeSize(16)];
            clientStream.ReadExactly(seedEncoded);
            byte[] seed = new byte[16];
            if (GateEDcode.DecodeBuffer(seedEncoded, seed) != seed.Length)
                throw new InvalidDataException("LoginGate session seed was not a complete EDcode block.");
            uint protocolPassword = BinaryPrimitives.ReadUInt32LittleEndian(seed[12..]) ^
                BinaryPrimitives.ReadUInt32LittleEndian(seed) ^
                BinaryPrimitives.ReadUInt32LittleEndian(seed[4..]) ^
                BinaryPrimitives.ReadUInt32LittleEndian(seed[8..]);

            SendClientCommand(clientStream, new GateEDcode.DefaultMessage(20100705, 2000, 0, 0, 0), [], protocolPassword);
            var certification = ReadClientMessage(clientStream);
            Require(certification.Ident == 500, "LoginSrv certification response crossed LoginGate.");

            byte[] loginBody = EncodeEncryptedBody("testuser/pass123/", protocolPassword, ansi);
            SendClientCommand(clientStream, new GateEDcode.DefaultMessage(0, 2001, 0, 0, 0), loginBody, protocolPassword);
            var loginOk = ReadClientMessage(clientStream);
            var compatibility = ReadClientMessage(clientStream);
            Require(loginOk.Ident == 529, $"LoginSrv account result crossed LoginGate (ident={loginOk.Ident}).");
            Require(compatibility.Ident == 8889, "LoginSrv compatibility marker crossed LoginGate.");
            Console.WriteLine("LoginGate -> LoginSrv -> SQLite end-to-end loopback passed: protocol certification, encrypted password login, and compatibility marker.");
        }
        finally
        {
            client?.Dispose();
            try { loginGate?.StopService(); } catch (Exception ex) { failure = ex.Message; }
            gateForm?.Dispose();
            loginGate?.Dispose();
            if (loginSrv is not null) loginSrv.DisposeAsync().AsTask().GetAwaiter().GetResult();
            mas.DisposeAsync().AsTask().GetAwaiter().GetResult();
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
            if (failure is not null) throw new InvalidOperationException("LoginGate stop cleanup failed: " + failure);
        }
    }

    private static byte[] EncodeEncryptedBody(string text, uint protocolPassword, Encoding ansi)
    {
        byte[] encodedPlain = GateEDcode.EncodeString(ansi.GetBytes(text));
        byte[] encrypted = CommonUnitDes.EncryptDes(encodedPlain, protocolPassword.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return GateEDcode.EncodeString(encrypted);
    }

    private static void SendClientCommand(NetworkStream stream, GateEDcode.DefaultMessage command,
        byte[] body, uint protocolPassword)
    {
        long recog = body.Length == 0 ? command.Recog : TSessionObj.ComputeClientBodyCheck(body, protocolPassword);
        byte[] encoded = GateEDcode.EncodeMessage(command with { Recog = recog });
        stream.Write(Encoding.ASCII.GetBytes("#1"));
        stream.Write(encoded);
        if (body.Length != 0) stream.Write(body);
        stream.WriteByte((byte)'!');
    }

    private static GateEDcode.DefaultMessage ReadClientMessage(NetworkStream stream)
    {
        stream.ReadTimeout = 5000;
        var frame = new List<byte>(64);
        while (frame.Count < 8192)
        {
            int value = stream.ReadByte();
            if (value < 0) throw new EndOfStreamException("LoginGate closed before a complete client frame.");
            frame.Add((byte)value);
            if (value == '!') break;
        }
        if (frame.Count < 24 || frame[0] != (byte)'#' || frame[^1] != (byte)'!')
            throw new InvalidDataException("LoginGate returned a malformed client frame: " + Convert.ToHexString(frame.ToArray()));
        return GateEDcode.DecodeMessage(frame.ToArray().AsSpan(1, 22));
    }

    private static string ReadUntil(NetworkStream stream, char terminator)
    {
        stream.ReadTimeout = 5000;
        var bytes = new List<byte>();
        while (bytes.Count < 4096)
        {
            int value = stream.ReadByte();
            if (value < 0) throw new EndOfStreamException("M2 did not receive LoginSrv's open-session frame.");
            bytes.Add((byte)value);
            if (value == terminator) return Encoding.ASCII.GetString(bytes.ToArray());
        }
        throw new InvalidDataException("MAS frame exceeded the loopback test limit.");
    }

    private static int ReservePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class MasAccountDb(SqliteAccountDB accountDatabase) : IMasSockAccountDatabase
    {
        public bool GetAccount(string accountName, out AccountInfo accountInfo) => accountDatabase.GetAccount(accountName, out accountInfo);
        public bool UpdateAccount(AccountInfo accountInfo, AccountUpdateField updateField) => accountDatabase.UpdateAccount(accountInfo, updateField);
    }

    private sealed class MasHost(IMasSockAccountDatabase database) : IMasSockHost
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
}
