using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ValidateManifestAndSourceEvidence();
ValidateM2MigrationPlan();
ValidateNationManager();
ValidateNoticeCache();
ValidateNoticeFileHostEncoding();
Console.WriteLine("Wave13 manifest 059 strict Release checks passed.");

static void ValidateManifestAndSourceEvidence()
{
    string root = AppContext.BaseDirectory;
    using JsonDocument assignments = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "audit-assignments.json")));
    JsonElement task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "059");
    var expected = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["M2Engine\\MySqlM2DataDB.pas"] = "CSharpPort\\staged\\M2Engine\\MySqlM2DataDB.cs",
        ["M2Engine\\MySqlStorageDB.pas"] = "CSharpPort\\staged\\M2Engine\\MySqlStorageDB.cs",
        ["M2Engine\\MySqlUserShopDB.pas"] = "CSharpPort\\staged\\M2Engine\\MySqlUserShopDB.cs",
        ["M2Engine\\Nations.pas"] = "CSharpPort\\staged\\M2Engine\\Nations.cs",
        ["M2Engine\\NoticeM.pas"] = "CSharpPort\\staged\\M2Engine\\NoticeM.cs"
    };
    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 059 assigns five source files");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string? candidate), $"manifest source is in the exact task 059 set: {source}");
        string[] mappings = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(item => item.GetString()!).ToArray();
        Check(mappings.SequenceEqual([candidate], StringComparer.Ordinal), $"manifest candidate mapping is exact for {source}");
        string sourceName = Path.GetFileName(source);
        string candidateName = Path.GetFileNameWithoutExtension(candidate!) + ".candidate.cs";
        Check(File.Exists(Path.Combine(root, sourceName)), $"Pascal source copied for {sourceName}");
        Check(File.Exists(Path.Combine(root, candidateName)), $"staged candidate copied for {candidateName}");
    }

    string migrationSource = Read("MySqlM2DataDB.pas");
    string migrationPort = Read("MySqlM2DataDB.candidate.cs");
    Check(migrationSource.Contains("DB_Version = 20180615", StringComparison.Ordinal) &&
          migrationSource.Contains("DB_Version = 20200813", StringComparison.Ordinal) &&
          migrationPort.Contains("20180615, 20190314, 20190606, 20190929, 20200813", StringComparison.Ordinal),
        "migration candidate carries the source's five recognized database versions");

    string storageSource = Read("MySqlStorageDB.pas");
    string storagePort = Read("MySqlStorageDB.candidate.cs");
    Check(storageSource.Contains("where ItemType = 0 and ParentID = A.StorageID", StringComparison.Ordinal) &&
          storagePort.Contains("where ItemType = 0 and ParentID = A.StorageID", StringComparison.Ordinal) &&
          storageSource.Contains("STORAGEEX_ITEM_TYPE", StringComparison.Ordinal) &&
          storagePort.Contains("storageItemType", StringComparison.Ordinal),
        "storage retains the source's bulk-query type zero and configured item type paths");

    string shopSource = Read("MySqlUserShopDB.pas");
    string shopPort = Read("MySqlUserShopDB.candidate.cs");
    Check(shopSource.Contains("DoGetHumanItemWithMakeIndex", StringComparison.Ordinal) &&
          shopSource.Contains("DoGetSelledAndNoGetMoneyTotal", StringComparison.Ordinal) &&
          shopPort.Contains("GetHumanItemWithMakeIndex", StringComparison.Ordinal) &&
          shopPort.Contains("GetSoldAndUnclaimedTotals", StringComparison.Ordinal) &&
          shopPort.Contains("parameter.ParameterName =", StringComparison.Ordinal) && shopPort.Contains("Parameters.Add(parameter)", StringComparison.Ordinal),
        "user-shop candidate covers the source lookup/total operations and uses bound parameters");

    string nationSource = Read("Nations.pas");
    string nationPort = Read("Nations.candidate.cs");
    Check(nationSource.Contains("Inc(FCount)", StringComparison.Ordinal) &&
          nationPort.Contains("_count++", StringComparison.Ordinal) &&
          nationSource.Contains("PlayObject.m_boBanNationChat", StringComparison.Ordinal) &&
          nationPort.Contains("member.BanNationChat", StringComparison.Ordinal),
        "nation candidate retains source count and chat-condition behavior");

    string noticeSource = Read("NoticeM.pas");
    string noticePort = Read("NoticeM.candidate.cs");
    Check(noticeSource.Contains("NoticeList[I].sMsg := ''", StringComparison.Ordinal) &&
          noticePort.Contains("Capacity = 100", StringComparison.Ordinal) &&
          noticeSource.Contains("NoticeList[n14].sMsg := sStr", StringComparison.Ordinal) &&
          noticePort.Contains("notice.Name = noticeName", StringComparison.Ordinal),
        "notice candidate retains the 100-slot cache and name assignment behavior");

    static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
}

static void ValidateM2MigrationPlan()
{
    int[][] expected = [[1, 2, 3, 4, 5], [2, 3, 4, 5], [3, 4, 5], [4, 5], [5]];
    int[] versions = [20180615, 20190314, 20190606, 20190929, 20200813];
    for (int index = 0; index < versions.Length; index++)
        Check(MySqlM2SchemaMigrator.Plan(versions[index]).SequenceEqual(expected[index]),
            $"M2 migration ordering for {versions[index]}");
    Check(MySqlM2SchemaMigrator.Plan(0).Count == 0 &&
          MySqlM2SchemaMigrator.Plan(20200916).Count == 0 &&
          MySqlM2SchemaMigrator.Plan(20200917).Count == 0,
        "unknown, current and future versions do not trigger source migrations");
    Check(MySqlM2SchemaMigrator.StepSql(5).Count == 6 &&
          MySqlM2SchemaMigrator.StepSql(5)[5].Contains("VARCHAR(30)", StringComparison.Ordinal),
        "last source migration rebuilds three indexed tables with the text width");
}

static void ValidateNationManager()
{
    var host = new MemoryNationHost();
    var manager = new TNationManage(host);
    Check(manager.Count == 0 && manager[0] is null &&
          manager[TNationManage.MAXNATIONCOUNT + 1] is null,
        "nation manager starts empty and enforces one-based bounds");

    string namesFile = Path.Combine(host.EnvironmentDirectory, "Nations", "Nations.ini");
    string alphaFile = Path.Combine(host.EnvironmentDirectory, "Nations", "Alpha.ini");
    host.ExistingFiles.Add(namesFile);
    host.IniFor(namesFile).WriteString("Names", "NationalNames1", "  Alpha  ");
    host.IniFor(namesFile).WriteString("Names", "NationalNames2", "École");
    host.ExistingFiles.Add(alphaFile);
    host.IniFor(alphaFile).WriteInteger("Info", "Building", 65537);
    host.IniFor(alphaFile).WriteInteger("Info", "Maps", 258);

    manager.LoadConfig();
    Check(manager.Count == 1 && manager.GetNationIndex("alpha") == 1 &&
          manager[1] is { sName: "Alpha", sRedHomeMap: "Red", wBuilding: 1, btMaps: 2 },
        "nation load trims names, applies defaults and narrows legacy word/byte values");
    Check(manager.GetNationIndex("ÉCOLE") == 2 && manager.GetNationIndex("école") == 0,
        "nation lookup uses Delphi's ordinal ASCII-only CompareText case fold, not locale Unicode folding");
    manager.LoadConfig();
    Check(manager.Count == 2, "repeated nation loads increment count as the source does");

    var member = new NationMember(1);
    Check(manager.GetNationName(member) == "Alpha" && manager.IsMember(member),
        "nation lookup auto-registers a member");
    manager.AddMember(member);
    Check(manager.IsMember(member), "duplicate nation membership is ignored");
    manager.RenameNationName(1, "Beta");
    Check(manager.GetNationInfo("beta")?.sName == "Beta" && member.NationName == "Beta" &&
          host.Renames.Count == 1,
        "rename updates the source config, member, and nation file");

    var chatMember = new NationMember(1) { BanNationChat = true };
    manager.AddMember(chatMember);
    manager.SendNationMsg(1, "hello");
    Check(chatMember.Messages is [{ MessageId: 20204, Text: "[Nation]hello" }],
        "nation message applies configured prefix and message ID");
    chatMember.BanNationChat = false;
    manager.SendNationMsg(1, "suppressed");
    Check(chatMember.Messages.Count == 1, "nation chat condition follows the source flag");

    manager.SaveConfig(1);
    Check(host.IniFor(Path.Combine(host.EnvironmentDirectory, "Nations", "Beta.ini"))
              .ReadString("Info", "HomeMap", "") == "Home",
        "nation save writes source-configured defaults");
}

static void ValidateNoticeCache()
{
    var host = new MemoryNoticeHost();
    using var manager = new NoticeManager(host);
    var output = new List<string>();
    host.Files["notices/Daily.txt"] = ["line one", "line two"];

    Check(manager.GetNoticeMsg("Daily", output) && output.SequenceEqual(["line one", "line two"]),
        "first notice lookup loads and appends file lines");
    Check(manager.NoticeList[0].Name == "Daily" && manager.NoticeList[0].CachedLines?.Count == 2,
        "first free notice cache slot receives the name and lines");
    host.ReadCount = 0;
    output.Clear();
    Check(manager.GetNoticeMsg("daily", output) && output.SequenceEqual(["line one", "line two"]) && host.ReadCount == 0,
        "notice cache name lookup ignores case and avoids disk reload");

    host.Files["notices/Daily.txt"] = ["refreshed"];
    manager.LoadingNotice();
    output.Clear();
    Check(manager.GetNoticeMsg("DAILY", output) && output.SequenceEqual(["refreshed"]),
        "LoadingNotice replaces lines for an already named cache slot");

    host.Files["notices/Broken.txt"] = ["unreachable"];
    host.ThrowOnRead.Add("notices/Broken.txt");
    Check(manager.GetNoticeMsg("Broken", output) && manager.NoticeList[1].Name == "Broken" &&
          manager.NoticeList[1].CachedLines?.Count == 0 && host.Logs.Count == 1,
        "failed file read logs, caches the source name, and reports the source success result");

    output.Clear();
    Check(!manager.GetNoticeMsg("Missing", output) && output.Count == 0,
        "unknown notice without a file does not claim success");
    for (int index = 2; index < NoticeManager.Capacity; index++)
    {
        string name = "Notice" + index;
        host.Files["notices/" + name + ".txt"] = [name];
        Check(manager.GetNoticeMsg(name, output), $"available notice cache slot {index}");
    }
    host.Files["notices/Overflow.txt"] = ["overflow"];
    Check(!manager.GetNoticeMsg("Overflow", output), "notice manager does not exceed its 100 source slots");

    manager.Dispose();
    bool disposed = false;
    try { _ = manager.GetNoticeMsg("Daily", output); }
    catch (ObjectDisposedException) { disposed = true; }
    Check(disposed, "disposed notice manager rejects subsequent operations");
}

static void ValidateNoticeFileHostEncoding()
{
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    int codePage = OperatingSystem.IsWindows()
        ? checked((int)NoticeEncodingNative.GetACP())
        : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
    Encoding ansi = Encoding.GetEncoding(codePage);
    var host = new NoticeFileHost(Path.Combine(Path.GetTempPath(), "manifest059-notice"));
    Check(host.Encoding.CodePage == ansi.CodePage,
        "default notice file host uses the process ANSI code page");

    string? sample = null;
    byte[]? bytes = null;
    foreach (string candidate in new[] { "é", "€", "中", "Ж", "あ", "漢", "ñ", "ø" })
    {
        try
        {
            byte[] encoded = ansi.GetBytes(candidate);
            if (ansi.GetString(encoded) == candidate && Encoding.Latin1.GetString(encoded) != candidate)
            {
                sample = candidate;
                bytes = encoded;
                break;
            }
        }
        catch (EncoderFallbackException)
        {
        }
    }
    Check(sample is not null && bytes is not null,
        "current ANSI code page has a non-ASCII sample distinguishable from Latin-1");

    string directory = Path.Combine(Path.GetTempPath(), "manifest059-notice-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        string fileName = Path.Combine(directory, "sample.txt");
        File.WriteAllBytes(fileName, bytes!);
        var fileHost = new NoticeFileHost(directory + Path.DirectorySeparatorChar);
        Check(fileHost.ReadAllLines(fileName).SequenceEqual([sample!]),
            "default notice file host decodes non-ASCII bytes as ANSI");
        Check(new NoticeFileHost(directory, Encoding.Latin1).Encoding.CodePage == Encoding.Latin1.CodePage,
            "explicit notice file encoding override remains honored");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

sealed class NationMember(ushort nationId) : INationMember
{
    public ushort NationId { get; } = nationId;
    public string NationName { get; set; } = string.Empty;
    public bool BanNationChat { get; set; }
    public List<(int MessageId, string Text)> Messages { get; } = [];
    public void SendMessage(INationMember source, int messageId, int p1, int p2, int p3, int p4, string text) =>
        Messages.Add((messageId, text));
}

sealed class MemoryNationHost : INationManagerHost
{
    private readonly Dictionary<string, MemoryNationIni> _inis = new(StringComparer.OrdinalIgnoreCase);
    public string EnvironmentDirectory { get; } = Path.Combine(Path.GetTempPath(), "manifest059-nations");
    public string DefaultRedHomeMap => "Red";
    public int DefaultRedHomeX => 1;
    public int DefaultRedHomeY => 2;
    public string DefaultHomeMap => "Home";
    public int DefaultHomeX => 3;
    public int DefaultHomeY => 4;
    public bool ShowNationMessagePrefix => true;
    public string NationMessagePrefix => "[Nation]";
    public byte NationMessageForegroundColor => 5;
    public byte NationMessageBackgroundColor => 6;
    public int NationMessageId => 20204;
    public HashSet<string> ExistingFiles { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Renames { get; } = [];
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
    public MemoryNationIni IniFor(string path)
    {
        if (!_inis.TryGetValue(path, out MemoryNationIni? ini)) _inis[path] = ini = new MemoryNationIni();
        return ini;
    }
    public void Log(string message) { }
}

sealed class MemoryNationIni : INationIni
{
    private readonly Dictionary<(string Section, string Key), string> _values = [];
    public string ReadString(string section, string key, string defaultValue) =>
        _values.TryGetValue((section, key), out string? value) ? value : defaultValue;
    public int ReadInteger(string section, string key, int defaultValue) =>
        int.TryParse(ReadString(section, key, defaultValue.ToString()), out int value) ? value : defaultValue;
    public void WriteString(string section, string key, string value) => _values[(section, key)] = value;
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString());
    public void Dispose() { }
}

sealed class MemoryNoticeHost : INoticeManagerHost
{
    public string NoticeDirectory => "notices/";
    public Dictionary<string, IReadOnlyList<string>> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ThrowOnRead { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Logs { get; } = [];
    public int ReadCount { get; set; }
    public bool FileExists(string path) => Files.ContainsKey(path);
    public IReadOnlyList<string> ReadAllLines(string path)
    {
        ReadCount++;
        if (ThrowOnRead.Contains(path)) throw new IOException("simulated read failure");
        return Files[path];
    }
    public void LogError(string message) => Logs.Add(message);
}

static class NoticeEncodingNative
{
    [DllImport("kernel32.dll")]
    internal static extern uint GetACP();
}




