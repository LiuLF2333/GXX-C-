using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>
/// Managed port of LoginSrv/LSShare.pas. Delphi-owned socket, packed-record,
/// INI, and WM_COPYDATA services are represented by managed models/adapters;
/// these types must be wired to the LoginSrv host during application integration.
/// </summary>
public static class LSShare
{
    public const uint ControlMsgHeaderIdent = 0xEA59C795;
    public const uint SMSG_CHECK_PASSWORD_OK = 1;
    public const uint SMSG_CHECK_PASSWORD_FAIL = 2;
    public const uint SMSG_RESPONSE_ACCOUNT_LIST = 3;
    public const uint SMSG_EDIT_ACCOUNT_INFO_OK = 4;
    public const uint SMSG_EDIT_ACCOUNT_INFO_FAIL = 5;
    public const uint SMSG_HEARTBEAT = 6;
    public const uint CMSG_CHECK_PASSWORD = 1;
    public const uint CMSG_QUERY_ACCOUNT_LIST = 2;
    public const uint CMSG_EDIT_ACCOUNT_INFO = 3;
    public const uint CMSG_HEARTBEAT = 6;

    public const string g_sUpDateTime = "更新日期: 2025/04/28";
    public const string g_sProductName = "程序名称: GxxM2登录服务器 V1.0";
    public const string g_sProgram = "程序制作: GxxM2";
    public const string g_sWebSite = "程序网站: http://www.gxxm2.com";

    public delegate void TResultEvent(string result, string param1, string param2,
        string param3, string param4, int userInfo);

    public enum TRandCodeType
    {
        rctLogin,
        rctRegister,
        rctPwdGetback,
        rctPwdChange
    }

    /// <summary>Socket seam for replacing Delphi JSocket's TCustomWinSocket.</summary>
    public interface ILegacySocket
    {
        EndPoint? RemoteEndPoint { get; }
        int Send(ReadOnlySpan<byte> data);
        int Receive(Span<byte> data);
        void Close();
    }

    public sealed class SocketAdapter(Socket socket) : ILegacySocket
    {
        public EndPoint? RemoteEndPoint => socket.RemoteEndPoint;
        public int Send(ReadOnlySpan<byte> data) => socket.Send(data);
        public int Receive(Span<byte> data) => socket.Receive(data);
        public void Close() => socket.Close();
    }

    public sealed class TConnInfo
    {
        public string sAccount = "";
        public string sIPaddr = "";
        public string sServerName = "";
        public int nSessionID;
        public bool boPayCost;
        public bool bo11;
        public uint dwKickTick;
        public uint dwStartTick;
        public bool boKicked;
        public int nLockCount;
    }

    public sealed class TGateInfo
    {
        public ILegacySocket? Socket;
        public string sRemoteAddress = "";
        public string sIPaddr = "";
        public string sReceiveMsg = "";
        public List<TConnInfo> UserList { get; } = [];
        public uint dwKeepAliveTick;
    }

    public sealed class TUserInfo
    {
        public string sAccount = "";
        public string sUserIPaddr = "";
        public string sGateIPaddr = "";
        public string sSockIndex = "";
        public int nVersionDate;
        public bool boCertificationOK;
        public int nSessionID;
        public bool boPayCost;
        public int nIDDay, nIDHour, nIPDay, nIPHour;
        public DateTime dtDateTime;
        public bool boSelServer;
        public ILegacySocket? Socket;
        public string sReceiveMsg = "";
        public uint dwTime5C, dwClientTick;
        public string[] sRandomCode = new string[4];
        public int[] nRandomCodeErrorMaxCount = new int[4];
        public int[] nRandomCodeRefreshMaxCount = new int[4];
        public bool[] boRandomCodeOK = new bool[4];
        public bool boL2PasswordOK;
        public string sL2Password = "";
        public string sLoginMAC = "";
        public int nL2ErrorCount;
        public bool boDealyClose;
        public uint dwDelayCloseTick;
        public string sLoginPhone = "";
        public string sVerificationCode = "";
        public uint dwLastVerificationCodeTick;
        public string sReLoginUser = "";
        public string sReLoginPassword = "";
        public TGateInfo? Gate;
    }

    public sealed class TControlSessionInfo
    {
        public ILegacySocket? Socket;
        public uint ConnectTick;
        public string RecvText = "";
        public uint RecvTick;
        public uint SendHeartbeatTick;
        public bool IsPasswordOK;
        public bool DelayClose;
        public uint DelayCloseTick;
    }

    public readonly record struct TControlMsgHeader(uint dwCode, uint dwCmd, uint nLength);
    public sealed class TGateNet
    {
        public string sIPaddr = "";
        public int nPort;
        public bool boEnable;
    }

    public sealed class TGateRoute
    {
        public string sServerName = "";
        public string sTitle = "";
        public string sRemoteAddr = "";
        public string sPublicAddr = "";
        public int nSelIdx;
        public TGateNet[] Gate { get; } = Enumerable.Range(0, 10).Select(_ => new TGateNet()).ToArray();
    }

    public sealed class TConfig
    {
        public bool boRemoteClose;
        public string sDBServer = "127.0.0.1";
        public int nDBSPort = 16300;
        public string sFeeServer = "127.0.0.1";
        public int nFeePort = 16301;
        public string sLogServer = "127.0.0.1";
        public int nLogPort = 16301;
        public string sGateAddr = "0.0.0.0";
        public int nGatePort = 5500;
        public string sServerAddr = "0.0.0.0";
        public string sServerName = "";
        public int nServerPort = 5600;
        public string sMonAddr = "0.0.0.0";
        public int nMonPort = 3000;
        public int nControlPort;
        public string sControlPassword = "bmm2";
        public bool boShowBlockIPLog;
        public string sGateIPaddr = "";
        public string sIdDir = @".\DB\";
        public string sWebLogDir = @".\Share\";
        public string sFeedIDList = @".\FeedIDList.txt";
        public string sFeedIPList = @".\FeedIPList.txt";
        public string sCountLogDir = @".\CountLog\";
        public string sChrLogDir = @".\ChrLog\";
        public bool boTestServer = true;
        public bool boEnableMakingID = true;
        public bool boDynamicIPMode;
        public bool boEnableGetbackPassword = true;
        public bool boGetbackPasswordCheckAll;
        public bool boDisableIDSamePassword, boDisableQuizSameAnswer, boDisableIDSameL2Password;
        public bool boDisableL2SamePassword, boDisablePwdSameChr, boDisablePwdAllNum, boDisablePwdAllLetter;
        public bool boAutoClearID;
        public bool boUnLockAccount = true;
        public int nReadyServers;
        public int dwAutoClearTime, dwUnLockAccountTime;
        public TGateInfo[] GateList { get; } = Enumerable.Range(0, 20).Select(_ => new TGateInfo()).ToArray();
        public List<TUserInfo> SessionList { get; } = [];
        public List<string> ServerNameList { get; } = [];
        public ConcurrentDictionary<string, int> AccountCostList { get; } = new(StringComparer.OrdinalIgnoreCase);
        public ConcurrentDictionary<string, int> IPaddrCostList { get; } = new(StringComparer.OrdinalIgnoreCase);
        public bool boShowDetailMsg;
        public bool[] boRandomCode { get; } = new bool[4];
        public byte btLoginWaveValue = 8, btOtherWaveValue = 4;
        public int nRandomCodeErrorMaxCount = 3, nRandomCodeRefreshMaxCount = 5;
        public bool boEnabledL2Password, boChangedMACCheckL2, boChangedIPCheckL2, boAlwaysCheckL2;
        public uint dwProcessGateTick, dwProcessGateTime;
        public int nRouteCount;
        public int nDataSaveDBType;
        public string sDataSaveDBServer = "";
        public ushort wDataSaveDBPort = 3306;
        public string sDataSaveDBUser = "", sDataSaveDBPassword = "", sDataSaveDataBase = "";
        public bool boNewLoginDlg, boNewLoginInto = true, boNewLoginPhone = true, boNewLoginMustHasPhone = true;
        public TGateRoute[] GateRoute { get; } = Enumerable.Range(0, 60).Select(_ => new TGateRoute()).ToArray();
    }

    public static TConfig g_Config { get; } = new();
    public static int nOnlineCountMin, nOnlineCountMax, nMemoHeigh;
    public static int n4753A4, n4753A8, n4753B0, n47328C;
    public static int g_n472A6C, g_n472A70, g_n472A74;
    public static bool g_boDataDBReady, bo470D20;
    public static int nVersionDate = 20100705;
    public static string[] g_ServerAddr = new string[100];
    public static int g_ServerAddrCount;
    public static IntPtr g_dwGameCenterHandle;
    public static string g_ControlIPFile = "";
    public static TSafeHashStringList g_ControlIPList { get; } = new();
    public static TControlSessionInfo[] g_ControlSessionArray = Enumerable.Range(0, 30).Select(_ => new TControlSessionInfo()).ToArray();
    public static string g_DisablePasswordFile = "";
    public static List<string> g_DisablePasswordList { get; } = [];

    private static readonly object OutputLock = new();
    public static List<string> g_MainMsgList { get; } = [];
    public static Action<ushort, byte[]>? GameCenterMessageSender { get; set; }
    // FormCreate initializes Delphi's nSessionIdx to 1 before the first login.
    private static int _sessionIdx = 1;
    private static readonly Encoding LegacyEncoding = CreateLegacyEncoding();

    private static Encoding CreateLegacyEncoding()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        catch { return Encoding.Latin1; }
    }

    public static int GetCodeMsgSize(double x)
    {
        // Delphi Int() rounds down while Trunc() truncates toward zero.
        double truncated = Math.Truncate(x);
        return (int)(Math.Floor(x) < x ? truncated + 1 : truncated);
    }

    public static bool CheckAccountName(string sName)
    {
        if (string.IsNullOrEmpty(sName)) return false;
        var bytes = LegacyEncoding.GetBytes(sName);
        for (int i = 0; i < bytes.Length; i++)
        {
            byte ch = bytes[i];
            if (ch >= (byte)'0' && ch <= (byte)'z') continue;
            if (ch is (byte)'@' or (byte)'.') continue;
            if (ch is >= 0xB0 and <= 0xC8 && i + 1 < bytes.Length && bytes[i + 1] is >= 0xA1 and <= 0xFE)
            {
                i++;
                continue;
            }
            return false;
        }
        return true;
    }

    public static int GetSessionID()
    {
        int next = Interlocked.Increment(ref _sessionIdx);
        if (next >= int.MaxValue)
        {
            Interlocked.Exchange(ref _sessionIdx, 2);
            return 2;
        }
        return next;
    }

    public static void SaveGateConfig()
    {
        var lines = new List<string>
        {
            ";No space allowed",
            GenSpaceString(";Server", 15) + GenSpaceString("Title", 15) + GenSpaceString("Remote", 17) + GenSpaceString("Public", 17) + "Gate..."
        };
        for (int i = 0; i < Math.Clamp(g_Config.nRouteCount, 0, g_Config.GateRoute.Length); i++)
        {
            TGateRoute route = g_Config.GateRoute[i];
            string row = GenSpaceString(route.sServerName, 15) + GenSpaceString(route.sTitle, 15) +
                GenSpaceString(route.sRemoteAddr, 17) + GenSpaceString(route.sPublicAddr, 17);
            foreach (TGateNet gate in route.Gate)
            {
                if (gate.sIPaddr.Length == 0) break;
                string address = (gate.boEnable ? "" : "*") + gate.sIPaddr + ":" + gate.nPort.ToString(CultureInfo.InvariantCulture);
                row += GenSpaceString(address, 17);
            }
            lines.Add(row);
        }
        File.WriteAllLines(@".\!addrtable.txt", lines, new UTF8Encoding(false));
    }

    public static string GetGatePublicAddr(string sGateIP)
    {
        for (int i = 0; i < Math.Clamp(g_Config.nRouteCount, 0, g_Config.GateRoute.Length); i++)
            if (g_Config.GateRoute[i].sRemoteAddr == sGateIP) return g_Config.GateRoute[i].sPublicAddr;
        return sGateIP;
    }

    /// <summary>Matches the Delphi helper's trailing space and minimum display width.</summary>
    public static string GenSpaceString(string sStr, int nSpaceCOunt)
    {
        // Delphi Length counts UTF-16 code units, not the legacy code-page
        // byte count used by the old managed projection.
        return sStr + new string(' ', Math.Max(0, nSpaceCOunt - sStr.Length) + 1);
    }

    public static void MainOutMessage(string sMsg)
    {
        lock (OutputLock)
            g_MainMsgList.Add("[" + DateTime.Now.ToString(CultureInfo.CurrentCulture) + "] " + sMsg);
    }

    /// <summary>Replacement seam for the original WM_COPYDATA call into GameCenter.</summary>
    public static void SendGameCenterMsg(ushort wIdent, string sSendMsg)
    {
        byte[] data = LegacyEncoding.GetBytes(sSendMsg + "\0");
        GameCenterMessageSender?.Invoke(wIdent, data);
    }

    public static bool CheckValidMac(string value) => value.Length == 32 && value.All(Uri.IsHexDigit);

    public static string MacToHex(byte[] macId)
    {
        if (macId.Length != 16) throw new ArgumentException("MAC identifier must contain 16 bytes.", nameof(macId));
        if (macId.All(b => b == 0)) return "";
        return Convert.ToHexString(macId);
    }

    public static int Date2MyDate(DateTime dt) => dt.Year * 10000 + dt.Month * 100 + dt.Day;

    public static DateTime MyDate2Date(int dt)
    {
        // Delphi TDateTime zero is 1899-12-30. TryEncodeDate leaves the
        // initialized Result unchanged when the packed date is invalid.
        DateTime zeroDate = new(1899, 12, 30);
        if (dt <= 10000000) return zeroDate;
        int y = dt / 10000, m = (dt - y * 10000) / 100, d = dt % 100;
        try { return new DateTime(y, m, d); }
        catch (ArgumentOutOfRangeException) { return zeroDate; }
    }

    // Source formula omits the usual +1 when the unsigned 32-bit tick counter wraps.
    public static uint tick_diff(uint tick_start, uint tick_end) =>
        tick_end >= tick_start ? tick_end - tick_start : unchecked(uint.MaxValue - tick_start + tick_end);

    public sealed class TSafeHashStringList : IDisposable
    {
        private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.SupportsRecursion);
        private readonly List<string> _items = [];
        public int Count { get { _lock.EnterReadLock(); try { return _items.Count; } finally { _lock.ExitReadLock(); } } }
        public void Add(string value) { _lock.EnterWriteLock(); try { _items.Add(value); } finally { _lock.ExitWriteLock(); } }
        public bool Contains(string value) { _lock.EnterReadLock(); try { return _items.Contains(value, StringComparer.OrdinalIgnoreCase); } finally { _lock.ExitReadLock(); } }
        public string[] ToArray() { _lock.EnterReadLock(); try { return _items.ToArray(); } finally { _lock.ExitReadLock(); } }
        public void Lock() => _lock.EnterWriteLock();
        public void UnLock() => _lock.ExitWriteLock();
        public void Dispose() => _lock.Dispose();
    }

    public static void HttpPost(byte btType, string param1, string param2, string param3,
        string param4, TResultEvent? resultEvent, int userInfo)
    {
        var synchronizationContext = SynchronizationContext.Current;
        _ = Task.Run(async () =>
        {
            string result = "";
            try
            {
                result = await ExecuteHttpAsync(btType, param1, param2, param3).ConfigureAwait(false);
            }
            catch
            {
                // WinInet path in the original leaves an empty response on transport failure.
            }
            if (resultEvent is null || btType == 0) return; // SMS callback is intentionally disabled in Delphi.
            void Raise() => resultEvent(result, param1, param2, param3, param4, userInfo);
            if (synchronizationContext is null) Raise();
            else synchronizationContext.Post(_ => Raise(), null);
        });
    }

    private static readonly HttpClient HttpClient = new(new HttpClientHandler
    {
        UseProxy = true,
        Proxy = WebRequest.DefaultWebProxy
    });

    private static async Task<string> ExecuteHttpAsync(byte type, string p1, string p2, string p3)
    {
        string url, body = "";
        switch (type)
        {
            case 0:
                url = "https://gm.gxxm2.com/gmserver/gmuser/client/sendSMS";
                body = "{\"mobile\":\"" + p1 + "\",\"code\":\"" + p2 + "\"}";
                break;
            case 1:
                url = "https://gm.gxxm2.com/gmserver/gmuser/client/realm";
                body = "{\"idcard\":\"" + p2 + "\",\"username\":\"" + p1 + "\"}";
                break;
            case 2:
                url = "http://checkuser.quickapi.net/v2/checkUserInfo?token=" + p1 + "&uid=" + p2 +
                      "&product_code=64424235419854008746518503196222" + (p3.Length == 0 ? "" : "&channel_code=" + p3);
                break;
            default:
                return "";
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        if (body.Length != 0) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead).ConfigureAwait(false);
        byte[] responseBytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        return Encoding.UTF8.GetString(responseBytes);
    }
}


