using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>The typed INI surface used by the LoginGate configuration manager.</summary>
/// <remarks>
/// Delphi's TIniFile implementation and file encoding belong to the host application.
/// The typed calls preserve Delphi's conversion/error behavior at the adapter boundary.
/// </remarks>
public interface ILoginGateIniFile : IDisposable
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

/// <summary>One LoginGate server connection and its listening gateway port.</summary>
public struct TGameGateList
{
    public string sServerAdress;
    public int nServerPort;
    public int nGatePort;

    public TGameGateList(string serverAddress, int serverPort, int gatePort)
    {
        sServerAdress = serverAddress;
        nServerPort = serverPort;
        nGatePort = gatePort;
    }
}

/// <summary>
/// Managed port of LoginGate/ConfigManager.pas. Its INI profile names and gate defaults are
/// distinct from SelGate's similarly named manager.
/// </summary>
public sealed class TConfigMgr : IDisposable
{
    public const int MAX_SERVER_COUNT = 32;
    private static readonly Encoding DelphiAnsiEncoding = CreateDelphiAnsiEncoding();

    private readonly ILoginGateIniFile _ini;
    private readonly TSyncObj _sync = new();
    private bool _disposed;

    // Delphi indexes this fixed array from 1; element 0 is intentionally unused.
    public readonly TGameGateList[] m_xGameGateList = new TGameGateList[MAX_SERVER_COUNT + 1];

    public TConfigMgr(string fileName, Func<string, ILoginGateIniFile> openIni)
        : this((openIni ?? throw new ArgumentNullException(nameof(openIni)))(fileName))
    {
    }

    public TConfigMgr(ILoginGateIniFile ini)
    {
        _ini = ini ?? throw new ArgumentNullException(nameof(ini));
        m_szTitle = string.Empty;
        m_nShowLogLevel = 3;
        m_nGateCount = 1;
        m_boCheckVersion = false;
        m_sClientSoftVer = string.Empty;

        for (int i = 1; i <= MAX_SERVER_COUNT; i++)
            m_xGameGateList[i] = new TGameGateList("127.0.0.1", 5500, 7000 + i - 1);

        m_fCheckNewIDOfIP = true;
        m_fCheckNullSession = true;
        m_fOverSpeedSendBack = false;
        m_fDefenceCCPacket = false;
        m_fKickOverSpeed = false;
        m_fKickOverPacketSize = true;
        m_nNomClientPacketSize = 700;
        m_nMaxConnectOfIP = 20;
        m_nCheckNewIDOfIP = 5;
        m_nClientTimeOutTime = 180_000;
        m_nMaxClientPacketCount = 20;
        m_tBlockIPMethod = BlockIpMethod.Disconnect;
    }

    // Public fields preserve the source unit's direct global configuration access pattern.
    public string m_szTitle;
    public int m_nShowLogLevel;
    public int m_nGateCount;
    public bool m_boCheckVersion;
    public string m_sClientSoftVer;
    public bool m_fCheckNewIDOfIP;
    public bool m_fCheckNullSession;
    public bool m_fOverSpeedSendBack;
    public bool m_fDefenceCCPacket;
    public bool m_fKickOverSpeed;
    public bool m_fKickOverPacketSize;
    public int m_nCheckNewIDOfIP;
    public int m_nMaxConnectOfIP;
    public int m_nClientTimeOutTime;
    public int m_nNomClientPacketSize;
    public int m_nMaxClientPacketCount;
    public BlockIpMethod m_tBlockIPMethod;

    public void Lock() => _sync.Lock();
    public void Unlock() => _sync.Unlock();

    public string ReadString(string section, string ident, string defaultValue)
    {
        ThrowIfDisposed();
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
        ThrowIfDisposed();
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
        ThrowIfDisposed();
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
        ThrowIfDisposed();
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

        m_szTitle = ReadString("LoginGate", "Title", m_szTitle);
        m_nShowLogLevel = ReadInteger("LoginGate", "ShowLogLevel", m_nShowLogLevel);
        m_boCheckVersion = ReadBool("LoginGate", "CheckClientSoft", m_boCheckVersion);
        m_sClientSoftVer = ReadString("LoginGate", "ClientSoftVer", m_sClientSoftVer);

        m_nClientTimeOutTime = ReadInteger("Integer", "ClientTimeOutTime3", m_nClientTimeOutTime);
        if (m_nClientTimeOutTime < 10_000)
        {
            m_nClientTimeOutTime = 10_000;
            _ini.WriteInteger("Integer", "ClientTimeOutTime3", m_nClientTimeOutTime);
        }

        m_nMaxConnectOfIP = ReadInteger("Integer", "MaxConnectOfIP", m_nMaxConnectOfIP);
        m_nCheckNewIDOfIP = ReadInteger("Integer", "CheckNewIDOfIP", m_nCheckNewIDOfIP);
        m_nNomClientPacketSize = ReadInteger("Integer", "NomClientPacketSize2", m_nNomClientPacketSize);
        m_nMaxClientPacketCount = ReadInteger("Integer", "MaxClientPacketCount2", m_nMaxClientPacketCount);

        m_fCheckNewIDOfIP = ReadBool("Switch", "CheckNewIDOfIP", m_fCheckNewIDOfIP);
        m_fCheckNullSession = ReadBool("Switch", "CheckNullSession", m_fCheckNullSession);
        m_fOverSpeedSendBack = ReadBool("Switch", "OverSpeedSendBack", m_fOverSpeedSendBack);
        m_fDefenceCCPacket = ReadBool("Switch", "DefenceCCPacket", m_fDefenceCCPacket);
        m_fKickOverSpeed = ReadBool("Switch", "KickOverSpeed", m_fKickOverSpeed);
        m_fKickOverPacketSize = ReadBool("Switch", "KickOverPacketSize", m_fKickOverPacketSize);

        int blockMethod = ReadInteger("Method", "BlockIPMethod", (int)m_tBlockIPMethod);
        // Delphi casts the parsed Integer directly to the enum.  Do not narrow
        // through Byte here: unknown future enum values must survive the load
        // boundary instead of wrapping at 255.
        m_tBlockIPMethod = (BlockIpMethod)blockMethod;

        m_nGateCount = ReadInteger("LoginGate", "Count", 0);
        if (m_nGateCount > MAX_SERVER_COUNT)
            throw new InvalidDataException($"LoginGate configuration has {m_nGateCount} gateways; the limit is {MAX_SERVER_COUNT}.");

        if (m_nGateCount <= 0)
        {
            m_nGateCount = 1;
            TGameGateList first = m_xGameGateList[1];
            first.sServerAdress = FitShortAddress(ReadString("LoginGate", "ServerAddr", first.sServerAdress));
            first.nServerPort = ReadInteger("LoginGate", "ServerPort", first.nServerPort);
            first.nGatePort = ReadInteger("LoginGate", "GatePort", first.nGatePort);
            m_xGameGateList[1] = first;
            FillRemainingGateDefaults(2);
        }
        else
        {
            for (int i = 1; i <= m_nGateCount; i++)
            {
                TGameGateList current = m_xGameGateList[i];
                current.sServerAdress = FitShortAddress(ReadString("LoginGate", "ServerAddr" + i, current.sServerAdress));
                current.nServerPort = ReadInteger("LoginGate", "ServerPort" + i, current.nServerPort);
                current.nGatePort = ReadInteger("LoginGate", "GatePort" + i, current.nGatePort);
                m_xGameGateList[i] = current;
            }
            FillRemainingGateDefaults(m_nGateCount + 1);
        }
    }

    public void SaveConfig(int type)
    {
        ThrowIfDisposed();
        switch (type)
        {
            case 0:
                _ini.WriteString("LoginGate", "Title", m_szTitle);
                _ini.WriteInteger("LoginGate", "ShowLogLevel", m_nShowLogLevel);
                _ini.WriteInteger("LoginGate", "Count", m_nGateCount);
                for (int i = 1; i <= m_nGateCount; i++)
                {
                    TGameGateList gate = GetGate(i);
                    _ini.WriteString("LoginGate", "ServerAddr" + i, gate.sServerAdress);
                    _ini.WriteInteger("LoginGate", "ServerPort" + i, gate.nServerPort);
                    _ini.WriteInteger("LoginGate", "GatePort" + i, gate.nGatePort);
                    // The original LoginGate persists both numbered keys and a legacy alias for gate 1.
                    if (i == 1)
                    {
                        _ini.WriteString("LoginGate", "ServerAddr", gate.sServerAdress);
                        _ini.WriteInteger("LoginGate", "ServerPort", gate.nServerPort);
                        _ini.WriteInteger("LoginGate", "GatePort", gate.nGatePort);
                    }
                }
                _ini.WriteBool("LoginGate", "CheckClientSoft", m_boCheckVersion);
                _ini.WriteString("LoginGate", "ClientSoftVer", m_sClientSoftVer);
                break;

            case 1:
                _ini.WriteInteger("Integer", "MaxConnectOfIP", m_nMaxConnectOfIP);
                _ini.WriteInteger("Integer", "CheckNewIDOfIP", m_nCheckNewIDOfIP);
                _ini.WriteInteger("Integer", "ClientTimeOutTime3", m_nClientTimeOutTime);
                _ini.WriteInteger("Integer", "NomClientPacketSize2", m_nNomClientPacketSize);
                _ini.WriteInteger("Integer", "MaxClientPacketCount2", m_nMaxClientPacketCount);
                _ini.WriteBool("Switch", "CheckNewIDOfIP", m_fCheckNewIDOfIP);
                _ini.WriteBool("Switch", "CheckNullSession", m_fCheckNullSession);
                _ini.WriteBool("Switch", "OverSpeedSendBack", m_fOverSpeedSendBack);
                _ini.WriteBool("Switch", "DefenceCCPacket", m_fDefenceCCPacket);
                _ini.WriteBool("Switch", "KickOverSpeed", m_fKickOverSpeed);
                _ini.WriteBool("Switch", "KickOverPacketSize", m_fKickOverPacketSize);
                _ini.WriteInteger("Method", "BlockIPMethod", (int)m_tBlockIPMethod);
                break;

            // The Delphi type 2 branch is intentionally empty; all other types are no-ops.
            case 2:
            default:
                break;
        }
    }

    public TGameGateList GetGate(int oneBasedIndex)
    {
        if (oneBasedIndex < 1 || oneBasedIndex > MAX_SERVER_COUNT)
            throw new ArgumentOutOfRangeException(nameof(oneBasedIndex));
        return m_xGameGateList[oneBasedIndex];
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _ini.Dispose(); }
        finally { _sync.Dispose(); }
        GC.SuppressFinalize(this);
    }

    private void FillRemainingGateDefaults(int firstUnused)
    {
        if (firstUnused > MAX_SERVER_COUNT) return;
        TGameGateList first = m_xGameGateList[1];
        for (int i = firstUnused; i <= MAX_SERVER_COUNT; i++)
            m_xGameGateList[i] = new TGameGateList(first.sServerAdress, first.nServerPort, first.nGatePort + i - 1);
    }

    private static string FitShortAddress(string value)
    {
        byte[] bytes = DelphiAnsiEncoding.GetBytes(value);
        if (bytes.Length <= 15)
            return value;
        return DelphiAnsiEncoding.GetString(bytes, 0, 15);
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
