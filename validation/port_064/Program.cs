using GameOfGeeM2.CSharp.M2Engine;

var host = new MemoryHost();
var manager = new TNationManage(host);
Check(manager.Count == 0, "initial count");
Check(manager[0] is null && manager[1] is null && manager[TNationManage.MAXNATIONCOUNT + 1] is null, "one-based bounds");

string namesFile = Path.Combine(host.EnvironmentDirectory, "Nations", "Nations.ini");
host.ExistingFiles.Add(namesFile);
host.IniFor(namesFile).WriteString("Names", "NationalNames1", "  Alpha  ");
host.IniFor(namesFile).WriteString("Names", "NationalNames1000", "Omega");
host.ExistingFiles.Add(Path.Combine(host.EnvironmentDirectory, "Nations", "Alpha.ini"));
host.ExistingFiles.Add(Path.Combine(host.EnvironmentDirectory, "Nations", "Omega.ini"));
host.IniFor(Path.Combine(host.EnvironmentDirectory, "Nations", "Alpha.ini")).WriteInteger("Info", "Building", 65537);
host.IniFor(Path.Combine(host.EnvironmentDirectory, "Nations", "Alpha.ini")).WriteInteger("Info", "Maps", 258);

manager.LoadConfig();
Check(manager.Count == 2, "loads configured files");
Check(manager.GetNationIndex("alpha") == 1 && manager.GetNationIndex("OMEGA") == 1000, "case-insensitive name lookup");
Check(manager[1]!.sRedHomeMap == host.DefaultRedHomeMap && manager[1]!.wBuilding == 1 && manager[1]!.btMaps == 2, "defaults and narrowed numeric fields");
manager.LoadConfig();
Check(manager.Count == 4, "repeat load increments count as Delphi source does");

var member = new Member(1);
Check(manager.GetNationName(member) == "Alpha" && manager.IsMember(member), "get name auto-registers member");
manager.AddMember(member);
Check(manager.IsMember(member), "duplicate add is ignored");
manager.DeleteMember(member);
Check(!manager.IsMember(member), "delete removes member");
manager.AddMember(member);
manager.RenameNationName(1, "Beta");
Check(manager.GetNationInfo("bETA")?.sName == "Beta" && member.NationName == "Beta", "renames member and configuration");
Check(host.Renames.Count == 1 && host.Renames[0].EndsWith("Alpha.ini->" + Path.Combine(host.EnvironmentDirectory, "Nations", "Beta.ini"), StringComparison.Ordinal), "renames nation data file");
Check(host.IniFor(namesFile).ReadString("Names", "NationalNames1", "") == "Beta", "writes names index after rename");

var chat = new Member(1) { BanNationChat = true };
manager.AddMember(chat);
manager.SendNationMsg(1, "hello");
Check(chat.Messages.Count == 1 && chat.Messages[0].Text == host.NationMessagePrefix + "hello", "nation message delivery and prefix");
chat.BanNationChat = false;
manager.SendNationMsg(1, "blocked-by-source-condition");
Check(chat.Messages.Count == 1, "preserves source chat condition");

manager.SaveConfig(1);
Check(host.IniFor(Path.Combine(host.EnvironmentDirectory, "Nations", "Beta.ini")).ReadString("Info", "HomeMap", "") == host.DefaultHomeMap, "writes nation config");
Console.WriteLine("Nations compatibility checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("Failed: " + name);
}

sealed class Member(ushort nationId) : INationMember
{
    public ushort NationId { get; } = nationId;
    public string NationName { get; set; } = string.Empty;
    public bool BanNationChat { get; set; }
    public List<(int MessageId, string Text)> Messages { get; } = new();
    public void SendMessage(INationMember source, int messageId, int p1, int p2, int p3, int p4, string text) => Messages.Add((messageId, text));
}

sealed class MemoryHost : INationManagerHost
{
    private readonly Dictionary<string, MemoryIni> _inis = new(StringComparer.OrdinalIgnoreCase);
    public string EnvironmentDirectory { get; } = Path.Combine(Path.GetTempPath(), "nation-port-check");
    public string DefaultRedHomeMap => "RedHome";
    public int DefaultRedHomeX => 10;
    public int DefaultRedHomeY => 11;
    public string DefaultHomeMap => "Home";
    public int DefaultHomeX => 20;
    public int DefaultHomeY => 21;
    public bool ShowNationMessagePrefix => true;
    public string NationMessagePrefix => "[Nation]";
    public byte NationMessageForegroundColor => 3;
    public byte NationMessageBackgroundColor => 4;
    public int NationMessageId => 20204;
    public HashSet<string> ExistingFiles { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Renames { get; } = new();
    public bool FileExists(string path) => ExistingFiles.Contains(path);
    public void EnsureDirectory(string path) { }
    public bool RenameFile(string source, string destination)
    {
        Renames.Add(source + "->" + destination);
        if (!ExistingFiles.Remove(source)) return false;
        ExistingFiles.Add(destination);
        return true;
    }
    public INationIni OpenIni(string path) => IniFor(path);
    public MemoryIni IniFor(string path)
    {
        if (!_inis.TryGetValue(path, out MemoryIni? ini)) _inis[path] = ini = new MemoryIni();
        return ini;
    }
    public void Log(string message) { }
}

sealed class MemoryIni : INationIni
{
    private readonly Dictionary<(string Section, string Key), string> _values = new();
    public string ReadString(string section, string key, string defaultValue) => _values.TryGetValue((section, key), out string? value) ? value : defaultValue;
    public int ReadInteger(string section, string key, int defaultValue) => int.TryParse(ReadString(section, key, defaultValue.ToString()), out int value) ? value : defaultValue;
    public void WriteString(string section, string key, string value) => _values[(section, key)] = value;
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString());
    public void Dispose() { }
}
