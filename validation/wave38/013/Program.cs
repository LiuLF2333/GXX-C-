using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Guild.pas"));
var methodStart = source.IndexOf("function TGuild.GetGuildMasterCount", StringComparison.Ordinal);
var methodEnd = source.IndexOf("procedure TGuild.GetGuildMaster(", methodStart, StringComparison.Ordinal);
Check(methodStart >= 0 && methodEnd > methodStart, "Delphi master-count method is present");
var method = source.AsSpan(methodStart, methodEnd - methodStart);
Check(method.IndexOf("Result := 0", StringComparison.Ordinal) >= 0 &&
      method.IndexOf("Result := GuildRank.MemberList.Count", StringComparison.Ordinal) >= 0 &&
      method.IndexOf("Inc(Result", StringComparison.Ordinal) < 0,
    "Delphi overwrites the result for each rank-one record instead of summing duplicate records");
Check(source.Contains("AddMember.Sex := StrToIntDef(sSex, 0);", StringComparison.Ordinal) &&
      source.Contains("AddMember.Job := StrToIntDef(sJob, 0);", StringComparison.Ordinal) &&
      source.Contains("AddMember.Level := StrToIntDef(sLevel, 0);", StringComparison.Ordinal),
    "Delphi join-request fields parse through StrToIntDef before narrowing");
Check(source.Contains("GuildWar.dwWarTime := Str_ToInt(Trim(s20), 0);", StringComparison.Ordinal),
    "Delphi war reload reads s20 instead of treating the next token as a duration");
Check(source.Contains("n2C := Str_ToInt(s1C, 0);", StringComparison.Ordinal) &&
      source.Contains("GuildRank.nRankNo := Str_ToInt(sRankNo, 99);", StringComparison.Ordinal),
    "Delphi rank numbers use Str_ToInt before storing them in Integer fields");
Check(source.Contains("    Sex: Byte;", StringComparison.Ordinal) &&
      source.Contains("    Job: Byte;", StringComparison.Ordinal) &&
      source.Contains("    Level: LongWord;", StringComparison.Ordinal) &&
      source.Contains("    dwWarTime: LongWord;", StringComparison.Ordinal) &&
      source.Contains("    nRankNo: Integer;", StringComparison.Ordinal),
    "Delphi assigns parsed integers into narrower byte, word, and integer fields");
Check(source.Contains("GuildWar.Guild := g_GuildManager.FindGuild(s1C);", StringComparison.Ordinal) &&
      source.Contains("GuildWarList.AddObject(TGuild(GuildWar.Guild).sGuildName, TObject(GuildWar));", StringComparison.Ordinal),
    "Delphi war reload resolves every token without excluding the current guild");
int rankTitleLengthCheck = source.IndexOf(
    "if Length(sRankName) > g_Config.nGuildRankNameLen then", StringComparison.Ordinal);
int rankTitleTrimAssignment = rankTitleLengthCheck < 0
    ? -1
    : source.IndexOf("GuildRank.sRankName := Trim(sRankName);", rankTitleLengthCheck, StringComparison.Ordinal);
Check(rankTitleLengthCheck >= 0 && rankTitleTrimAssignment > rankTitleLengthCheck,
    "Delphi UpdateRank truncates the rank title before assigning Trim(sRankName)");

var root = Path.Combine(Path.GetTempPath(), "guild-master-count-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var runtime = new Runtime(root);
    var guild = new Guild("DuplicateRanks", runtime);
    AddRank(guild, 1, "First", "A", "B");
    AddRank(guild, 99, "Member", "C");
    AddRank(guild, 1, "Second", "D");
    AddRank(guild, 1, "Last", "E", "F", "G");
    Check(guild.GuildMasterCount == 3,
        "master count uses the member count of the last rank-one entry, matching Delphi's loop assignment");

    var noMasters = new Guild("NoMasters", runtime);
    AddRank(noMasters, 99, "Member", "A");
    Check(noMasters.GuildMasterCount == 0, "master count is zero when no rank-one entry exists");

    ValidateJoinRequestParsing(root);
    ValidateDiplomacyReload(root);
    ValidateWarReload(root);
    ValidateLoadedRankParsing(root);
    ValidateUpdatedRankParsing(root);
    ValidateUpdatedRankTitleOrder(root);
}
finally
{
    Directory.Delete(root, recursive: true);
}

Console.WriteLine("Wave38/013 guild parity checks passed.");

static void AddRank(Guild guild, int number, string title, params string[] names)
{
    var rank = new GuildRank(number, title);
    foreach (var name in names) rank.Members.Add(new GuildMember(name));
    guild.Ranks.Add(rank);
}

static void ValidateJoinRequestParsing(string root)
{
    var directory = Path.Combine(root, "join-request");
    Directory.CreateDirectory(directory);
    var runtime = new Runtime(directory);
    var guild = new Guild("Joiners", runtime);
    var path = Path.Combine(directory, "Joiners.add");
    File.WriteAllLines(path,
    [
        "Alice\t-1\t258\t$80000000\t2025/01/02 03:04:05",
        "Bob\t255\t10 \t-1\t2025/01/03 03:04:05",
        "Carol\t2147483648\t$0101\t4294967295\t2025/01/04 03:04:05",
        "Dave\t  -2\tx100\t+$1\t2025/01/05 03:04:05",
        "\tEve\t0x80\t\t+0x1FE\t-0x1\t2025/01/06 03:04:05",
        "Frank\t-2147483648\t$FFFFFFFF\t2147483647\t2025/01/07 03:04:05",
        "Grace\t10\0ignored\t20\0tail\t30\0tail\t2025/01/08 03:04:05",
        "Henry\t$10\0ignored\tx30\0tail\t+$30\0tail\t2025/01/09 03:04:05"
    ], runtime.LegacyEncoding);

    Check(guild.LoadWantAddMembers(path) && guild.WantAddMemberCount == 8,
        "join-request fixture loads all eight records");
    CheckJoin(guild.WantAddMembers[0], "Alice", 255, 2, 0x80000000u,
        "signed and overflowing StrToIntDef results narrow to Sex/Job/Level bit patterns");
    CheckJoin(guild.WantAddMembers[1], "Bob", 255, 0, uint.MaxValue,
        "trailing whitespace falls back to zero while -1 narrows to uint.MaxValue");
    CheckJoin(guild.WantAddMembers[2], "Carol", 0, 1, 0,
        "signed Int32 overflow falls back while dollar-hex byte values narrow");
    CheckJoin(guild.WantAddMembers[3], "Dave", 254, 0, 1,
        "leading spaces and Delphi hexadecimal prefixes feed the same narrowing path");
    CheckJoin(guild.WantAddMembers[4], "Eve", 128, 254, uint.MaxValue,
        "0x forms, signed hex, and GetValidStr3_Ex leading/repeated tab skipping match Delphi");
    CheckJoin(guild.WantAddMembers[5], "Frank", 0, 255, 2147483647u,
        "Int32 minimum and full-width signed bit patterns narrow through Byte and LongWord");
    CheckJoin(guild.WantAddMembers[6], "Grace", 10, 20, 30,
        "decimal join fields stop at an embedded NUL like Delphi's _ValLong");
    CheckJoin(guild.WantAddMembers[7], "Henry", 16, 48, 48,
        "signed and prefixed hexadecimal join fields stop at an embedded NUL");

    File.WriteAllLines(path,
    [
        "Reloaded\t1\t2\t3\t2025/01/10 03:04:05"
    ], runtime.LegacyEncoding);
    Check(guild.LoadWantAddMembers(path) && guild.WantAddMemberCount == 9 &&
          guild.WantAddMembers[0].UserName == "Alice" &&
          guild.WantAddMembers[^1].UserName == "Reloaded",
        "LoadWantAddMembers appends to the existing request list instead of clearing it");

    var badDateDirectory = Path.Combine(root, "join-request-bad-date");
    Directory.CreateDirectory(badDateDirectory);
    var badDateGuild = new Guild("BadDate", new Runtime(badDateDirectory));
    string badDatePath = Path.Combine(badDateDirectory, "BadDate.add");
    File.WriteAllLines(badDatePath,
    [
        "Zoe\t1\t2\t3\t2025/01/11 03:04:05",
        "Yuri\t1\t2\t3\tnot-a-date",
        "Xavier\t1\t2\t3\t2025/01/12 03:04:05"
    ], Encoding.UTF8);
    Check(badDateGuild.LoadWantAddMembers(badDatePath) &&
          badDateGuild.WantAddMemberCount == 2 &&
          badDateGuild.WantAddMembers[0].UserName == "Zoe" &&
          badDateGuild.WantAddMembers[1].UserName == "Yuri" &&
          badDateGuild.WantAddMembers[1].AddTime == DateTime.MinValue,
        "a bad StrToDateTime value stops the enclosing Delphi try block after the request was appended");
}

static void CheckJoin(GuildJoinRequest request, string name, byte sex, byte job, uint level, string message)
{
    Check(request.UserName == name && request.Sex == sex && request.Job == job && request.Level == level, message);
}

static void ValidateWarReload(string root)
{
    var directory = Path.Combine(root, "war-reload");
    Directory.CreateDirectory(directory);
    var runtime = new Runtime(directory);
    File.WriteAllLines(runtime.GuildListFile,
        ["WarOne", "WarTwo", "WarSelf", "EnemyOne", "EnemyTwo"], runtime.LegacyEncoding);
    File.WriteAllLines(Path.Combine(directory, "WarOne.txt"),
        ["Notices", "Wars", "+EnemyOne 180000", "Allies", "Members", "#1 Chief", "+Alice"], runtime.LegacyEncoding);
    File.WriteAllLines(Path.Combine(directory, "WarTwo.txt"),
        ["Notices", "Wars", "+EnemyOne EnemyTwo", "Allies", "Members", "#1 Chief", "+Alice"], runtime.LegacyEncoding);
    File.WriteAllLines(Path.Combine(directory, "WarSelf.txt"),
        ["Notices", "Wars", "+WarSelf 12345", "Allies", "Members", "#1 Chief", "+Alice"], runtime.LegacyEncoding);
    File.WriteAllText(Path.Combine(directory, "EnemyOne.txt"), string.Empty, runtime.LegacyEncoding);
    File.WriteAllText(Path.Combine(directory, "EnemyTwo.txt"), string.Empty, runtime.LegacyEncoding);

    var manager = new GuildManager(runtime);
    manager.LoadGuildInfo();
    var warOne = manager.FindGuild("WarOne") ?? throw new InvalidOperationException("WarOne did not load.");
    var warTwo = manager.FindGuild("WarTwo") ?? throw new InvalidOperationException("WarTwo did not load.");
    var warSelf = manager.FindGuild("WarSelf") ?? throw new InvalidOperationException("WarSelf did not load.");

    Check(warOne.Wars.Count == 1 && warOne.Wars[0].Guild.Name == "EnemyOne" &&
          warOne.Wars[0].Duration == 0 && warOne.Wars[0].StartedAt == 1000,
        "standard section order leaves s20 empty, so +Enemy 12345 restores a zero duration");
    Check(warTwo.Wars.Select(war => war.Guild.Name).SequenceEqual(["EnemyOne", "EnemyTwo"]) &&
          warTwo.Wars.All(war => war.Duration == 0 && war.StartedAt == 1000),
        "every war-line token is looked up as a guild name with a zero duration");
    Check(warSelf.Wars.Count == 1 && ReferenceEquals(warSelf.Wars[0].Guild, warSelf) &&
          warSelf.Wars[0].Duration == 0 && warSelf.Wars[0].StartedAt == 1000,
        "war reload retains a self-guild entry because Delphi does not filter it out");

    runtime.TickCount = 1_001;
    manager.Run();
    Check(warOne.Wars.Count == 0 && warTwo.Wars.Count == 0 && warSelf.Wars.Count == 0,
        "zero-duration reloaded wars expire on the first tick advance (elapsed > duration)");
}

static void ValidateDiplomacyReload(string root)
{
    var directory = Path.Combine(root, "diplomacy");
    Directory.CreateDirectory(directory);
    var runtime = new Runtime(directory);
    string[] names = ["Diplomacy", "Untrimmed", "First", "Second", "Third", "Fourth"];
    File.WriteAllLines(runtime.GuildListFile, names, runtime.LegacyEncoding);
    foreach (var name in names)
        File.WriteAllLines(Path.Combine(directory, name + ".txt"),
            ["Members", "#1 Chief", "+Alice"], runtime.LegacyEncoding);

    File.WriteAllLines(Path.Combine(directory, "Diplomacy.txt"),
    [
        "Allies",
        "+First Second Third Fourth",
        "Attention",
        "+First Second First Second",
        "RequestAll",
        "+Third Fourth",
        "Members",
        "#1 Chief",
        "+Alice"
    ], runtime.LegacyEncoding);
    File.WriteAllLines(Path.Combine(directory, "Untrimmed.txt"),
    [
        "Allies",
        "+First\u00A0 Second",
        "+First\t Third",
        "Attention",
        "+First\u00A0 Second",
        "RequestAll",
        "+First\t Third",
        "Members",
        "#1 Chief",
        "+Alice"
    ], runtime.LegacyEncoding);

    var manager = new GuildManager(runtime);
    manager.LoadGuildInfo();
    var diplomacy = manager.FindGuild("Diplomacy")
        ?? throw new InvalidOperationException("Diplomacy guild did not load.");
    var untrimmed = manager.FindGuild("Untrimmed")
        ?? throw new InvalidOperationException("Untrimmed guild did not load.");

    Check(diplomacy.Allies.Select(guild => guild.Name).SequenceEqual(["First", "Third"]) &&
          diplomacy.AttentionGuilds.Select(guild => guild.Name).SequenceEqual(["First", "First"]) &&
          diplomacy.RequestAllGuilds.Select(guild => guild.Name).SequenceEqual(["Third"]),
        "diplomacy sections consume two tokens per iteration, ignore the second, and retain duplicate references");
    Check(untrimmed.Allies.Count == 0 &&
          untrimmed.AttentionGuilds.Count == 0 &&
          untrimmed.RequestAllGuilds.Count == 0,
        "diplomacy tokenization skips only ASCII space/comma and never trims NBSP or tab");
}

static void ValidateLoadedRankParsing(string root)
{
    var directory = Path.Combine(root, "loaded-ranks");
    Directory.CreateDirectory(directory);
    var runtime = new Runtime(directory);
    var guild = new Guild("RankLoader", runtime);
    var path = Path.Combine(directory, "ranks.txt");
    File.WriteAllLines(path,
    [
        "Members",
        "#4294967296 Zero",
        "#9223372036854775808 Overflow",
        "#0x10000000000000001 HexOverflow",
        "#$1 DollarGate",
        "#x1 HexGate",
        "#4294967297 Chief",
        "+Alice",
        "#4294967395 Member",
        "+Bob",
        "#+$100000003 HexDollar",
        "+Carol",
        "#0x100000004 HexC",
        "+Dave"
    ], runtime.LegacyEncoding);

    Check(guild.LoadGuildFile(path), "rank fixture loads");
    Check(guild.Ranks.Count == 4 &&
          guild.Ranks[0].RankNumber == 1 && guild.Ranks[0].RankName == "Chief" &&
          guild.Ranks[0].Members.Select(member => member.Name).SequenceEqual(["Alice"]) &&
          guild.Ranks[1].RankNumber == 99 && guild.Ranks[1].RankName == "Member" &&
          guild.Ranks[1].Members.Select(member => member.Name).SequenceEqual(["Bob"]) &&
          guild.Ranks[2].RankNumber == 3 && guild.Ranks[2].RankName == "HexDollar" &&
          guild.Ranks[2].Members.Select(member => member.Name).SequenceEqual(["Carol"]) &&
          guild.Ranks[3].RankNumber == 4 && guild.Ranks[3].RankName == "HexC" &&
          guild.Ranks[3].Members.Select(member => member.Name).SequenceEqual(["Dave"]),
        "loaded ranks narrow decimal and signed $/0x Int64 values to low 32 bits and reject gate/overflow defaults");

    var trimRuntime = new Runtime(directory) { RankNameLengthLimit = 4 };
    var trimGuild = new Guild("LoadTrimOrder", trimRuntime);
    string trimPath = Path.Combine(directory, "load-trim-order.txt");
    File.WriteAllLines(trimPath, ["Members", "#1   Chief", "+Alice"], trimRuntime.LegacyEncoding);
    Check(trimGuild.LoadGuildFile(trimPath) &&
          trimGuild.Ranks.Count == 1 && trimGuild.Ranks[0].RankName == "Chie",
        "guild-file rank loading trims before applying the configured title length");
}

static void ValidateUpdatedRankParsing(string root)
{
    var directory = Path.Combine(root, "updated-ranks");
    Directory.CreateDirectory(directory);
    var runtime = new Runtime(directory);
    var guild = new Guild("RankUpdater", runtime);
    AddRank(guild, 1, "OldChief", "Alice");
    AddRank(guild, 99, "OldMember", "Bob");

    string rankData = "# +$100000001 Chief\r\nAlice Bob\r\n#<0x100000063 Member";
    Check(guild.UpdateRanks(rankData) == 0,
        "UpdateRanks accepts widened signed-$/0x rank numbers after GetValidStr3-style delimiter handling");
    Check(guild.Ranks.Count == 2 &&
          guild.Ranks[0].RankNumber == 1 && guild.Ranks[0].RankName == "Chief" &&
          guild.Ranks[0].Members.Select(member => member.Name).SequenceEqual(["Alice", "Bob"]) &&
          guild.Ranks[1].RankNumber == 99 && guild.Ranks[1].RankName == "Member" &&
          guild.Ranks[1].Members.Count == 0,
        "updated rank numbers retain the Delphi Int64-to-Integer narrowing result");
}

static void ValidateUpdatedRankTitleOrder(string root)
{
    var directory = Path.Combine(root, "rank-title-order");
    Directory.CreateDirectory(directory);
    var runtime = new Runtime(directory) { RankNameLengthLimit = 4 };
    var guild = new Guild("RankTitleOrder", runtime);
    AddRank(guild, 1, "OldChief", "Alice");

    string rankData = "#1   Chief\r\nAlice\r\n#99 \t\u00A0Member";
    Check(guild.UpdateRanks(rankData) == 0,
        "rank title order fixture updates");
    Check(guild.Ranks.Count == 2 &&
          guild.Ranks[0].RankName == "Ch" &&
          guild.Ranks[1].RankNumber == 99 &&
          guild.Ranks[1].RankName == "\u00A0Me",
        "UpdateRank truncates the raw GetValidStr3 title first and then applies DelphiTrim (U+0000..U+0020 only)");
}

sealed class Runtime(string root) : IGuildRuntime
{
    public string GuildDirectory => root;
    public string GuildListFile => Path.Combine(root, "GuildList.txt");
    public int ServerIndex => 0;
    public int DefaultMemberLimit => 30;
    public int RankNameLengthLimit { get; set; } = 30;
    public string ChiefRankName => "Chief";
    public string MemberRankName => "Member";
    public string NoticeHeader => "Notices";
    public string WarHeader => "Wars";
    public string AllyHeader => "Allies";
    public string MemberHeader => "Members";
    public string AttentionHeader => "Attention";
    public string RequestAllHeader => "RequestAll";
    public string FormatGuildWarMessage(bool alreadyAtWar, string otherGuildName, uint durationMinutes) => otherGuildName;
    public uint WarDurationMilliseconds => 180_000;
    public uint TickCount { get; set; } = 1_000;
    public Encoding LegacyEncoding => Encoding.UTF8;
    public bool IsNewGuildSystemEnabled => true;
    public bool ShowGuildMessagePrefix => false;
    public string GuildMessagePrefix => string.Empty;
    public bool RecordGuildMessages => false;
    public bool IsGuildNameAllowed(string guildName) => true;
    public IGuildPlayer? FindPlayer(string characterName) => null;
    public bool IsRankNameFiltered(string rankName) => false;
    public void SaveGuildList(IReadOnlyList<string> guildNames) { }
    public void SaveGuildConfiguration(string guildName, GuildConfiguration configuration) { }
    public GuildConfiguration LoadGuildConfiguration(string guildName, GuildConfiguration defaults) => defaults;
    public void SendGuildScript(string label, Guild guild) { }
    public void Log(string message) { }
}
