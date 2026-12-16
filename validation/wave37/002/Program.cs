using GameOfGeeM2.CSharp.M2Engine;

ValidateSourceDeclarations();
ValidateNationBehavior();
Console.WriteLine("Wave 37 / 002 Nations Release checks passed.");

static void ValidateSourceDeclarations()
{
    string nations = Read("Nations.pas");
    string definitions = Read("M2Definition.pas");
    string globals = Read("Grobal2.pas");
    string baseObjects = Read("ObjBase.pas");
    string players = Read("ObjPlayer.pas");

    Check(globals.Contains("MAXNATIONCOUNT = 1000", StringComparison.Ordinal), "Delphi maximum nation count is 1000");
    Check(definitions.Contains("TNationInfo = record", StringComparison.Ordinal) &&
          definitions.Contains("wBuilding: Word", StringComparison.Ordinal) &&
          definitions.Contains("wContribution: Word", StringComparison.Ordinal) &&
          definitions.Contains("btMaps: Byte", StringComparison.Ordinal),
        "Delphi nation stats use Word fields and a Byte map count");
    Check(baseObjects.Contains("m_btNation: Word", StringComparison.Ordinal) &&
          players.Contains("m_boBanNationChat: Boolean", StringComparison.Ordinal),
        "member ID and nation-chat state declarations match the managed boundary");
    Check(nations.Contains("Inc(FCount)", StringComparison.Ordinal) &&
          nations.Contains("if PlayObject.m_boBanNationChat then", StringComparison.Ordinal) &&
          nations.Contains("if GetNationIndex(NewName) > 0", StringComparison.Ordinal),
        "count, chat condition, and duplicate-name behavior remain source-led");

    static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
}

static void ValidateNationBehavior()
{
    var host = new MemoryHost();
    var manager = new TNationManage(host);
    Check(manager.Count == 0 && manager[0] is null && manager[1] is null &&
          manager[TNationManage.MAXNATIONCOUNT + 1] is null,
        "initial count and one-based bounds");
    Check(manager.GetNationIndex("") == 0 && manager.GetNationInfo("") is null,
        "empty names have no index or info");

    string namesFile = Path.Combine(host.EnvironmentDirectory, "Nations", "Nations.ini");
    string alphaFile = Path.Combine(host.EnvironmentDirectory, "Nations", "Alpha.ini");
    host.ExistingFiles.Add(namesFile);
    host.IniFor(namesFile).WriteString("Names", "NationalNames1", "  Alpha  ");
    host.IniFor(namesFile).WriteString("Names", "NationalNames1000", "Omega");
    host.ExistingFiles.Add(alphaFile);
    host.IniFor(alphaFile).WriteInteger("Info", "Building", 65537);
    host.IniFor(alphaFile).WriteInteger("Info", "Maps", 258);

    manager.LoadConfig();
    Check(manager.Count == 1 && manager.GetNationIndex("alpha") == 1 &&
          manager.GetNationIndex("OMEGA") == 1000 && manager[1]?.sName == "Alpha",
        "loaded names trim and lookup across the full source range");
    Check(manager[1] is { sRedHomeMap: "Red", wBuilding: 1, btMaps: 2 },
        "source defaults and narrowed integer fields");
    manager.LoadConfig();
    Check(manager.Count == 2, "repeat load increments count as Delphi does");

    var member = new Member(1);
    Check(manager.GetNationName(member) == "Alpha" && manager.IsMember(member),
        "GetNationName registers a valid member");
    manager.AddMember(member);
    Check(manager.IsMember(member), "duplicate member registration is ignored");
    manager.RenameNationName(1, "Alpha");
    Check(manager[1]?.sName == "Alpha" && host.Renames.Count == 0,
        "rename to a name already present exits without changes");
    manager.RenameNationName(1, "Beta");
    Check(manager.GetNationInfo("beta")?.sName == "Beta" && member.NationName == "Beta" &&
          host.Renames.Count == 1 && host.ExistingFiles.Contains(Path.Combine(host.EnvironmentDirectory, "Nations", "Beta.ini")),
        "rename updates member, lookup, and data file");

    var chatMember = new Member(1) { BanNationChat = true };
    manager.AddMember(chatMember);
    manager.SendNationMsg(1, "hello");
    Check(chatMember.Messages is [{ MessageId: 20204, Text: "[Nation]hello" }],
        "message ID and configured prefix reach enabled member");
    chatMember.BanNationChat = false;
    manager.SendNationMsg(1, "suppressed");
    Check(chatMember.Messages.Count == 1, "chat condition preserves the source flag behavior");
    manager.DeleteMember(chatMember);
    Check(!manager.IsMember(chatMember), "member deletion removes the matching object");

    manager.SaveConfig(1);
    Check(host.IniFor(Path.Combine(host.EnvironmentDirectory, "Nations", "Beta.ini"))
              .ReadString("Info", "HomeMap", "") == "Home",
        "save writes the configured default home map");
}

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
    public void SendMessage(INationMember source, int messageId, int p1, int p2, int p3, int p4, string text) =>
        Messages.Add((messageId, text));
}

sealed class MemoryHost : INationManagerHost
{
    private readonly Dictionary<string, MemoryIni> _inis = new(StringComparer.OrdinalIgnoreCase);
    public string EnvironmentDirectory { get; } = Path.Combine(Path.GetTempPath(), "wave37-002-nations");
    public string DefaultRedHomeMap => "Red";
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
    public string ReadString(string section, string key, string defaultValue) =>
        _values.TryGetValue((section, key), out string? value) ? value : defaultValue;
    public int ReadInteger(string section, string key, int defaultValue) =>
        int.TryParse(ReadString(section, key, defaultValue.ToString()), out int value) ? value : defaultValue;
    public void WriteString(string section, string key, string value) => _values[(section, key)] = value;
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString());
    public void Dispose() { }
}
