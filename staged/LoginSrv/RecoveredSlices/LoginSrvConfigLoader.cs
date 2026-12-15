using System.Globalization;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Minimal TIniFile seam used by LoginSrv's Logsrv.ini loader.</summary>
public interface ILoginSrvIniStore : IDisposable
{
    string ReadString(string section, string key, string defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    void WriteString(string section, string key, string value);
    void WriteInteger(string section, string key, int value);
    void WriteBool(string section, string key, bool value);
}

/// <summary>Windows profile API implementation matching Delphi TIniFile persistence.</summary>
public sealed class LoginSrvWindowsIniStore : ILoginSrvIniStore
{
    private readonly string _path;
    public LoginSrvWindowsIniStore(string path)
    {
        _path = string.IsNullOrWhiteSpace(path) ? throw new ArgumentException("INI path is required.", nameof(path)) : path;
    }

    public string ReadString(string section, string key, string defaultValue)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("LoginSrv Logsrv.ini requires Windows profile APIs.");
        var buffer = new char[32768];
        uint read = GetPrivateProfileString(section, key, defaultValue, buffer, (uint)buffer.Length, _path);
        return new string(buffer, 0, checked((int)Math.Min(read, (uint)buffer.Length)));
    }

    public int ReadInteger(string section, string key, int defaultValue)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("LoginSrv Logsrv.ini requires Windows profile APIs.");
        // Delphi TIniFile.ReadInteger reads the profile text and applies
        // StrToIntDef semantics, including signed and `$` hexadecimal
        // values. GetPrivateProfileIntW only accepts decimal text, so use
        // the string API here to preserve the legacy parser behavior.
        string raw = ReadString(section, key, string.Empty);
        return TryParseDelphiInteger(raw, out int value) ? value : defaultValue;
    }

    public void WriteString(string section, string key, string value) => Write(section, key, value);
    public void WriteInteger(string section, string key, int value) => Write(section, key, value.ToString(CultureInfo.InvariantCulture));
    public void WriteBool(string section, string key, bool value) => Write(section, key, value ? "True" : "False");
    private void Write(string section, string key, string value)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("LoginSrv Logsrv.ini requires Windows profile APIs.");
        if (!WritePrivateProfileString(section, key, value, _path))
            throw new IOException($"Unable to write Logsrv.ini key '{section}/{key}'.", new Win32Exception(Marshal.GetLastWin32Error()));
    }
    public void Dispose() { }

    public static bool TryParseDelphiInteger(string? text, out int value)
    {
        value = 0;
        if (string.IsNullOrEmpty(text)) return false;
        int start = 0;
        while (start < text.Length && text[start] <= '\u0020') start++;
        int end = text.Length - 1;
        while (end >= start && text[end] <= '\u0020') end--;
        if (end < start) return false;
        bool negative = false;
        if (text[start] is '+' or '-')
        {
            negative = text[start] == '-';
            start++;
            if (start > end) return false;
        }
        int numberBase = 10;
        if (start + 1 <= end && text[start] == '$')
        {
            numberBase = 16;
            start++;
            if (start > end) return false;
        }
        long result = 0;
        for (int i = start; i <= end; i++)
        {
            int digit = text[i] switch
            {
                >= '0' and <= '9' => text[i] - '0',
                >= 'A' and <= 'F' => text[i] - 'A' + 10,
                >= 'a' and <= 'f' => text[i] - 'a' + 10,
                _ => -1
            };
            if (digit < 0 || digit >= numberBase) return false;
            result = result * numberBase + digit;
            if (result > (negative ? 2147483648L : int.MaxValue)) return false;
        }
        long signed = negative ? -result : result;
        if (signed < int.MinValue || signed > int.MaxValue) return false;
        value = (int)signed;
        return true;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPrivateProfileStringW")]
    private static extern uint GetPrivateProfileString(string? section, string? key, string? defaultValue, [Out] char[] returnedString, uint size, string fileName);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "WritePrivateProfileStringW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileString(string? section, string? key, string? value, string fileName);
}

/// <summary>
/// Source-backed port of LoginSrv/LMain.pas InitializeConfig, LoadConfig and
/// UnInitializeConfig. Missing values are written immediately with the Delphi
/// defaults; existing non-negative integers and non-empty strings are retained.
/// </summary>
public sealed class LoginSrvConfigLoader : IDisposable
{
    public const string FileName = "Logsrv.ini";
    public const string ServerSection = "Server";
    public const string DatabaseSection = "DB";
    public const string DataSaveDatabaseSection = "DataSaveDB";

    private ILoginSrvIniStore? _store;
    public string? ConfigPath { get; private set; }
    public bool IsInitialized => _store is not null;

    public void Initialize(string executablePath, Func<string, ILoginSrvIniStore>? storeFactory = null)
    {
        if (_store is not null) throw new InvalidOperationException("LoginSrv configuration is already initialized.");
        ArgumentNullException.ThrowIfNull(executablePath);
        string? directory = Path.GetDirectoryName(executablePath);
        // Delphi uses ExtractFilePath(ParamStr(0)) + 'Logsrv.ini'. When the
        // executable has no directory component this remains a relative path.
        string path = string.IsNullOrEmpty(directory) ? FileName : Path.Combine(directory, FileName);
        ConfigPath = path;
        _store = (storeFactory ?? (p => new LoginSrvWindowsIniStore(p)))(path);
    }

    public void Initialize(string configPath, ILoginSrvIniStore store)
    {
        if (_store is not null) throw new InvalidOperationException("LoginSrv configuration is already initialized.");
        ConfigPath = configPath ?? throw new ArgumentNullException(nameof(configPath));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public void Load(LSShare.TConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ILoginSrvIniStore ini = _store ?? throw new InvalidOperationException("Initialize must be called before Load.");

        config.sDBServer = S(ini, ServerSection, "DBServer", config.sDBServer);
        config.sFeeServer = S(ini, ServerSection, "FeeServer", config.sFeeServer);
        config.sLogServer = S(ini, ServerSection, "LogServer", config.sLogServer);
        config.sGateAddr = S(ini, ServerSection, "GateAddr", config.sGateAddr);
        config.nGatePort = I(ini, ServerSection, "GatePort", config.nGatePort);
        config.sServerAddr = S(ini, ServerSection, "ServerAddr", config.sServerAddr);
        config.sServerName = S(ini, ServerSection, "ServerName", config.sServerName);
        config.nServerPort = I(ini, ServerSection, "ServerPort", config.nServerPort);
        config.sMonAddr = S(ini, ServerSection, "MonAddr", config.sMonAddr);
        config.nMonPort = I(ini, ServerSection, "MonPort", config.nMonPort);
        config.sControlPassword = S(ini, ServerSection, "ControlPassword", config.sControlPassword);
        config.nControlPort = I(ini, ServerSection, "ControlPort", config.nControlPort);
        config.boShowBlockIPLog = B(ini, ServerSection, "ShowBlockIPLog", config.boShowBlockIPLog);
        config.nDBSPort = I(ini, ServerSection, "DBSPort", config.nDBSPort);
        config.nFeePort = I(ini, ServerSection, "FeePort", config.nFeePort);
        config.nLogPort = I(ini, ServerSection, "LogPort", config.nLogPort);
        config.nReadyServers = I(ini, ServerSection, "ReadyServers", config.nReadyServers);
        config.boEnableMakingID = B(ini, ServerSection, "EnableMakingID", config.boEnableMakingID);
        config.boTestServer = B(ini, ServerSection, "TestServer", config.boTestServer);
        config.boEnableGetbackPassword = B(ini, ServerSection, "GetbackPassword", config.boEnableGetbackPassword);
        config.boGetbackPasswordCheckAll = B(ini, ServerSection, "GetbackPasswordCheckAll", config.boGetbackPasswordCheckAll);
        config.boDisableIDSamePassword = B(ini, ServerSection, "DisableIDSamePassword", config.boDisableIDSamePassword);
        config.boDisableQuizSameAnswer = B(ini, ServerSection, "DisableQuizSameAnswer", config.boDisableQuizSameAnswer);
        config.boDisableIDSameL2Password = B(ini, ServerSection, "DisableIDSameL2Password", config.boDisableIDSameL2Password);
        config.boDisableL2SamePassword = B(ini, ServerSection, "sIdentDisableL2SamePassword", config.boDisableL2SamePassword);
        config.boDisablePwdSameChr = B(ini, ServerSection, "DisablePasswordSameChr", config.boDisablePwdSameChr);
        config.boDisablePwdAllNum = B(ini, ServerSection, "DisablePasswordAllNum", config.boDisablePwdAllNum);
        config.boDisablePwdAllLetter = B(ini, ServerSection, "DisablePasswordAllLetter", config.boDisablePwdAllLetter);
        config.boAutoClearID = B(ini, ServerSection, "AutoClearID", config.boAutoClearID);
        config.dwAutoClearTime = I(ini, ServerSection, "AutoClearTime", config.dwAutoClearTime);
        config.boUnLockAccount = B(ini, ServerSection, "UnLockAccount", config.boUnLockAccount);
        config.dwUnLockAccountTime = I(ini, ServerSection, "UnLockAccountTime", config.dwUnLockAccountTime);
        config.boDynamicIPMode = B(ini, ServerSection, "DynamicIPMode", config.boDynamicIPMode);

        string[] randomKeys = ["RandCodeLogin", "RandCodeLoginReg", "RandCodePwdGetback", "RandCodePwdChange"];
        for (int i = 0; i < randomKeys.Length; i++) config.boRandomCode[i] = B(ini, ServerSection, randomKeys[i], config.boRandomCode[i]);
        config.btLoginWaveValue = unchecked((byte)I(ini, ServerSection, "LoginWaveValue", config.btLoginWaveValue));
        config.btOtherWaveValue = unchecked((byte)I(ini, ServerSection, "OtherWaveValue", config.btOtherWaveValue));
        config.nRandomCodeErrorMaxCount = I(ini, ServerSection, "RandomCodeErrorMaxCount", config.nRandomCodeErrorMaxCount);
        config.nRandomCodeRefreshMaxCount = I(ini, ServerSection, "RandomCodeRefreshMaxCount", config.nRandomCodeRefreshMaxCount);

        config.sIdDir = S(ini, DatabaseSection, "IdDir", config.sIdDir);
        config.sWebLogDir = S(ini, DatabaseSection, "WebLogDir", config.sWebLogDir);
        config.sCountLogDir = S(ini, DatabaseSection, "CountLogDir", config.sCountLogDir);
        config.sFeedIDList = S(ini, DatabaseSection, "FeedIDList", config.sFeedIDList);
        config.sFeedIPList = S(ini, DatabaseSection, "FeedIPList", config.sFeedIPList);

        // Delphi intentionally loads this one as an integer and tests <> 0.
        config.boEnabledL2Password = I(ini, ServerSection, "EnabledL2Password", 0) != 0;
        config.boChangedMACCheckL2 = B(ini, ServerSection, "ChangedMACCheckL2", config.boChangedMACCheckL2);
        config.boChangedIPCheckL2 = B(ini, ServerSection, "ChangedIPCheckL2", config.boChangedIPCheckL2);
        config.boAlwaysCheckL2 = B(ini, ServerSection, "AlwaysCheckL2", config.boAlwaysCheckL2);

        config.nDataSaveDBType = I(ini, DataSaveDatabaseSection, "DataSaveDBType", config.nDataSaveDBType);
        config.sDataSaveDBServer = S(ini, DataSaveDatabaseSection, "DataSaveDBServer", config.sDataSaveDBServer);
        config.wDataSaveDBPort = unchecked((ushort)I(ini, DataSaveDatabaseSection, "DataSaveDBPort", config.wDataSaveDBPort));
        config.sDataSaveDBUser = S(ini, DataSaveDatabaseSection, "DataSaveDBUser", config.sDataSaveDBUser);
        config.sDataSaveDBPassword = S(ini, DataSaveDatabaseSection, "DataSaveDBPassword", config.sDataSaveDBPassword);
        config.sDataSaveDataBase = S(ini, DataSaveDatabaseSection, "DataSaveDataBase", config.sDataSaveDataBase);
        config.boNewLoginDlg = B(ini, ServerSection, "NewLoginDlg", config.boNewLoginDlg);
        config.boNewLoginInto = B(ini, ServerSection, "NewLoginInto", config.boNewLoginInto);
        config.boNewLoginPhone = B(ini, ServerSection, "NewLoginPhone", config.boNewLoginPhone);
        config.boNewLoginMustHasPhone = B(ini, ServerSection, "NewLoginMustHasPhone", config.boNewLoginMustHasPhone);
    }

    public void Uninitialize()
    {
        _store?.Dispose();
        _store = null;
        ConfigPath = null;
    }
    public void Dispose() => Uninitialize();

    private static string S(ILoginSrvIniStore ini, string section, string key, string fallback)
    {
        string value = ini.ReadString(section, key, string.Empty);
        if (value.Length != 0) return value;
        ini.WriteString(section, key, fallback);
        return fallback;
    }
    private static int I(ILoginSrvIniStore ini, string section, string key, int fallback)
    {
        int value = ini.ReadInteger(section, key, -1);
        if (value >= 0) return value;
        ini.WriteInteger(section, key, fallback);
        return fallback;
    }
    private static bool B(ILoginSrvIniStore ini, string section, string key, bool fallback)
    {
        int value = ini.ReadInteger(section, key, -1);
        if (value >= 0) return value == 1;
        ini.WriteBool(section, key, fallback);
        return fallback;
    }
}
