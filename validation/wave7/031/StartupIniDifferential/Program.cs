using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

var host = new FakeHost();
UpdateServerStartupIniLoader.Load(host);
Check(host.CreatedIniName == "C:\\app\\UpdateServer.ini", "path concatenates app path and INI name");
Check(host.Config.MirClientPath == "D:\\Game\\", "client directory gets trailing delimiter");
Check(host.Config.ServerAddr == "ini-server", "server address loaded");
Check(host.Config.UpdateServerPort == 8001 && host.Config.UpdateGatePort == 81,
    "ports use inclusive minimum and exclusive maximum");
Check(host.ClientSendBlockSize == 100 && host.MaxPreAllocatedMemoryCount == 64,
    "block-size and allocation values use min-inclusive/max-exclusive limits");
Check(host.Config.LogDataFileType == 255 && host.Config.LogDataImageType == 2 && host.Config.LogDataIndexType == 1,
    "log data enum fields narrow to byte");
Check(host.SafeConfig.F14 == 1 && host.SafeConfig.F15 == 1 && host.SafeConfig.F16 == 255,
    "safe configuration applies block-method guard and byte narrowing");
Check(host.UpdateGateList.SequenceEqual(["gate-a", "gate-b"]), "gate list trims and stops at first empty key");
Check(host.Ini.Disposed, "INI disposed after success");
string[] expectedReadOrder =
[
    "S:Setup:MirClientPath", "S:Setup:ServerAddr", "I:Setup:UpdateServerPort", "I:Setup:UpdateGatePort",
    "S:Setup:Password", "S:Setup:ResourcesDir", "I:Setup:ShowLogLevel", "I:Setup:ClientSendBlockSize",
    "I:Setup:MaxPreAllocatedMemoryCount", "B:LogData:IsLogIPData", "S:LogData:LogDataIP",
    "I:LogData:LogDataFileType", "I:LogData:LogDataImageType", "I:LogData:LogDataIndexType",
    "S:LogData:LogDataFilterFile", "B:LogData:EnableAllUpdateGateLink", "B:LogData:HideNoRegUpdateGateLinkLog",
    "B:LogData:EnableProtectFile", "B:LogData:ProtectFileTriggerAttack", "I:Safe:IPMaxContext",
    "I:Safe:IPCountLimitTime01", "I:Safe:IPCountLimit01", "I:Safe:IPCountLimitTime02",
    "I:Safe:IPCountLimit02", "I:Safe:BlockMethod", "B:Safe:IsCheckClient", "I:Safe:CheckClientFailMode",
    "S:UpdateGateList:1", "S:UpdateGateList:2", "S:UpdateGateList:3"
];
Check(host.Ini.ReadEvents.SequenceEqual(expectedReadOrder) && host.Ini.ReadEvents.Select((e, i) => (e, i)).Where(x => x.e.StartsWith("S:UpdateGateList:", StringComparison.Ordinal)).Select(x => x.i).SequenceEqual([27,28,29]), "all INI reads retain source section/key/type order and stop at empty gate");

var failHost = new FakeHost { ThrowOnReadKey = "LogDataIP" };
try { UpdateServerStartupIniLoader.Load(failHost); throw new Exception("read failure expected"); }
catch (InvalidOperationException ex) when (ex.Message == "read failed") { }
Check(failHost.Ini.Disposed, "INI disposed when a read throws");
Check(failHost.UpdateGateList.SequenceEqual(["stale"]), "gate list clear occurs after earlier section reads");

var emptyPathHost = new FakeHost();
emptyPathHost.Ini.Strings[("Setup", "MirClientPath")] = "";
UpdateServerStartupIniLoader.Load(emptyPathHost);
Check(emptyPathHost.Config.MirClientPath == "", "empty client path remains empty");
Console.WriteLine("Wave7 Method_7EAF10 checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class FakeHost : IUpdateServerStartupHost
{
    public string CreatedIniName { get; private set; } = "";
    public FakeIni Ini { get; } = new();
    public string? ThrowOnReadKey { get; set; }
    public string AppPath => "C:\\app\\";
    public UpdateServerStartupConfig Config { get; } = new()
    {
        MirClientPath = "old", ServerAddr = "old-server", UpdateServerPort = 80,
        UpdateGatePort = 81, ShowLogLevel = 3, LogDataFileType = 1, LogDataImageType = 1,
        LogDataIndexType = 1
    };
    public UpdateServerSafeConfig SafeConfig { get; } = new()
        { F00 = 11, F04 = 12, F08 = 13, F0C = 14, F10 = 15, F14 = 1, F15 = 0, F16 = 4 };
    public IList<string> UpdateGateList { get; } = new List<string> { "stale" };
    public int ClientSendBlockSize { get; set; } = 100;
    public int MaxPreAllocatedMemoryCount { get; set; } = 32;
    public int UpdateServerPortMin => 8000;
    public int UpdateServerPortMax => 8002;
    public int UpdateGatePortMin => 8080;
    public int UpdateGatePortMax => 8082;
    public int ClientSendBlockSizeMin => 256;
    public int ClientSendBlockSizeMax => 4096;
    public int PreAllocatedCountMin => 64;
    public int PreAllocatedCountMax => 1024;
    public string ServerAddressText => "ui-server";
    public string PasswordText => "ui-password";
    public string ResourcesDirectoryText => "ui-resources";
    public string LogDataIpText => "ui-log-ip";
    public string LogDataFilterFileText => "ui-filter";
    public IUpdateServerStartupIni CreateIni(string fileName)
    {
        CreatedIniName = fileName;
        Ini.ThrowOnReadKey = ThrowOnReadKey;
        return Ini;
    }
}

sealed class FakeIni : IUpdateServerStartupIni
{
    public List<string> ReadEvents { get; } = new();
    public Dictionary<(string Section, string Key), string> Strings { get; } = new();
    public Dictionary<(string Section, string Key), int> Integers { get; } = new();
    public Dictionary<(string Section, string Key), bool> Booleans { get; } = new();
    public string? ThrowOnReadKey { get; set; }
    public bool Disposed { get; private set; }
    public FakeIni()
    {
        Strings[("Setup", "MirClientPath")] = "D:\\Game";
        Strings[("Setup", "ServerAddr")] = "ini-server";
        Strings[("Setup", "Password")] = "pw";
        Strings[("Setup", "ResourcesDir")] = "res";
        Strings[("LogData", "LogDataIP")] = "1.2.3.4";
        Strings[("LogData", "LogDataFilterFile")] = "filter";
        Strings[("UpdateGateList", "1")] = " gate-a ";
        Strings[("UpdateGateList", "2")] = "gate-b";
        Strings[("UpdateGateList", "3")] = "";
        Strings[("UpdateGateList", "4")] = "not-read";
        Integers[("Setup", "UpdateServerPort")] = 8001;
        Integers[("Setup", "UpdateGatePort")] = 8082;
        Integers[("Setup", "ShowLogLevel")] = 9;
        Integers[("Setup", "ClientSendBlockSize")] = 255;
        Integers[("Setup", "MaxPreAllocatedMemoryCount")] = 64;
        Integers[("LogData", "LogDataFileType")] = -1;
        Integers[("LogData", "LogDataImageType")] = 2;
        Integers[("LogData", "LogDataIndexType")] = 257;
        Integers[("Safe", "IPMaxContext")] = 101;
        Integers[("Safe", "IPCountLimitTime01")] = 102;
        Integers[("Safe", "IPCountLimit01")] = 103;
        Integers[("Safe", "IPCountLimitTime02")] = 104;
        Integers[("Safe", "IPCountLimit02")] = 105;
        Integers[("Safe", "BlockMethod")] = 3;
        Booleans[("Safe", "IsCheckClient")] = true;
        Integers[("Safe", "CheckClientFailMode")] = -1;
    }
    private void Throw(string key)
    {
        if (ThrowOnReadKey == key) throw new InvalidOperationException("read failed");
    }
    public string ReadString(string section, string key, string defaultValue)
    {
        ReadEvents.Add($"S:{section}:{key}");
        Throw(key);
        return Strings.TryGetValue((section, key), out string? value) ? value : defaultValue;
    }
    public int ReadInteger(string section, string key, int defaultValue)
    {
        ReadEvents.Add($"I:{section}:{key}");
        Throw(key);
        return Integers.TryGetValue((section, key), out int value) ? value : defaultValue;
    }
    public bool ReadBoolean(string section, string key, bool defaultValue)
    {
        ReadEvents.Add($"B:{section}:{key}");
        Throw(key);
        return Booleans.TryGetValue((section, key), out bool value) ? value : defaultValue;
    }
    public void Dispose() => Disposed = true;
}



