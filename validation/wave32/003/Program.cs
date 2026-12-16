using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var root = Path.Combine(Path.GetTempPath(), "guild-ranks-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var oldSystem = new Runtime(root) { NewGuildSystem = false };
    var oneOfflineChief = new Guild("OneOffline", oldSystem);
    oneOfflineChief.Ranks.Add(Rank(1, "Chief", "A"));
    Check(oneOfflineChief.UpdateRanks("#1 <ChiefNew>\nA") == -5,
        "Delphi returns -5 when the single member in the first rank is offline under the old guild system");

    oldSystem.OnlineCharacter = "OnlineChief";
    var normalUpdate = new Guild("Normal", oldSystem);
    normalUpdate.Ranks.Add(Rank(1, "Chief", "OnlineChief"));
    Check(normalUpdate.UpdateRanks("#1 <ChiefNew>\nOnlineChief") == 0,
        "an online single-member chief rank accepts an ordinary rank-title update");
    oldSystem.OnlineCharacter = null;

    var twoOfflineChiefs = new Guild("TwoOffline", oldSystem);
    twoOfflineChiefs.Ranks.Add(Rank(1, "Chief", "A"));
    twoOfflineChiefs.Ranks.Add(Rank(99, "Member", "B"));
    Check(twoOfflineChiefs.UpdateRanks("#1 <Chief>\nA B") == 0,
        "Delphi decrements once and accepts a two-member first rank even when the first member is offline");

    var newSystem = new Runtime(root) { NewGuildSystem = true };
    var duplicateChiefNumber = new Guild("DuplicateChiefNumber", newSystem);
    duplicateChiefNumber.Ranks.Add(Rank(1, "Chief", "A"));
    duplicateChiefNumber.Ranks.Add(Rank(99, "Member", "B C"));
    var duplicateRankResult = duplicateChiefNumber.UpdateRanks("#1 <Chief>\nA\n#1 <Deputy>\nB C");
    Check(duplicateRankResult == -7,
        $"Delphi reports duplicate rank numbers as -7 after validating only the first rank's chief-member limit (got {duplicateRankResult})");

    var tooManyFirstRankMembers = new Guild("TooManyFirstRankMembers", newSystem);
    tooManyFirstRankMembers.Ranks.Add(Rank(1, "Chief", "A B C"));
    Check(tooManyFirstRankMembers.UpdateRanks("#1 <ChiefNew>\nA B C") == -4,
        "Delphi returns -4 when the first rank itself has more than two members");
}
finally
{
    Directory.Delete(root, recursive: true);
}

Console.WriteLine("Guild UpdateRanks parity checks passed.");

static GuildRank Rank(int number, string title, params string[] members)
{
    var rank = new GuildRank(number, title);
    foreach (var name in members.SelectMany(value => value.Split(' ', StringSplitOptions.RemoveEmptyEntries)))
        rank.Members.Add(new GuildMember(name));
    return rank;
}

sealed class Runtime(string root) : IGuildRuntime
{
    public bool NewGuildSystem { get; set; }
    public string? OnlineCharacter { get; set; }
    public string GuildDirectory => root;
    public string GuildListFile => Path.Combine(root, "GuildList.txt");
    public int ServerIndex => 0;
    public int DefaultMemberLimit => 30;
    public int RankNameLengthLimit => 30;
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
    public uint TickCount => 1_000;
    public Encoding LegacyEncoding => Encoding.UTF8;
    public bool IsNewGuildSystemEnabled => NewGuildSystem;
    public bool ShowGuildMessagePrefix => false;
    public string GuildMessagePrefix => string.Empty;
    public bool RecordGuildMessages => false;
    public bool IsGuildNameAllowed(string guildName) => true;
    public IGuildPlayer? FindPlayer(string characterName) => characterName == OnlineCharacter ? new Player(characterName) : null;
    public bool IsRankNameFiltered(string rankName) => false;
    public void SaveGuildList(IReadOnlyList<string> guildNames) { }
    public void SaveGuildConfiguration(string guildName, GuildConfiguration configuration) { }
    public GuildConfiguration LoadGuildConfiguration(string guildName, GuildConfiguration defaults) => defaults;
    public void SendGuildScript(string label, Guild guild) { }
    public void Log(string message) { }
}

sealed class Player(string name) : IGuildPlayer
{
    public string CharacterName { get; } = name;
    public Guild? CurrentGuild => null;
    public bool IsOffline => false;
    public bool BanGuildChat => true;
    public void SetGuildAdvertiseTick(uint tick) { }
    public void SendGuildMessage(string message) { }
    public void RefreshGuildRank(int rankNumber, string rankName) { }
    public void RefreshVisibleName() { }
    public void SendGuildNameChanged() { }
    public void AttachGuild(Guild guild) { }
    public void ClearGuildMembership() { }
    public void RunGuildScript(string label) { }
}
