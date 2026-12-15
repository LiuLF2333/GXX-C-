using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Guild.pas"));
var sendExStart = source.IndexOf("procedure TGuild.SendGuildMsgEx", StringComparison.Ordinal);
var sendExEnd = source.IndexOf("function TGuild.SetGuildInfo", sendExStart, StringComparison.Ordinal);
Check(sendExStart >= 0 && sendExEnd > sendExStart &&
      source.AsSpan(sendExStart, sendExEnd - sendExStart).IndexOf("m_dwSayAdvertiseTick := MyGetTickCount", StringComparison.Ordinal) >= 0,
    "Delphi extended guild advertisement sets each recipient's advertisement tick before sending");
var managerRunStart = source.IndexOf("procedure TGuildManager.Run", StringComparison.Ordinal);
var managerRunEnd = source.IndexOf("{ TGuild }", managerRunStart, StringComparison.Ordinal);
Check(managerRunStart >= 0 && managerRunEnd > managerRunStart &&
      source.AsSpan(managerRunStart, managerRunEnd - managerRunStart).IndexOf("for II := Guild.GuildWarList.Count - 1 downto 0", StringComparison.Ordinal) >= 0,
    "Delphi expires and announces wars in reverse list order");
var addWarStart = source.IndexOf("function TGuild.AddWarGuild(Guild: TGuild)", StringComparison.Ordinal);
var addWarEnd = source.IndexOf("function TGuild.AddAttentionGuild", addWarStart, StringComparison.Ordinal);
Check(addWarStart >= 0 && addWarEnd > addWarStart &&
      source.AsSpan(addWarStart, addWarEnd - addWarStart).IndexOf("if Guild <> nil then", StringComparison.Ordinal) >= 0 &&
      source.AsSpan(addWarStart, addWarEnd - addWarStart).IndexOf("if not IsAllyGuild(Guild) then", StringComparison.Ordinal) >= 0 &&
      source.AsSpan(addWarStart, addWarEnd - addWarStart).IndexOf("RefMemberName();", StringComparison.Ordinal) >= 0 &&
      source.AsSpan(addWarStart, addWarEnd - addWarStart).IndexOf("UpdateGuildFile();", StringComparison.Ordinal) >= 0,
    "Delphi AddWarGuild refreshes and saves after null/ally guards");

var root = Path.Combine(Path.GetTempPath(), "guild-war-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var runtime = new Runtime(root);
    var guild = new Guild("GuildA", runtime);
    var member = new Player("Member");
    Check(guild.AddMember(member), "test member is recorded");
    member.CurrentGuildValue = guild;

    guild.SendGuildMessageEx("advertisement");
    Check(member.AdvertiseTick == runtime.TickCount && member.GuildMessageCount == 1,
        "extended guild messages update advertisement tick before delivery");
    Check(!Guild.DelphiSameText("I", "ı") && !Guild.DelphiSameText("É", "é") && Guild.DelphiSameText("Guild", "gUiLd"),
        "guild case folding matches Delphi ordinal ASCII-only SameText");

    int saveCount = runtime.ConfigurationSaveCount;
    int refreshCount = member.VisibleNameRefreshCount;
    int deliveredBefore = member.GuildMessageCount;
    Check(guild.AddWarGuild(null) is null && guild.Wars.Count == 0 &&
          runtime.ConfigurationSaveCount == saveCount + 1 && member.VisibleNameRefreshCount == refreshCount + 1 && member.GuildMessageCount == deliveredBefore,
        "null AddWarGuild skips war/message but still refreshes members and saves");

    var ally = new Guild("Ally", runtime);
    Check(guild.AddAlly(ally), "ally fixture is recorded");
    saveCount = runtime.ConfigurationSaveCount;
    refreshCount = member.VisibleNameRefreshCount;
    deliveredBefore = member.GuildMessageCount;
    Check(guild.AddWarGuild(ally) is null && guild.Wars.Count == 0 &&
          runtime.ConfigurationSaveCount == saveCount + 1 && member.VisibleNameRefreshCount == refreshCount + 1 && member.GuildMessageCount == deliveredBefore,
        "ally AddWarGuild skips war/message but still refreshes members and saves");

    var enemy = new Guild("Enemy", runtime);
    deliveredBefore = member.GuildMessageCount;
    var war = guild.AddWarGuild(enemy);
    Check(war is not null && guild.Wars.Count == 1 && member.GuildMessageCount == deliveredBefore + 1 && member.VisibleNameRefreshCount == refreshCount + 2,
        "non-ally war is created, announced, refreshed, and persisted");

    var orderRuntime = new Runtime(Path.Combine(root, "order")) { CurrentTick = 201 };
    Directory.CreateDirectory(orderRuntime.GuildDirectory);
    var orderManager = new GuildManager(orderRuntime);
    var orderGuild = new Guild("Order", orderRuntime);
    var orderMember = new Player("OrderMember") { CurrentGuildValue = orderGuild };
    orderGuild.AddMember(orderMember);
    orderGuild.Wars.Add(new GuildWar(new Guild("First", orderRuntime), 100, 100));
    orderGuild.Wars.Add(new GuildWar(new Guild("Second", orderRuntime), 100, 100));
    orderGuild.Wars.Add(new GuildWar(new Guild("Third", orderRuntime), 100, 100));
    orderManager.Guilds.Add(orderGuild);
    var orderSaveCount = orderRuntime.ConfigurationSaveCount;
    orderManager.Run();
    Check(orderMember.Messages.SequenceEqual(["***Third行会战争结束", "***Second行会战争结束", "***First行会战争结束"]),
        "multiple expired wars announce in Delphi reverse-list order");
    Check(orderGuild.Wars.Count == 0 && orderRuntime.ConfigurationSaveCount == orderSaveCount + 1 &&
          orderMember.VisibleNameRefreshCount == 1,
        "expired war batch is removed, persisted once, and refreshes member names once");
}
finally
{
    Directory.Delete(root, recursive: true);
}

Console.WriteLine("Guild AddWarGuild parity checks passed.");

sealed class Runtime(string root) : IGuildRuntime
{
    public int ConfigurationSaveCount { get; private set; }
    public uint CurrentTick { get; set; } = 1_000;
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
    public uint TickCount => CurrentTick;
    public Encoding LegacyEncoding => Encoding.UTF8;
    public bool IsNewGuildSystemEnabled => true;
    public bool ShowGuildMessagePrefix => false;
    public string GuildMessagePrefix => string.Empty;
    public bool RecordGuildMessages => false;
    public bool IsGuildNameAllowed(string guildName) => true;
    public IGuildPlayer? FindPlayer(string characterName) => null;
    public bool IsRankNameFiltered(string rankName) => false;
    public void SaveGuildList(IReadOnlyList<string> guildNames) { }
    public void SaveGuildConfiguration(string guildName, GuildConfiguration configuration) => ConfigurationSaveCount++;
    public GuildConfiguration LoadGuildConfiguration(string guildName, GuildConfiguration defaults) => defaults;
    public void SendGuildScript(string label, Guild guild) { }
    public void Log(string message) { }
}

sealed class Player(string name) : IGuildPlayer
{
    public string CharacterName { get; } = name;
    public Guild? CurrentGuild => CurrentGuildValue;
    public Guild? CurrentGuildValue { get; set; }
    public bool IsOffline => false;
    public bool BanGuildChat => true;
    public int VisibleNameRefreshCount { get; private set; }
    public int GuildMessageCount { get; private set; }
    public List<string> Messages { get; } = [];
    public uint AdvertiseTick { get; private set; }
    public void SendGuildMessage(string message) { GuildMessageCount++; Messages.Add(message); }
    public void SetGuildAdvertiseTick(uint tick) => AdvertiseTick = tick;
    public void RefreshGuildRank(int rankNumber, string rankName) { }
    public void RefreshVisibleName() => VisibleNameRefreshCount++;
    public void SendGuildNameChanged() { }
    public void AttachGuild(Guild guild) { }
    public void ClearGuildMembership() { }
    public void RunGuildScript(string label) { }
}
