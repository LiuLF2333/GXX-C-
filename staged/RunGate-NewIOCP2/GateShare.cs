using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Managed port of the shared RunGate state from GateShare.pas.
///
/// The Delphi unit is also the process-wide owner of VCL controls, Win32
/// critical sections, RSA/WinLicense plug-ins and packed records supplied by
/// other units.  Those process-specific services are deliberately represented
/// by small managed collections and adapter callbacks here.  IPv4 values use
/// the source's comparison order (1.2.3.4 is 0x01020304), and all wire helpers
/// are little-endian.  Verify packed-record sizes against the target Delphi
/// build before using this class on a live protocol boundary.
/// </summary>
public static class GateShare
{
    // Delphi 10.3's AnsiString and BOM-less TStringList files use the active
    // Windows ANSI code page. Encoding.Default on modern .NET is UTF-8 instead.
    private static readonly Encoding LegacyAnsiEncoding = CreateLegacyAnsiEncoding();

    private static Encoding CreateLegacyAnsiEncoding()
    {
        if (!OperatingSystem.IsWindows()) return Encoding.Default;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = checked((int)GetACP());
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    public const int tRunGate = 8;
    public const string g_sUpdateTime = "2023-07-01";
    public const int GATEMAXSESSION = 1000;
    public const int MSGMAXLENGTH = 20000;
    public const int SENDCHECKSIZE = 512;
    public const int SENDCHECKSIZEMAX = 2048;
    public const uint RUN_GATE_MSG_CODE = 0xAABBCCDD;
    public const int HALF_SPEED_INTERVALS_COUNT = 200;
    public const int SPEED_INTERVALS_COUNT = HALF_SPEED_INTERVALS_COUNT * 2 + 1;
    public const string GateClass = "GameGate";
    public const string GateName = "游戏网关<IOCP6>";
    public const int MaxProcessBlacklist = 80;

    public const string StatusFail = "+FAIL/";
    public const string StatusGood = "+GOOD/";

    public enum BlockIpMethod { Disconnect, TempBlock, BlockList }
    public enum FilterSayMsgMode { AllBlock, SelfBlock, Close, DisableMessage, DisableMessageOrSystem }
    public enum ActionProcessMode { Delay, Rebound, Lost, Offline, FakeAttackPass, NoProcess }
    public enum SumActionProcessMode { None, Offline, LockUser }
    public enum AntiPlugActionMode
    {
        Hit, Spell, Walk, Run, Turn, CutMeat,
        WalkToHit, HitToWalk, RunToHit, HitToRun,
        WalkToSpell, SpellToWalk, RunToSpell, SpellToRun,
        TurnToHit, HitToTurn, TurnToSpell, SpellToTurn,
        CutMeatToHit, CutMeatToSpell, MoveToTurn, TurnToMove,
        MoveToCutMeat, CutMeatToMove, HitConcurrent, SpellConcurrent, MoveConcurrent
    }

    public enum BaseAction { Other, Hit, Spell, Walk, Run, Turn, CutMeat }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int PlugGetClientInfo(int clientId, IntPtr info);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlugAddLog(IntPtr data, int level);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlugSendSocket(int clientId, IntPtr message, IntPtr data, int dataLength);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int PlugEncodeDecode(IntPtr input, int inputLength, IntPtr output, ref int outputLength);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlugCloseClient(int clientId, uint delaySeconds, int code);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlugLockClient(int clientId, uint seconds);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlugSetClientPlugLoad(int clientId);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int PlugDoInit(IntPtr initRecord, int reload);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlugDoUninit();
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlugContext(int clientId);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlugRecvPacket(int clientId, IntPtr message, IntPtr data, int dataLength, ref int sendToM2);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlugShowConfigForm();

    /// <summary>Pack=1 plugin ABI record. Pointer-sized fields intentionally follow the target process bitness.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TRunGatePlugClientInfo
    {
        public long RecogId;
        public int MoveSpeed, AttackSpeed, SpellSpeed;
        // Delphi 10.3 Unicode Char is two bytes, even in this packed plug-in record.
        // Keep ushort arrays here; treating these fields as byte[16] shifts every
        // following field by 120 bytes and makes the callback ABI incompatible.
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16, ArraySubType = UnmanagedType.U2)] public ushort[] Account;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16, ArraySubType = UnmanagedType.U2)] public ushort[] ChrName;
        public int IpValue;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 24, ArraySubType = UnmanagedType.U2)] public ushort[] IpAddr;
        public int Port;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64, ArraySubType = UnmanagedType.U2)] public ushort[] MacId;
        [MarshalAs(UnmanagedType.I1)] public bool IsActive, IsLoginNotice, IsPlayGame;
        public IntPtr DataAdd;
        public uint DataLen, VerInfo;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 29)] public uint[] Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TPlugInitRecord
    {
        public IntPtr MainFormHandle;
        public PlugGetClientInfo? GetClientInfo;
        public PlugAddLog? AddMainLogMsg;
        public PlugSendSocket? SendDataToClient;
        public PlugEncodeDecode? EncodeBuffer;
        public PlugEncodeDecode? DecodeBuffer;
        public PlugCloseClient? CloseClient;
        public PlugLockClient? LockClient;
        public PlugSetClientPlugLoad? SetClientPlugLoad;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TAntiPlugAddData
    {
        public uint RunGateType, DllCrc, DllLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public byte[] RandomKey;
    }

    public struct TSockaddr
    {
        public uint IpAddress;
        public uint StartAttackTick;
        public int AttackCount;
        public int SocketHandle;
    }

    public struct TVersionNumber
    {
        public ushort Major, Minor, Release, Build;
        public override readonly string ToString() => $"{Major}.{Minor}.{Release}.{Build}";
    }

    public sealed class TAddressList : IDisposable
    {
        private readonly List<TSockaddr> _items = new();
        private readonly object _sync = new();
        public int Count { get { lock (_sync) return _items.Count; } }
        public TSockaddr this[int index] { get { lock (_sync) return _items[index]; } set { lock (_sync) _items[index] = value; } }
        public void Lock() => Monitor.Enter(_sync);
        public void UnLock() => Monitor.Exit(_sync);
        public void Clear() { lock (_sync) _items.Clear(); }
        public TSockaddr? Find(string ip)
        {
            if (!TryIp(ip, out var value)) return null;
            lock (_sync) { var i = _items.FindIndex(x => x.IpAddress == value); return i < 0 ? null : _items[i]; }
        }
        public int FindIndex(string ip)
        {
            if (!TryIp(ip, out var value)) return -1;
            lock (_sync) return _items.FindIndex(x => x.IpAddress == value);
        }
        public TSockaddr Add(string ip)
        {
            if (!TryIp(ip, out var value)) return default;
            lock (_sync)
            {
                var i = _items.FindIndex(x => x.IpAddress == value);
                if (i >= 0) return _items[i];
                var item = new TSockaddr { IpAddress = value };
                _items.Add(item);
                return item;
            }
        }
        public void Delete(string ip) { lock (_sync) { var i = FindIndexUnsafe(ip); if (i >= 0) _items.RemoveAt(i); } }
        public void DeleteIndex(int index) { lock (_sync) if ((uint)index < (uint)_items.Count) _items.RemoveAt(index); }
        public void Dispose() => Clear();
        private int FindIndexUnsafe(string ip) => TryIp(ip, out var value) ? _items.FindIndex(x => x.IpAddress == value) : -1;
    }

    public sealed class TAddressListEx : IDisposable
    {
        private readonly List<TAddressInfo> _items = new();
        private readonly object _sync = new();
        public int Count { get { lock (_sync) return _items.Count; } }
        public TAddressInfo this[int index] { get { lock (_sync) return _items[index]; } set { lock (_sync) _items[index] = value; } }
        public void Lock() => Monitor.Enter(_sync);
        public void UnLock() => Monitor.Exit(_sync);
        public void Clear() { lock (_sync) _items.Clear(); }
        public TAddressInfo? Find(string ip)
        {
            if (!TryIp(ip, out var value)) return null;
            lock (_sync) { var i = _items.FindIndex(x => x.IpAddress == value); return i < 0 ? null : _items[i]; }
        }
        public TAddressInfo? Add(string ip)
        {
            if (!TryIp(ip, out var value)) return null;
            lock (_sync)
            {
                var i = _items.FindIndex(x => x.IpAddress == value);
                if (i >= 0) return _items[i];
                var item = new TAddressInfo { IpAddress = value, Ip = ip };
                _items.Add(item);
                return item;
            }
        }
        public void Delete(TAddressInfo item) { lock (_sync) _items.Remove(item); }
        public void Update(TAddressInfo item) { lock (_sync) { var i = _items.FindIndex(x => x.IpAddress == item.IpAddress); if (i >= 0) _items[i] = item; } }
        public void Dispose() => Clear();
    }

    public struct TAddressInfo
    {
        public string Ip;
        public uint IpAddress;
        public int Count;
        public uint IpCountTick1;
        public int IpCount1;
        public uint IpCountTick2;
        public int IpCount2;
        public uint DenyTick;
        public int IpDenyCount;
    }

    public class TSafeStringList : IDisposable
    {
        private readonly List<string> _items = new();
        private readonly object _sync = new();
        public int Count { get { lock (_sync) return _items.Count; } }
        public string this[int index] { get { lock (_sync) return _items[index]; } set { lock (_sync) _items[index] = value; } }
        public void Lock() => Monitor.Enter(_sync);
        public void UnLock() => Monitor.Exit(_sync);
        public int IndexOf(string value) { lock (_sync) return _items.FindIndex(x => string.Equals(x, value, StringComparison.Ordinal)); }
        public void Add(string value) { lock (_sync) _items.Add(value); }
        public void Clear() { lock (_sync) _items.Clear(); }
        public void LoadFromFile(string path) { var lines = File.Exists(path) ? File.ReadAllLines(path, LegacyAnsiEncoding) : Array.Empty<string>(); lock (_sync) { _items.Clear(); _items.AddRange(lines); } }
        public void SaveToFile(string path) { lock (_sync) File.WriteAllLines(path, _items, LegacyAnsiEncoding); }
        public string[] Snapshot() { lock (_sync) return _items.ToArray(); }
        public void Dispose() => Clear();
    }

    public sealed class TSafeHashStringList : TSafeStringList { }

    public struct TProcessInfo
    {
        public string ProcessName;
        public string ProcessMD5;
    }

    public sealed class TProcessBlacklist : IDisposable
    {
        private readonly List<TProcessInfo> _items = new();
        private readonly object _sync = new();
        public int MaxCount { get; } = MaxProcessBlacklist;
        public int Count { get { lock (_sync) return _items.Count; } }
        public void Lock() => Monitor.Enter(_sync);
        public void UnLock() => Monitor.Exit(_sync);
        public TProcessInfo? Find(string md5) { lock (_sync) { var i = _items.FindIndex(x => string.Equals(x.ProcessMD5, md5, StringComparison.OrdinalIgnoreCase)); return i < 0 ? null : _items[i]; } }
        public TProcessInfo? Add(string name, string md5) { lock (_sync) { if (_items.Count >= MaxCount || _items.Any(x => string.Equals(x.ProcessMD5, md5, StringComparison.OrdinalIgnoreCase))) return null; var p = new TProcessInfo { ProcessName = name, ProcessMD5 = md5.ToUpperInvariant() }; _items.Add(p); return p; } }
        public void Delete(TProcessInfo item) { lock (_sync) _items.Remove(item); }
        public TProcessInfo[] Snapshot() { lock (_sync) return _items.ToArray(); }
        public void Clear() { lock (_sync) _items.Clear(); }
        public void Dispose() => Clear();
    }

    public struct TIpSection { public uint BeginAddress, EndAddress; }

    public struct TAntiPlugAction
    {
        public bool Enabled, ProcessScript, ShowHint, Debug;
        public uint Interval;
        public ActionProcessMode ProcessMode;
        public SumActionProcessMode SumProcessMode;
        public string HintText;
        public int CompensationValue;
    }

    public sealed class TAntiPlugConfig
    {
        public TAntiPlugAction[] ActionList { get; } = Enumerable.Range(0, (int)AntiPlugActionMode.MoveConcurrent + 1).Select(_ => new TAntiPlugAction()).ToArray();
        public byte MessageType, MessageForeColor = 0xFF, MessageBackColor = 0x38;
        public int LockTime = 5;
        public bool SaveLockStatus = true;
        public bool ShowLockLog;
        public string ShowLockMessage = "超速已经被锁定(原因：%s)，%d秒后自动解锁！";
        public uint UserShopSearchInterval = 200, UserShopBuyInterval = 200, TakeOnItemInterval = 200, DealTryAttackInterval = 1500, BrutalAttackInterval = 700;
        public bool UserShopSearchShowHint = true, UserShopBuyShowHint = true, TakeOnItemShowHint = true, DealTryAttackShowHint = true, BrutalAttackShowHint = true;
        public bool ContinueSpeedCloseSocket;
        public int ContinueSpeedCount = 4, SumSpeedCheckTime = 20, SumSpeedMaxCount = 5;
        public int CollectCount = 15, SpeedValue = 9;
        public uint ContinueSpeedPassIncTime = 30;
        public ushort ClientUploadPickItemsTime = 30;
    }

    public struct TGameSpeed
    {
        public uint[] Ticks;
        public int[] DelayCount;
        public bool[] WantZeroCounts;
        public uint DealTryTick, AttackTick, MooteboTick, ShopItemSearchTick, UserShopItemSearchTick, UserShopBuyTick, TakeOnItemTick, HeroTakeOnItemTick;
        public uint OldLastRunTick, OldLastWalkTick, RepairRunTick, RepairWalkTick, RepairHitTick, RepairSpellTick, StartSpeedTick;
        public bool ContinueSpeed;
        public static TGameSpeed Create() => new() { Ticks = new uint[(int)AntiPlugActionMode.MoveConcurrent + 1], DelayCount = new int[(int)AntiPlugActionMode.MoveConcurrent + 1], WantZeroCounts = new bool[(int)AntiPlugActionMode.MoveConcurrent + 1] };
    }

    public struct TItemCDTime { public uint NormalHP, NormalMP, NormalHPMP, SpecialHP, SpecialMP, SpecialHPMP, Other; }
    public sealed class TEatItemCDConfig { public TItemCDTime[] Hum { get; } = new TItemCDTime[3]; public TItemCDTime[] Hero { get; } = new TItemCDTime[3]; }
    public struct GateDefaultMessage { public long Recog; public ushort Ident, Param, Tag, Series; }

    public static readonly TAntiPlugConfig Config = CreateDefaultConfig();
    public static readonly TAddressList CurrentIpList = new();
    public static readonly TAddressList TempIpList = new();
    public static readonly TAddressList BlockIpList = new();
    public static readonly TAddressList AttackIpList = new();
    public static readonly TAddressListEx CurrentIpInfoList = new();
    public static readonly TSafeStringList TempMacList = new();
    public static readonly TSafeStringList BlockMacList = new();
    public static readonly TSafeStringList FyDenyMacList = new();
    public static readonly TSafeStringList FyDownDenyMacList = new();
    public static readonly TAddressList FyDenyIpList = new();
    public static readonly TAddressList FyPassIpList = new();
    public static readonly TAddressList FyDownDenyIpList = new();
    public static readonly TAddressList FyDownPassIpList = new();
    public static readonly List<TIpSection> IpSectionList = new();
    public static readonly TSafeStringList DbAddressList = new();
    public static readonly TSafeStringList WordFilterList = new();
    public static readonly TSafeStringList NoVerifyCharacterList = new();
    public static readonly TProcessBlacklist ProcessBlacklist = new();
    public static readonly List<string> MainLogStrings = new();
    public static readonly List<string> IocpLogStrings = new();
    public static readonly ushort[][] ActionSpeedIntervals = Enumerable.Range(0, (int)AntiPlugActionMode.MoveConcurrent + 1).Select(_ => new ushort[SPEED_INTERVALS_COUNT]).ToArray();
    public static readonly bool[] SendSpeedIntervalsToClient = new bool[(int)AntiPlugActionMode.MoveConcurrent + 1];
    public static readonly string[] ActionIntervalsFileNames =
    {
        "HitIntervals.ini", "SpellIntervals.ini", "WalkIntervals.ini", "RunIntervals.ini", "", "",
        "WalkToHitIntervals.ini", "HitToWalkIntervals.ini", "RunToHitIntervals.ini", "HitToRunIntervals.ini",
        "WalkToSpellIntervals.ini", "SpellToWalkIntervals.ini", "RunToSpellIntervals.ini", "SpellToRunIntervals.ini",
        "TurnToHitIntervals.ini", "", "TurnToSpellIntervals.ini", "", "CutMeatToHitIntervals.ini", "CutMeatToSpellIntervals.ini",
        "", "TurnToMoveIntervals.ini", "", "CutMeatToMoveIntervals.ini", "", "", ""
    };
    public static readonly string[] AntiPlugActionModeNames =
    {
        "攻击间隔  ", "魔法间隔  ", "走路间隔  ", "跑步间隔  ", "转向间隔  ", "挖肉间隔  ",
        "走路→攻击", "攻击→走路", "跑步→攻击", "攻击→跑步", "走路→魔法", "魔法→走路", "跑步→魔法", "魔法→跑步",
        "转向→攻击", "攻击→转向", "转向→魔法", "魔法→转向", "挖肉→攻击", "挖肉→魔法", "移动→转向", "转向→移动",
        "移动→挖肉", "挖肉→移动", "攻击并发数", "魔法并发数", "移动并发数"
    };
    public static byte[] SendToClientSpeedIntervalsText = Array.Empty<byte>();
    public static int SendToClientSpeedIntervalsLength;
    public static byte ShowLogLevel = 3;
    public static int MaxConnectionsPerIp = 50;
    public static uint IpCountLimitTime1 = 1000, IpCountLimit1 = 20, IpCountLimitTime2 = 3000, IpCountLimit2 = 40;
    public static uint DefenseLevel = 1;
    public static uint DefenseToLevel1AttackCount = 3, RestoreDefenseAfterSeconds = 120, AutoClearTempAfterSeconds = 120;
    public static uint MaxClientPacketAccumulation = 600, KeepConnectTimeoutSeconds = 30;
    public static int MaxClientPacketSize = 512, MaxClientPacketCount = 200, MaxClientMessageCount = 100;
    public static bool FilterSayMessage = true, SayMessageControl;
    public static FilterSayMsgMode FilterSayMode = FilterSayMsgMode.DisableMessage;
    public static uint SayMaxLength = 70, SayIntervalMilliseconds = 3000, SayMaxCount = 2, SayDisableSeconds = 10;
    public static int VerifyCodeErrorCount = 3, VerifyCodeRefreshCount = 4, VerifyCodeWaitSeconds = 60;
    public static bool OpenVerifyCode;
    public static string ServerAddress = "127.0.0.1", GateAddress = "0.0.0.0", ClientPassword = "BmM2";
    public static ushort ServerPort = 5000, GatePort = 7200, DatabasePort = 27201;
    public static Func<byte[], byte[]>? ProcessBlacklistRsaEncrypt;
    public static byte[] ProcessBlacklistCompressed = Array.Empty<byte>();
    public static byte[] ProcessBlacklistMd5 = Array.Empty<byte>();
    public static Action<ushort, byte[]>? GameCenterMessageSender;
    public const string ProcessBlacklistPublicModulus = "597A185BA5F22A014F50B453E647C0C5";
    public const string ProcessBlacklistPublicExponent = "CF2C34C6204626E70E493F5B37930363";
    public static string FyDenyIpFileName = @"D:\MirServer\Mir200\Envir\QuestDiary\KickList.txt";
    public static string FyPassIpFileName = @"D:\MirServer\Mir200\Envir\QuestDiary\绿色通道.txt";
    public static string FyDenyMacFileName = @"D:\MirServer\Mir200\Envir\DenyMachineIDList.txt";
    public static BlockIpMethod BlockMethod = BlockIpMethod.Disconnect;
    public static string WordFilterFileName = "WordFilter.txt";
    public static string NoVerifyCharacterFileName = "";
    public static event Action<string, int>? MainLog;
    public static event Action<string>? IocpLog;

    static GateShare() => InitIntervals();

    public static bool ActionModeUseSpeedIntervals(AntiPlugActionMode mode) => mode switch
    {
        AntiPlugActionMode.Hit or AntiPlugActionMode.Spell or AntiPlugActionMode.Walk or AntiPlugActionMode.Run or
        AntiPlugActionMode.WalkToHit or AntiPlugActionMode.HitToWalk or AntiPlugActionMode.RunToHit or AntiPlugActionMode.HitToRun or
        AntiPlugActionMode.WalkToSpell or AntiPlugActionMode.SpellToWalk or AntiPlugActionMode.RunToSpell or AntiPlugActionMode.SpellToRun or
        AntiPlugActionMode.TurnToHit or AntiPlugActionMode.TurnToSpell or AntiPlugActionMode.CutMeatToHit or AntiPlugActionMode.CutMeatToSpell or
        AntiPlugActionMode.TurnToMove or AntiPlugActionMode.CutMeatToMove => true,
        _ => false
    };

    public static void InitIntervals()
    {
        ushort[] initial = { 1000, 1000, 1000, 1000, 0, 0, 540, 600, 540, 600, 540, 1200, 540, 1200, 250, 0, 250, 0, 250, 250, 0, 250, 0, 250, 0, 0, 0 };
        for (var i = 0; i < ActionSpeedIntervals.Length; i++) Array.Fill(ActionSpeedIntervals[i], initial[i]);
    }

    public static void RebuildSendToClientSpeedIntervalsText()
    {
        using var raw = new MemoryStream();
        raw.Write(SendSpeedIntervalsToClient.Select(x => (byte)(x ? 1 : 0)).ToArray());
        var intervalBytes = new byte[2];
        for (var i = 0; i < SendSpeedIntervalsToClient.Length; i++)
            if (SendSpeedIntervalsToClient[i]) foreach (var value in ActionSpeedIntervals[i]) { BinaryPrimitives.WriteUInt16LittleEndian(intervalBytes, value); raw.Write(intervalBytes); }
        var data = raw.ToArray();
        using var output = new MemoryStream();
        using (var z = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data);
        SendToClientSpeedIntervalsText = output.ToArray();
        SendToClientSpeedIntervalsLength = data.Length;
    }

    public static void AddTempBlockIP(string ip) { TempIpList.Add(ip); }
    public static void AddBlockIP(string ip) { BlockIpList.Add(ip); }
    public static void AddTempBlockMac(string mac) { if (TempMacList.IndexOf(mac) < 0) TempMacList.Add(mac); }
    public static void AddBlockMac(string mac) { if (BlockMacList.IndexOf(mac) < 0) BlockMacList.Add(mac); }

    public static void AddMainLogMsg(string message, int level, bool addTime = true)
    {
        if (level > ShowLogLevel) return;
        var value = addTime ? $"[{DateTime.Now:HH:mm:ss}] {message}" : message;
        lock (MainLogStrings) MainLogStrings.Add(value);
        MainLog?.Invoke(value, level);
    }
    public static void AddIOCPLogMsg(string message)
    {
        var value = $"[{DateTime.Now:HH:mm:ss}] {message}";
        lock (IocpLogStrings) IocpLogStrings.Add(value);
        IocpLog?.Invoke(value);
    }

    public static uint tick_diff(uint start, uint end) => end >= start ? end - start : uint.MaxValue - start + end;
    public static uint MyGetTickCount() => unchecked((uint)Environment.TickCount);

    public static uint IP2Long(string ip) => TryIp(ip, out var value) ? value : uint.MaxValue;
    public static string Long2IP(uint value) => new IPAddress(new byte[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value }).ToString();

    public static bool CheckInFYDenyIPList(string ip) => FyDenyIpList.FindIndex(ip) >= 0 || FyDownDenyIpList.FindIndex(ip) >= 0;
    public static bool CheckInFYPassIPList(string ip) => FyPassIpList.FindIndex(ip) >= 0 || FyDownPassIpList.FindIndex(ip) >= 0;
    public static bool IsBlockIP(string ip)
    {
        if (TempIpList.FindIndex(ip) >= 0 || BlockIpList.FindIndex(ip) >= 0) return true;
        var value = IP2Long(ip); lock (IpSectionList) return IpSectionList.Any(x => value >= x.BeginAddress && value <= x.EndAddress);
    }
    public static bool IsBlockMac(string mac) => TempMacList.IndexOf(mac) >= 0 || BlockMacList.IndexOf(mac) >= 0 || FyDenyMacList.IndexOf(mac) >= 0 || FyDownDenyMacList.IndexOf(mac) >= 0;

    public static bool IsConnLimited(string ip)
    {
        if (DefenseLevel == 0) DefenseLevel = 1;
        var now = MyGetTickCount();
        CurrentIpInfoList.Lock();
        try
        {
            var info = CurrentIpInfoList.Find(ip);
            if (info is null) { var added = CurrentIpInfoList.Add(ip); if (added.HasValue) { var first = added.Value; first.Count = 1; CurrentIpInfoList.Update(first); } return false; }
            var value = info.Value; value.Count++;
            if (tick_diff(value.IpCountTick1, now) < IpCountLimitTime1) value.IpCount1++; else { value.IpCountTick1 = now; value.IpCount1 = 0; }
            if (tick_diff(value.IpCountTick2, now) < IpCountLimitTime2) value.IpCount2++; else { value.IpCountTick2 = now; value.IpCount2 = 0; }
            CurrentIpInfoList.Update(value);
            return (uint)value.IpCount1 >= IpCountLimit1 * DefenseLevel || (uint)value.IpCount2 >= IpCountLimit2 * DefenseLevel || value.Count > MaxConnectionsPerIp;
        }
        finally { CurrentIpInfoList.UnLock(); }
    }

    public static int GetAttackCountOfIP(string ip) => AttackIpList.Find(ip)?.AttackCount ?? 0;
    public static int GetConnectCountOfIP(string ip) => CurrentIpInfoList.Find(ip)?.Count ?? 0;

    public static bool IsHexString(string value) => !string.IsNullOrEmpty(value) && value.All(Uri.IsHexDigit);
    // Delphi's parameter is AnsiString, so conversion uses the active Windows
    // code page. Latin-1 silently corrupts non-Western characters (for example
    // Chinese ACP bytes become '?') before the hexadecimal representation.
    public static string StrToHexEx(string value) => Convert.ToHexString(LegacyAnsiEncoding.GetBytes(value));
    public static string StrToHexEx(ReadOnlySpan<byte> value) => Convert.ToHexString(value);
    public static bool HexToStrEx(string hex, Span<byte> output, out int written)
    {
        written = 0;
        if (hex.Length % 2 != 0 || !IsHexString(hex) || output.Length < hex.Length / 2) return false;
        try { var bytes = Convert.FromHexString(hex); bytes.AsSpan().CopyTo(output); written = bytes.Length; return true; } catch (FormatException) { return false; }
    }
    public static bool HexToStrEx(string hex, out string output)
    {
        output = string.Empty;
        if (hex.Length % 2 != 0 || !IsHexString(hex)) return false;
        try { output = LegacyAnsiEncoding.GetString(Convert.FromHexString(hex)); return true; } catch (FormatException) { return false; }
    }

    public static void LoadFilterSayMsgFile() { if (File.Exists(WordFilterFileName)) WordFilterList.LoadFromFile(WordFilterFileName); AddMainLogMsg("加载文字过滤信息完成", 4); }
    public static bool ReadFYDenyMACListFile(string? fileName = null) { FyDenyMacList.Clear(); return LoadList(fileName ?? FyDenyMacFileName, FyDenyMacList, false); }
    public static bool ReadFYDenyIPListFile(string? fileName = null) { FyDenyIpList.Clear(); return LoadIpList(fileName ?? FyDenyIpFileName, FyDenyIpList); }
    public static bool ReadFYPassIPListFile(string? fileName = null) { FyPassIpList.Clear(); return LoadIpList(fileName ?? FyPassIpFileName, FyPassIpList); }
    public static bool LoadNoVerifyChrList() { NoVerifyCharacterList.Clear(); return LoadList(NoVerifyCharacterFileName, NoVerifyCharacterList, false); }
    public static Func<string, string, string, string?>? PasswordPrompt;
    public static string InputPassword(string caption, string prompt, string defaultValue = "") => PasswordPrompt?.Invoke(caption, prompt, defaultValue) ?? defaultValue;
    public static void LoadBlockIPFile(string? fileName = null) => LoadIpList(fileName ?? Path.Combine(AppContext.BaseDirectory, "BlockIPList.txt"), BlockIpList);
    public static void SaveBlockIPList(string? fileName = null) => File.WriteAllLines(fileName ?? Path.Combine(AppContext.BaseDirectory, "BlockIPList.txt"), Enumerable.Range(0, BlockIpList.Count).Select(i => Long2IP(BlockIpList[i].IpAddress)), LegacyAnsiEncoding);
    public static void LoadBlockMacFile(string? fileName = null) => LoadList(fileName ?? Path.Combine(AppContext.BaseDirectory, "BlockMacList.txt"), BlockMacList, false);
    public static void SaveBlockMacList(string? fileName = null) => File.WriteAllLines(fileName ?? Path.Combine(AppContext.BaseDirectory, "BlockMacList.txt"), BlockMacList.Snapshot(), LegacyAnsiEncoding);

    public static void LoadIPSectionList(string? fileName = null)
    {
        var path = fileName ?? Path.Combine(AppContext.BaseDirectory, "IPSectionList.txt");
        lock (IpSectionList)
        {
            IpSectionList.Clear();
            if (!File.Exists(path)) return;
            foreach (var line in File.ReadAllLines(path, LegacyAnsiEncoding))
            {
                var separator = line.IndexOf('\b');
                if (separator <= 0 || !TryIp(line[..separator].Trim(), out var begin) || !TryIp(line[(separator + 1)..].Trim(), out var end) ||
                    begin == uint.MaxValue || end == uint.MaxValue || begin > end) continue;
                IpSectionList.Add(new TIpSection { BeginAddress = begin, EndAddress = end });
            }
        }
    }

    public static void SaveIPSectionList(string? fileName = null)
    {
        var path = fileName ?? Path.Combine(AppContext.BaseDirectory, "IPSectionList.txt");
        string[] lines;
        lock (IpSectionList) lines = IpSectionList.Select(x => Long2IP(x.BeginAddress) + '\b' + Long2IP(x.EndAddress)).ToArray();
        File.WriteAllLines(path, lines, LegacyAnsiEncoding);
    }

    public static void LoadDBAddressTable(string? fileName = null)
    {
        var path = fileName ?? Path.Combine(AppContext.BaseDirectory, "!addrtable.txt");
        DbAddressList.Clear();
        if (!File.Exists(path)) return;
        foreach (var line in File.ReadAllLines(path, LegacyAnsiEncoding).Select(x => x.Trim()).Where(x => x.Length > 0 && !x.StartsWith(';')))
            if (DbAddressList.IndexOf(line) < 0) DbAddressList.Add(line);
    }

    public static bool LoadProcessBlacklist(string? fileName = null)
    {
        var path = fileName ?? Path.Combine(AppContext.BaseDirectory, "ProcessBlacklist.txt");
        if (!File.Exists(path)) return false;
        ProcessBlacklist.Lock();
        try
        {
        foreach (var line in File.ReadAllLines(path, LegacyAnsiEncoding).Select(x => x.Trim()).Where(x => x.Length > 0 && !x.StartsWith(';')))
            {
                var split = line.IndexOf('|');
                if (split <= 0) continue;
                var md5 = line[(split + 1)..];
                if (md5.Length == 32 && IsHexString(md5)) ProcessBlacklist.Add(line[..split], md5);
            }
        }
        finally { ProcessBlacklist.UnLock(); }
        RebuildProcessBlacklist();
        return true;
    }

    public static void SaveProcessBlacklist(string? fileName = null)
    {
        var path = fileName ?? Path.Combine(AppContext.BaseDirectory, "ProcessBlacklist.txt");
        File.WriteAllLines(path, ProcessBlacklist.Snapshot().Select(x => x.ProcessName + "|" + x.ProcessMD5), LegacyAnsiEncoding);
    }

    public static void RebuildProcessBlacklist()
    {
        var hashes = ProcessBlacklist.Snapshot().Take(MaxProcessBlacklist).Select(x => Convert.FromHexString(x.ProcessMD5)).ToArray();
        if (hashes.Length == 0) { ProcessBlacklistCompressed = Array.Empty<byte>(); ProcessBlacklistMd5 = new byte[16]; return; }
        if (ProcessBlacklistRsaEncrypt is null) throw new InvalidOperationException("GateShare's LockBox RSA compatibility adapter must be provided to rebuild the process-blacklist wire payload.");
        var input = hashes.SelectMany(x => x).ToArray();
        var encrypted = ProcessBlacklistRsaEncrypt(input);
        using var output = new MemoryStream();
        using (var z = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true)) z.Write(encrypted);
        ProcessBlacklistCompressed = output.ToArray();
        ProcessBlacklistMd5 = System.Security.Cryptography.MD5.HashData(ProcessBlacklistCompressed);
    }

    public static void SendGameCenterMsg(ushort ident, string message)
    {
        // Native transport is WM_COPYDATA with MakeLong(8, ident) and NUL-terminated ANSI bytes.
        GameCenterMessageSender?.Invoke(ident, LegacyAnsiEncoding.GetBytes(message + '\0'));
    }

    public static byte[] EncodeRunGateMsg(GateDefaultMessage message, ReadOnlySpan<byte> data)
    {
        var output = new byte[24 + data.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(0, 4), RUN_GATE_MSG_CODE);
        BinaryPrimitives.WriteUInt32LittleEndian(output.AsSpan(4, 4), (uint)data.Length);
        BinaryPrimitives.WriteInt64LittleEndian(output.AsSpan(8, 8), message.Recog);
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(16, 2), message.Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(18, 2), message.Param);
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(20, 2), message.Tag);
        BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(22, 2), message.Series);
        data.CopyTo(output.AsSpan(24));
        return output;
    }

    public static TVersionNumber GetFileVersionNumber(string fileName)
    {
        var info = FileVersionInfo.GetVersionInfo(fileName);
        var v = info.FileVersion?.Split('.') ?? Array.Empty<string>();
        ushort Parse(int i) => i < v.Length && ushort.TryParse(v[i], out var n) ? n : (ushort)0;
        return new TVersionNumber { Major = Parse(0), Minor = Parse(1), Release = Parse(2), Build = Parse(3) };
    }
    public static string GetFileVersionStr(string fileName) => GetFileVersionNumber(fileName).ToString();

    private static bool LoadList(string fileName, TSafeStringList target, bool requireIp)
    {
        if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName)) return false;
        target.Clear(); foreach (var line in File.ReadAllLines(fileName, LegacyAnsiEncoding).Select(x => x.Trim()).Where(x => x.Length > 0)) if (!requireIp || TryIp(line, out _)) target.Add(line); return true;
    }
    private static bool LoadIpList(string fileName, TAddressList target)
    {
        if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName)) return false;
        target.Clear(); foreach (var line in File.ReadAllLines(fileName, LegacyAnsiEncoding).Select(x => x.Trim())) if (TryIp(line, out _)) target.Add(line); return true;
    }
    private static bool TryIp(string ip, out uint value)
    {
        value = 0;
        if (!IPAddress.TryParse(ip, out var address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        var b = address.GetAddressBytes(); value = BinaryPrimitives.ReadUInt32BigEndian(b); return true;
    }

    private static TAntiPlugConfig CreateDefaultConfig()
    {
        var config = new TAntiPlugConfig();
        var intervals = new uint[] { 0, 1200, 540, 540, 100, 620, 540, 600, 540, 600, 540, 1200, 540, 1200, 250, 250, 250, 250, 250, 250, 250, 250, 250, 250, 1, 1, 1 };
        for (var i = 0; i < config.ActionList.Length; i++)
        {
            var mode = i is 0 or 1 or 6 or 8 or 10 or 12 or >= 24 ? ActionProcessMode.FakeAttackPass : i is >= 14 and <= 23 ? ActionProcessMode.Offline : ActionProcessMode.Rebound;
            var hint = i switch
            {
                0 => "[提示]: 您的【攻击】速度出现异常", 1 => "[提示]: 您的【魔法】速度出现异常", 2 => "[提示]: 您的【走路】速度出现异常", 3 => "[提示]: 您的【跑步】速度出现异常",
                4 => "[提示]: 您的【转向】速度出现异常", 5 => "[提示]: 您的【挖肉】速度出现异常", 6 => "[提示]: 您的【走动攻击】速度出现异常", 8 => "[提示]: 您的【跑动攻击】速度出现异常",
                10 => "[提示]: 您的【走动魔法】速度出现异常", 12 => "[提示]: 您的【跑动魔法】速度出现异常", >= 24 => "[提示]: 请爱护游戏环境，关闭加速外挂重新登陆", _ => "[提示]: 您的游戏速度出现异常"
            };
            config.ActionList[i] = new TAntiPlugAction { Interval = intervals[i], ProcessMode = mode, HintText = hint, SumProcessMode = SumActionProcessMode.None };
        }
        config.DealTryAttackInterval = 1500;
        config.BrutalAttackInterval = 700;
        return config;
    }
}
