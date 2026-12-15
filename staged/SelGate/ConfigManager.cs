using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>INI operations used by SelGate's configuration manager.</summary>
/// <remarks>
/// The host can bind this to the Win32 profile APIs/TIniFile used by the Delphi application.
/// Reads and writes are deliberately typed because Delphi's TIniFile integer and float
/// conversions raise on malformed values and its boolean storage is numeric.
/// </remarks>
public interface ISelGateIniFile : IDisposable
{
    string ReadString(string section, string ident, string defaultValue);
    void WriteString(string section, string ident, string value);
    int ReadInteger(string section, string ident, int defaultValue);
    void WriteInteger(string section, string ident, int value);
    bool ReadBool(string section, string ident, bool defaultValue);
    void WriteBool(string section, string ident, bool value);
    double ReadFloat(string section, string ident, double defaultValue);
    void WriteFloat(string section, string ident, double value);
}

/// <summary>One entry in the fixed-size SelGate server/gateway table.</summary>
public sealed record TGameGateList(string ServerAddress, int ServerPort, int GatePort);

/// <summary>
/// Managed port of SelGate/ConfigManager.pas. It retains the source defaults, eager insertion
/// of missing INI values, old [SelGate] compatibility, and the two SaveConfig sections.
/// </summary>
/// <remarks>
/// Delphi TIniFile and the global synchronization object belong to the host; the INI is supplied
/// through <see cref="ISelGateIniFile"/>. The staged TSyncObj wrapper preserves the inherited
/// recursive Lock/Unlock operations used by existing host code.
/// </remarks>
public sealed class TConfigMgr : ISelGateConfig, IIpAddrFilterSettings, IDisposable
{
    public const int MaxServerCount = 32;
    private static readonly Encoding DelphiAnsiEncoding = CreateDelphiAnsiEncoding();

    private readonly ISelGateIniFile _ini;
    private readonly TSyncObj _sync = new();
    private readonly TGameGateList[] _gameGateList = new TGameGateList[MaxServerCount + 1];
    private bool _disposed;

    public TConfigMgr(ISelGateIniFile ini)
    {
        _ini = ini ?? throw new ArgumentNullException(nameof(ini));

        Title = string.Empty;
        ShowLogLevel = 3;
        GateCount = 1;
        for (int i = 1; i <= MaxServerCount; i++)
            _gameGateList[i] = new TGameGateList("127.0.0.1", 5100, 7100 + i - 1);

        PacketSettings = new PacketRuleSettings();
        // These defaults are part of TConfigMgr's constructor, not the INI profile.
        PacketSettings.MaxConnectOfIp = 20;
        PacketSettings.ClientTimeoutMilliseconds = 180_000;
        PacketSettings.NormalClientPacketSize = 700;
        PacketSettings.MaxClientPacketCount = 20;
        PacketSettings.CheckNullSession = true;
        PacketSettings.KickOverPacketSize = true;
        CheckNewIdOfIp = true;
        OverSpeedSendBack = false;
        KickOverSpeed = false;
        BlockMethod = BlockIpMethod.Disconnect;
        CheckNewIdOfIpLimit = 5;
    }

    public string Title { get; set; }
    public int ShowLogLevel { get; set; }
    public int GateCount { get; set; }
    public PacketRuleSettings PacketSettings { get; }

    /// <summary>Retains the lock operations inherited from Delphi's TSyncObj base class.</summary>
    public void Lock() => _sync.Lock();
    public void Unlock() => _sync.Unlock();

    public bool CheckNewIdOfIp { get; set; }
    public bool CheckNullSession
    {
        get => PacketSettings.CheckNullSession;
        set => PacketSettings.CheckNullSession = value;
    }
    public bool OverSpeedSendBack { get; set; }
    public bool DefenceCcPacket
    {
        get => PacketSettings.DefenceCcPacket;
        set => PacketSettings.DefenceCcPacket = value;
    }
    public bool KickOverSpeed { get; set; }
    public bool KickOverPacketSize
    {
        get => PacketSettings.KickOverPacketSize;
        set => PacketSettings.KickOverPacketSize = value;
    }
    public int CheckNewIdOfIpLimit { get; set; }
    int IIpAddrFilterSettings.CheckNewIdOfIpThreshold => CheckNewIdOfIpLimit;
    public BlockIpMethod BlockMethod { get; set; }

    // Names and units match the original data members for convenient host binding.
    public int MaxConnectOfIp
    {
        get => PacketSettings.MaxConnectOfIp;
        set => PacketSettings.MaxConnectOfIp = value;
    }
    public int ClientTimeoutMilliseconds
    {
        get => PacketSettings.ClientTimeoutMilliseconds;
        set => PacketSettings.ClientTimeoutMilliseconds = value;
    }
    public int NormalClientPacketSize
    {
        get => PacketSettings.NormalClientPacketSize;
        set => PacketSettings.NormalClientPacketSize = value;
    }
    public int MaxClientPacketCount
    {
        get => PacketSettings.MaxClientPacketCount;
        set => PacketSettings.MaxClientPacketCount = value;
    }

    public TGameGateList GetGameGate(int oneBasedIndex)
    {
        ValidateGateIndex(oneBasedIndex);
        return _gameGateList[oneBasedIndex];
    }

    public void SetGameGate(int oneBasedIndex, TGameGateList value)
    {
        ValidateGateIndex(oneBasedIndex);
        ArgumentNullException.ThrowIfNull(value);
        _gameGateList[oneBasedIndex] = value with { ServerAddress = FitDelphiShortString(value.ServerAddress) };
    }

    public SelGateAddress GetGate(int oneBasedIndex)
    {
        TGameGateList gate = GetGameGate(oneBasedIndex);
        return new SelGateAddress(gate.ServerAddress, gate.ServerPort, gate.GatePort);
    }

    public string ReadString(string section, string ident, string defaultValue)
    {
        string loaded = _ini.ReadString(section, ident, string.Empty);
        if (loaded.Length == 0)
        {
            _ini.WriteString(section, ident, defaultValue);
            return defaultValue;
        }
        return loaded;
    }

    public int ReadInteger(string section, string ident, int defaultValue)
    {
        int loaded = _ini.ReadInteger(section, ident, -1);
        if (loaded < 0)
        {
            _ini.WriteInteger(section, ident, defaultValue);
            return defaultValue;
        }
        return loaded;
    }

    public bool ReadBool(string section, string ident, bool defaultValue)
    {
        int loaded = _ini.ReadInteger(section, ident, -1);
        if (loaded < 0)
        {
            _ini.WriteBool(section, ident, defaultValue);
            return defaultValue;
        }
        return loaded != 0;
    }

    public double ReadFloat(string section, string ident, double defaultValue)
    {
        if (_ini.ReadFloat(section, ident, 0) < 0.10)
        {
            _ini.WriteFloat(section, ident, defaultValue);
            return defaultValue;
        }
        return _ini.ReadFloat(section, ident, defaultValue);
    }

    public void LoadConfig()
    {
        ThrowIfDisposed();

        Title = ReadString("Strings", "Title", Title);

        ShowLogLevel = ReadInteger("Integer", "ShowLogLevel", ShowLogLevel);
        ClientTimeoutMilliseconds = ReadInteger("Integer", "ClientTimeOutTime2", ClientTimeoutMilliseconds);
        if (ClientTimeoutMilliseconds < 10_000)
        {
            ClientTimeoutMilliseconds = 10_000;
            _ini.WriteInteger("Integer", "ClientTimeOutTime2", ClientTimeoutMilliseconds);
        }

        MaxConnectOfIp = ReadInteger("Integer", "MaxConnectOfIP", MaxConnectOfIp);
        CheckNewIdOfIpLimit = ReadInteger("Integer", "CheckNewIDOfIP", CheckNewIdOfIpLimit);
        NormalClientPacketSize = ReadInteger("Integer", "NomClientPacketSize2", NormalClientPacketSize);
        MaxClientPacketCount = ReadInteger("Integer", "MaxClientPacketCount2", MaxClientPacketCount);

        CheckNewIdOfIp = ReadBool("Switch", "CheckNewIDOfIP", CheckNewIdOfIp);
        CheckNullSession = ReadBool("Switch", "CheckNullSession", CheckNullSession);
        OverSpeedSendBack = ReadBool("Switch", "OverSpeedSendBack", OverSpeedSendBack);
        DefenceCcPacket = ReadBool("Switch", "DefenceCCPacket", DefenceCcPacket);
        KickOverSpeed = ReadBool("Switch", "KickOverSpeed", KickOverSpeed);
        KickOverPacketSize = ReadBool("Switch", "KickOverPacketSize", KickOverPacketSize);

        int method = ReadInteger("Method", "BlockIPMethod", (int)BlockMethod);
        BlockMethod = (BlockIpMethod)unchecked((byte)method);

        int configuredCount = ReadInteger("SelGates_iocp", "Count", 0);
        if (configuredCount > MaxServerCount)
            throw new InvalidDataException($"SelGate configuration has {configuredCount} gateways; the limit is {MaxServerCount}.");

        if (configuredCount > 0)
        {
            GateCount = configuredCount;
            for (int i = 1; i <= GateCount; i++)
            {
                TGameGateList current = _gameGateList[i];
                _gameGateList[i] = new TGameGateList(
                    FitDelphiShortString(ReadString("SelGates_iocp", "ServerAddr" + i, current.ServerAddress)),
                    ReadInteger("SelGates_iocp", "ServerPort" + i, current.ServerPort),
                    ReadInteger("SelGates_iocp", "GatePort" + i, current.GatePort));
            }

            for (int i = GateCount + 1; i <= MaxServerCount; i++)
            {
                TGameGateList first = _gameGateList[1];
                _gameGateList[i] = new TGameGateList(first.ServerAddress, first.ServerPort, first.GatePort + i - 1);
            }
        }
        else
        {
            GateCount = 1;
            TGameGateList current = _gameGateList[1];
            _gameGateList[1] = new TGameGateList(
                FitDelphiShortString(ReadString("SelGate", "ServerAddr", current.ServerAddress)),
                ReadInteger("SelGate", "ServerPort", current.ServerPort),
                ReadInteger("SelGate", "GatePort", current.GatePort));

            for (int i = 2; i <= MaxServerCount; i++)
            {
                TGameGateList first = _gameGateList[1];
                _gameGateList[i] = new TGameGateList(first.ServerAddress, first.ServerPort, first.GatePort + i - 1);
            }
        }
    }

    public void SaveConfig(int type)
    {
        ThrowIfDisposed();
        switch (type)
        {
            case 0:
                _ini.WriteString("Strings", "Title", Title);
                _ini.WriteInteger("Integer", "ShowLogLevel", ShowLogLevel);
                _ini.WriteInteger("SelGates_iocp", "Count", GateCount);
                for (int i = 1; i <= GateCount; i++)
                {
                    TGameGateList gate = GetGameGate(i);
                    _ini.WriteString("SelGates_iocp", "ServerAddr" + i, gate.ServerAddress);
                    _ini.WriteInteger("SelGates_iocp", "ServerPort" + i, gate.ServerPort);
                    _ini.WriteInteger("SelGates_iocp", "GatePort" + i, gate.GatePort);
                }
                break;

            case 1:
                _ini.WriteInteger("Integer", "MaxConnectOfIP", MaxConnectOfIp);
                _ini.WriteInteger("Integer", "CheckNewIDOfIP", CheckNewIdOfIpLimit);
                _ini.WriteInteger("Integer", "ClientTimeOutTime2", ClientTimeoutMilliseconds);
                _ini.WriteInteger("Integer", "NomClientPacketSize2", NormalClientPacketSize);
                _ini.WriteInteger("Integer", "MaxClientPacketCount2", MaxClientPacketCount);
                _ini.WriteBool("Switch", "CheckNewIDOfIP", CheckNewIdOfIp);
                _ini.WriteBool("Switch", "CheckNullSession", CheckNullSession);
                _ini.WriteBool("Switch", "OverSpeedSendBack", OverSpeedSendBack);
                _ini.WriteBool("Switch", "DefenceCCPacket", DefenceCcPacket);
                _ini.WriteBool("Switch", "KickOverSpeed", KickOverSpeed);
                _ini.WriteBool("Switch", "KickOverPacketSize", KickOverPacketSize);
                _ini.WriteInteger("Method", "BlockIPMethod", (int)BlockMethod);
                break;

            // Delphi's type 2 case is intentionally empty. Unknown types are no-ops.
            case 2:
            default:
                break;
        }
    }

    public void Dispose()
    {
        DisposeIniAndLock();
        GC.SuppressFinalize(this);
    }

    private void DisposeIniAndLock()
    {
        if (_disposed) return;
        _disposed = true;
        try { _ini.Dispose(); }
        finally { _sync.Dispose(); }
    }

    private void ValidateGateIndex(int oneBasedIndex)
    {
        if (oneBasedIndex < 1 || oneBasedIndex > MaxServerCount)
            throw new ArgumentOutOfRangeException(nameof(oneBasedIndex), "Gateway indices are 1-based and must be within 1..32.");
    }

    private static string FitDelphiShortString(string value)
    {
        var bytes = new List<byte>(15);
        foreach (Rune rune in value.EnumerateRunes())
        {
            byte[] encoded = DelphiAnsiEncoding.GetBytes(rune.ToString());
            if (bytes.Count + encoded.Length > 15)
                break;

            bytes.AddRange(encoded);
        }
        return DelphiAnsiEncoding.GetString(bytes.ToArray());
    }

    private static Encoding CreateDelphiAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252;
        return Encoding.GetEncoding(codePage);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TConfigMgr));
    }
}
