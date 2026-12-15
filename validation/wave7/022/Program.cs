using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }

var host = new Host();
MicroServerSettingsSavePolicy.Save(host);
var expectedWrites = new[]
{
    "Convert:10.0.0.1", "S:Setup:ServerAddr:10.0.0.1", "I:Setup:UpdateServerPort:65535", "I:Setup:UpdateGatePort:0",
    "S:Setup:Password:  secret  ", "S:Setup:ResourcesDir:Data", "I:Setup:ShowLogLevel:4",
    "I:Setup:ClientSendBlockSize:1024", "I:Setup:MaxPreAllocatedMemoryCount:300",
    "S:Setup:MirClientPath:C:\\Mir", "B:LogData:IsLogIPData:True", "S:LogData:LogDataIP:10.0.0.1",
    "I:LogData:LogDataFileType:255", "I:LogData:LogDataImageType:2", "I:LogData:LogDataIndexType:3",
    "S:LogData:LogDataFilterFile:filter.txt", "B:LogData:EnableAllUpdateGateLink:True",
    "B:LogData:HideNoRegUpdateGateLinkLog:False", "S:LogData:LogDataFilterFile:filter.txt",
    "B:LogData:EnableProtectFile:True", "B:LogData:ProtectFileTriggerAttack:False",
    "ClearList", "Erase:UpdateGateList", "S:UpdateGateList:1:1.2.3.4", "S:UpdateGateList:2:8.8.8.8",
    "Memo:1.2.3.4\r\n8.8.8.8", "IniDispose", "SaveProtect", "Button:False"
};
if (!host.Events.SequenceEqual(expectedWrites)) throw new Exception("Actual: " + string.Join(" | ", host.Events) + "\\nExpected: " + string.Join(" | ", expectedWrites));
Check(host.IniName == "C:\\App\\UpdateServer.ini", "INI path is direct application-path concatenation");
Check(host.Config.ServerAddr == "10.0.0.1" && host.Config.Password == "  secret  ", "server address trims while password does not");
Check(host.Config.UpdateServerPort == ushort.MaxValue && host.Config.UpdateGatePort == 0, "Word ports narrow unchecked");
Check(host.Config.LogDataFileType == byte.MaxValue, "byte enum index narrowing is preserved");
Check(host.Config.F38 == 123, "log IP conversion happens after LogDataIP assignment");
Check(host.Accepted.SequenceEqual(new[] { "1.2.3.4", "8.8.8.8" }), "only trimmed valid nonempty gate lines are accepted");

var failed = new Host { FailAt = "Ini:Setup:Password" };
try { MicroServerSettingsSavePolicy.Save(failed); throw new Exception("expected INI write exception"); }
catch (InvalidOperationException ex) when (ex.Message == "ini failure") { }
Check(failed.Config.ServerAddr == "10.0.0.1", "config mutations precede INI writes");
Check(!failed.Events.Contains("ClearList") && !failed.Events.Contains("SaveProtect") && !failed.Events.Contains("Button:False"),
    "INI exception propagates and skips later list/save/button operations");
Check(!failed.Events.Contains("IniDispose"), "flat source flow does not add a finally-based dispose");

Console.WriteLine("Wave7 022 settings-save checks passed.");

sealed class Host : IMicroServerSettingsSaveHost
{
    public MicroServerSettingsSnapshot Config { get; } = new();
    public int ClientSendBlockSize { get; set; }
    public int MaxPreAllocatedMemoryCount { get; set; }
    public string ServerAddressText => " 10.0.0.1 ";
    public int UpdateServerPortValue => -1;
    public int UpdateGatePortValue => 65536;
    public string PasswordText => "  secret  ";
    public string ResourcesDirectoryText => "Data";
    public int ShowLogLevelPosition => 4;
    public int ClientSendBlockSizeValue => 1024;
    public int PreAllocatedCountValue => 300;
    public bool LogIpChecked => true;
    public string LogDataIpText => "10.0.0.1";
    public int LogDataFileTypeIndex => -1;
    public int LogDataImageTypeIndex => 2;
    public int LogDataIndexTypeIndex => 3;
    public string LogDataFilterFileText => "filter.txt";
    public bool EnableAllUpdateGateLinkChecked => true;
    public bool HideNoRegisteredUpdateGateLogChecked => false;
    public bool EnableProtectFileChecked => true;
    public bool ProtectFileTriggerAttackChecked => false;
    public string MirClientPathText => "C:\\Mir";
    public string ApplicationPath => "C:\\App\\";
    public int UpdateGateLineCount => 4;
    public List<string> Events { get; } = new();
    public List<string> Accepted { get; } = new();
    public string IniName { get; private set; } = "";
    public string? FailAt { get; init; }
    public int ConvertLogDataAddressToInt32(string pcharAddress) { Events.Add("Convert:" + pcharAddress); return 123; }
    public string GetUpdateGateLine(int index) => new[] { " 1.2.3.4 ", "bad", " ", "8.8.8.8" }[index];
    public bool IsValidIpv4(string line) => line is "1.2.3.4" or "8.8.8.8";
    public IMicroServerSettingsIni CreateIni(string fileName) { IniName = fileName; return new Ini(this); }
    public void ClearUpdateGateGlobalList() => Events.Add("ClearList");
    public void AddUpdateGateGlobal(string address) { Accepted.Add(address); }
    public string GetUpdateGateGlobalText() => string.Join("\r\n", Accepted);
    public void SetUpdateGateMemoText(string text) => Events.Add("Memo:" + text);
    public void SaveProtectFileList() => Events.Add("SaveProtect");
    public void SetSettingsButtonEnabled(bool enabled) => Events.Add("Button:" + enabled);
    private sealed class Ini(Host owner) : IMicroServerSettingsIni
    {
        public void WriteString(string section, string key, string value) => Write("S", section, key, value);
        public void WriteInteger(string section, string key, int value) => Write("I", section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        public void WriteBoolean(string section, string key, bool value) => Write("B", section, key, value.ToString());
        public void EraseSection(string section) => owner.Events.Add("Erase:" + section);
        public void Dispose() => owner.Events.Add("IniDispose");
        private void Write(string kind, string section, string key, string value)
        {
            string item = $"{kind}:{section}:{key}:{value}";
            owner.Events.Add(item);
            if (owner.FailAt == $"Ini:{section}:{key}") throw new InvalidOperationException("ini failure");
        }
    }
}



