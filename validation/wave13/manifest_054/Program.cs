using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var repo = FindRepoRoot(AppContext.BaseDirectory);
var assignmentPath = Path.Combine(repo, "GameOfGeeM2", "CSharpPort", "validation", "wave11", "audit-assignments.json");
using (var assignments = JsonDocument.Parse(File.ReadAllText(assignmentPath)))
{
    var task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "054");
    var sources = task.GetProperty("files").EnumerateArray()
        .Select(item => item.GetProperty("source").GetString()).ToArray();
    Check(sources.SequenceEqual(["M2Engine\\GroupItems.pas", "M2Engine\\Guild.pas", "M2Engine\\HandleCommands.pas",
        "M2Engine\\HandleNpcCmds.pas", "M2Engine\\HTTPService.pas"]), "manifest task 054 source list");
    foreach (var item in task.GetProperty("files").EnumerateArray())
        foreach (var candidate in item.GetProperty("stagedCandidates").EnumerateArray())
            Check(File.Exists(Path.Combine(repo, "GameOfGeeM2", candidate.GetString()!.Replace('\\', Path.DirectorySeparatorChar))),
                "assigned candidate exists: " + candidate.GetString());
}

CheckDelphiSourceContracts();
CheckGroupItems();
CheckGuild();
CheckCommandParser();
CheckNpcDispatch();
CheckHttpService();
Console.WriteLine("Wave13 manifest task 054 checks passed.");

static void CheckDelphiSourceContracts()
{
    string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
    var group = Read("GroupItems.pas");
    var guild = Read("Guild.pas");
    var commands = Read("HandleCommands.pas");
    var npc = Read("HandleNpcCmds.pas");
    var http = Read("HTTPService.pas");
    var shared = Read("Grobal2.pas");
    Check(shared.Contains("THumanFengHaoItems = array [0 .. 59]", StringComparison.Ordinal), "Delphi FengHao fixed array extent");
    Check(group.Contains("I >= High(THumanFengHaoItems)", StringComparison.Ordinal), "Delphi FengHao final-slot boundary");
    Check(group.Contains("GroupItemSkillPowerList.txt", StringComparison.Ordinal) &&
          group.Contains("IniFile.WriteInteger", StringComparison.Ordinal), "Delphi skill-power INI persistence calls");
    Check(shared.Contains("THumanUseItems = array [0 .. MAX_USE_ITEM_COUNT - 1]", StringComparison.Ordinal) &&
          shared.Contains("MAX_USE_ITEM_COUNT = 30", StringComparison.Ordinal), "Delphi equipment array extent");
    Check(guild.Contains("if m_nRankNo = 99", StringComparison.Ordinal) || guild.Contains("nRankNo := 99", StringComparison.Ordinal),
        "Delphi guild member rank uses rank 99");
    Check(guild.Contains("if n4C > m_nMemberMaxLimit then", StringComparison.Ordinal), "Delphi guild member limit boundary");
    Check(guild.Contains("PlayObject.RefRankInfo(GuildRank.nRankNo, GuildRank.sRankName)", StringComparison.Ordinal),
        "Delphi rank update refreshes online member rank");
    Check(commands.Contains("GetValidStr3(SC, sCmd, [' ', ':', ',', #9])", StringComparison.Ordinal),
        "Delphi user command separator set");
    Check(npc.Contains("if ConditionList.Count <= ConditionList.TrueCount then", StringComparison.Ordinal) &&
          npc.Contains("if nRunWhileCount > Max(g_Config.nLimitScriptGotoCount * 5, 1000)", StringComparison.Ordinal),
        "Delphi NPC condition threshold and bounded while loop");
    Check(http.Contains("GET_PAYMENT = 0", StringComparison.Ordinal) && http.Contains("GET_KICKPLAYER = 3", StringComparison.Ordinal) &&
          http.Contains("AResponseInfo.ContentType := 'application/json'", StringComparison.Ordinal), "Delphi HTTP routes and JSON response");
}

static void CheckGroupItems()
{
    var root = Path.Combine(Path.GetTempPath(), "manifest054-groups-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
        string flags = string.Join('|', Enumerable.Repeat("0", 40));
        string rates = string.Join('|', Enumerable.Range(0, 40));
        string values = string.Join('|', Enumerable.Range(0, 40).Select(i => (i * 2).ToString()));
        string hexRates = "$10|" + string.Join('|', Enumerable.Range(1, 39));
        File.WriteAllText(Path.Combine(root, "GroupItemList.txt"),
            $"1\t2\tSet\tSword|Shield\t{flags}\t{rates}\t{values}\tHint\r\n" +
            $"$10\t2\tHexSet\tRing\t{flags}\t{hexRates}\t{values}\tHintHex\r\n; ignored\r\n", Encoding.UTF8);
        var host = new GroupHost(root);
        var groups = new GroupItems(host);
        groups.LoadFromFile();
        Check(groups.Count == 2 && groups.RecordCount == 2, "group config loads and counts valid records");
        Check(groups[0].ItemNames.SequenceEqual(["Sword", "Shield"]) && groups[0].HintMessage == "Hint", "group names and persisted fields are mapped");
        Check(groups[0].Flags.Length == 40 && groups[0].Rates[39] == 39 && groups[0].Values[39] == 78, "group stat arrays retain Delphi's 40 slots");
        Check(groups[1].Index == 16 && groups[1].Rates[0] == 16, "Delphi $-prefixed hexadecimal index and rate parse as 16");

        host.Items[1] = new GroupStandardItem("Sword", 1);
        host.Items[2] = new GroupStandardItem("Shield", 1);
        var use = new[] { new GroupUserItem { Index = 1 }, new GroupUserItem { Index = 2 } };
        var result = new List<GroupItem>();
        Check(groups.Get(use, [], [], [], 0, result) == 1 && ReferenceEquals(result[0], groups[0]), "equipped set consumes distinct matching items");
        Check(groups.Get([new GroupUserItem { Index = 1 }], [], [], [], 0, []) == 0, "one equipped item cannot satisfy two required names");

        var feng = Enumerable.Range(0, 60).Select(_ => new GroupUserItem()).ToArray();
        feng[59].Index = 1;
        var fengGroup = new GroupItem { Index = 2, RequiredCount = 1 };
        fengGroup.ItemNames.Add("Sword");
        Check(groups.Add(fengGroup) && groups.Count == 3 && groups.RecordCount == 3, "adding a group increments record count");
        Check(groups.Get([], [], [], feng, 59, []) == 0, "Delphi loop exits before FengHao index 59");
        Check(groups.FindIndex(2) && groups.Find(fengGroup) && groups.Delete(fengGroup) && !groups.Delete(fengGroup) && groups.RecordCount == 2,
            "group identity, index, and delete behavior");
        Check(GroupItems.RateValue(0, -4) == -4 && GroupItems.RateValue(50, -4) == 0 &&
              GroupItems.RateValue(50, 1) == 1 && GroupItems.RateValue(50, 3) == 5, "rate calculation preserves no-rate, clamp, and banker-round behavior");
        Check(GroupItems.RateValue2(0, uint.MaxValue) == uint.MaxValue, "unsigned rate passthrough");
    }
    finally { Directory.Delete(root, recursive: true); }
}

static void CheckGuild()
{
    var root = Path.Combine(Path.GetTempPath(), "manifest054-guild-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try
    {
        var runtime = new GuildRuntime(root);
        var chief = new GuildPlayer("Chief");
        var player = new GuildPlayer("MemberOne");
        runtime.Players[chief.CharacterName] = chief;
        runtime.Players[player.CharacterName] = player;
        var guild = new Guild("GuildA", runtime);
        Check(guild.SetGuildInfo("Chief") && guild.Ranks.Single().RankNumber == 1 && guild.Ranks[0].Members[0].Player is null,
            "new guild initializes rank 1 without binding a player");
        Check(guild.AddMember(player) && guild.MemberCount == 2 && player.AttachCount == 0 && player.RankRefreshCount == 0,
            "Delphi AddMember only records the member and saves the guild");
        Check(guild.GetRankName(player, out int rankNo) == "Member" && rankNo == 99 && player.GuildNameChangedCount == 1,
            "online rank lookup associates player and sends guild-name update");
        Check(guild.GuildMasterCount == 1 && guild.GetGuildMasterNames().First == "Chief", "guild master query uses rank one");

        string guildFile = Path.Combine(root, "guild-load.txt");
        File.WriteAllText(guildFile, "Notices\r\n+hello\r\nWars\r\nAllies\r\nMembers\r\n#1 Chief\r\n+Chief\r\n#99 Member\r\n+Alpha\r\n+Alpha\r\n", Encoding.UTF8);
        Check(guild.LoadGuildFile(guildFile), "guild file loads");
        Check(guild.Notices.SequenceEqual(["hello"]) && guild.Ranks.Count == 2 && guild.Ranks[1].Members.Select(m => m.Name).SequenceEqual(["Alpha"]),
            "guild loader reads sections and removes repeated member names");
        Check(guild.IsMember("Chief") && !guild.IsMember("chief"), "guild membership uses Delphi's case-sensitive string equality");

        var other = new Guild("Other", runtime);
        Check(guild.AddAlly(other) && !guild.AddAlly(other) && guild.IsAllyGuild(other), "guild ally identity and duplicate behavior");
        Check(guild.DeleteAlly(other) && !guild.DeleteAlly(other), "deleting absent diplomacy entry returns false");

        var manager = new GuildManager(runtime);
        manager.Guilds.Add(guild);
        Check(!manager.DeleteGuild("guildA", out bool found) && found && manager.Guilds.Contains(guild),
            "guild deletion reports found but preserves a guild with multiple rank records");
    }
    finally { Directory.Delete(root, recursive: true); }
}

static void CheckCommandParser()
{
    var parsed = HandleCommands.ParseCommand("@SendTopChatBoardMsg  hello,wide text:tail\tlast");
    Check(parsed.Name == "SendTopChatBoardMsg" && parsed.Parameters.SequenceEqual(["hello", "wide", "text", "tail", "last", "", ""]),
        "command fields split on spaces, colon, comma and tabs");
    Check(parsed.RawParameters == " hello,wide text:tail\tlast", "command raw parameter tail is retained");
    var leading = HandleCommands.ParseCommand("@  \t:Name  one,, two");
    Check(leading.Name == "Name" && leading.Parameter1 == "one" && leading.Parameter2 == "two", "leading and repeated delimiters are skipped");
    var oversized = HandleCommands.ParseCommand("@" + new string('x', 20479));
    Check(oversized.Name.Length == 20479, "active Delphi GetValidStr3 preserves tokens beyond the commented fixed-buffer helper");
}

static void CheckNpcDispatch()
{
    var host = new NpcHost();
    var runtime = new NpcCommandRuntime(host);
    var npc = new object();
    var user = new object();
    CheckThrows<ArgumentOutOfRangeException>(() => runtime.RegisterCondition(0, _ => true),
        "condition command code zero is rejected");
    CheckThrows<ArgumentOutOfRangeException>(() => runtime.RegisterAction(NpcCommandRuntime.MaxNpcCommandCode, (_, _) => { }),
        "action command code at the exclusive upper bound is rejected");
    var orConditions = new NpcConditionList { Type = NpcConditionListType.Or };
    orConditions.Items.Add(new NpcCommandInfo { CommandCode = 17 });
    Check(!runtime.CheckConditions(npc, user, orConditions) && host.HookCalls == 0,
        "valid but unassigned OR condition preserves Delphi's false accumulator without plugin dispatch");
    orConditions.Items.Clear();
    orConditions.Items.Add(new NpcCommandInfo { CommandCode = 1000 });
    host.HookResult = true;
    Check(runtime.CheckConditions(npc, user, orConditions) && host.HookCalls == 1, "invalid NPC condition code uses plugin hook");

    var minimum = new NpcConditionList { TrueCount = 1 };
    minimum.Items.Add(new NpcCommandInfo { CommandCode = 18 });
    Check(runtime.CheckConditions(npc, user, minimum) && host.HookCalls == 2,
        "AND/minimum-count condition path delegates an unassigned code to plugin");

    runtime.RegisterAction(2, (_, control) => { host.ActionCalls++; control.Break = true; });
    var actions = new[] { new NpcCommandInfo { CommandCode = 2 } };
    bool send = false;
    Check(!runtime.ExecuteActions(npc, "@Test", user, actions, ref send, 10, 11, 20) && host.ActionCalls == 1,
        "action break returns false after one registered handler");

    // Delphi only dispatches an unassigned action to the plugin manager when
    // one is present. With the manager disabled the command is ignored and
    // the action list continues successfully.
    host.HasPluginManager = false;
    host.ActionHookCalls = 0;
    Check(runtime.ExecuteActions(npc, "@NoPlugin", user,
            [new NpcCommandInfo { CommandCode = 999 }], ref send, 10, 11, 20) && host.ActionHookCalls == 0,
        "unassigned action does not invoke a disabled plugin hook");
    host.HasPluginManager = true;
    Check(runtime.ExecuteActions(npc, "@Plugin", user,
            [new NpcCommandInfo { CommandCode = 998 }], ref send, 10, 11, 20) && host.ActionHookCalls == 1,
        "unassigned action invokes the plugin hook when available");

    int whileHeaders = 0;
    int regularBreaks = 0;
    int afterLoop = 0;
    runtime.RegisterAction(10, (_, control) =>
    {
        whileHeaders++;
        if (whileHeaders == 3) control.BreakWhile = true;
    });
    runtime.RegisterAction(20, (_, control) =>
    {
        regularBreaks++;
        control.Break = true;
    });
    runtime.RegisterAction(30, (_, _) => afterLoop++);
    bool whileResult = runtime.ExecuteActions(npc, "@While", user,
            [new NpcCommandInfo { CommandCode = 10 }, new NpcCommandInfo { CommandCode = 20 },
             new NpcCommandInfo { CommandCode = 11 }, new NpcCommandInfo { CommandCode = 30 }],
            ref send, 10, 11, 20);
    Check(whileResult && whileHeaders == 3 && regularBreaks == 2 && afterLoop == 1,
        "WHILE consumes BreakWhile while preserving regular Break and resumes after ENDWHILE");

    int missingTargetBodyCalls = 0;
    int afterMissingTargetCalls = 0;
    runtime.RegisterAction(41, (_, _) => missingTargetBodyCalls++);
    runtime.RegisterAction(42, (_, _) => afterMissingTargetCalls++);
    host.MissingActionTargetCommandCode = 40;
    int resolutionsBeforeMissingTarget = host.ActionTargetResolveCalls;
    int loopDiagnosticsBeforeMissingTarget = host.InfiniteLoopLogCalls;
    bool missingTargetResult = runtime.ExecuteActions(npc, "@MissingWhileTarget", user,
        [new NpcCommandInfo { CommandCode = 40 }, new NpcCommandInfo { CommandCode = 41 },
         new NpcCommandInfo { CommandCode = 11 }, new NpcCommandInfo { CommandCode = 42 }],
        ref send, 40, 11, 20);
    Check(!missingTargetResult && host.ActionTargetResolveCalls == resolutionsBeforeMissingTarget + 1 &&
          host.InfiniteLoopLogCalls == loopDiagnosticsBeforeMissingTarget + 1 &&
          missingTargetBodyCalls == 0 && afterMissingTargetCalls == 0,
        "missing WHILE target fails closed once and never spins or executes body/follow-up actions");
    host.MissingActionTargetCommandCode = null;
}

static void CheckThrows<T>(Action action, string message) where T : Exception
{
    try
    {
        action();
    }
    catch (T)
    {
        return;
    }
    throw new InvalidOperationException("FAILED: " + message);
}

static void CheckHttpService()
{
    var query = HttpServiceRequest.Parse("/api?Type=1&name=Alice+Smith&name=second#fragment");
    Check(query["type"] == "1" && query["name"] == "Alice Smith", "HTTP form parsing is case-insensitive and keeps the first duplicate");
    HttpService.ParseLevelRange("10-20", out int low, out int high);
    Check(low == 20 && high == 20, "HTTP level parser preserves Delphi token/remainder ordering");
    var host = new HttpHost();
    var listener = new HttpListener();
    using (var service = new HttpService(host, listener))
    {
        Check(listener.Address == "0.0.0.0" && listener.Port == 8888, "HTTP adapter starts with Delphi bind defaults");
        var kick = service.HandleRequest(new HttpServiceRequest([new("Type", "3"), new("name", "Alice")]));
        Check(kick.ContentType == "application/json" && JsonDocument.Parse(kick.ContentText).RootElement.GetProperty("result").GetInt32() == 1 &&
              host.Player.Kicked, "kick route response and player action");
        var payment = service.HandleRequest(new HttpServiceRequest([new("Type", "0"), new("Name", "Missing"),
            new("Account", "offline"), new("Price", "12"), new("Currencytype", "2"), new("isTest", "1")]));
        Check(payment == HttpServiceResponse.Empty && host.Payments.Single().Account == "offline" && host.Payments[0].Payment.IsTest,
            "offline payment is queued without a response body");
    }
    Check(listener.Stopped, "HTTP adapter stops on disposal");
}

static string FindRepoRoot(string start)
{
    var directory = new DirectoryInfo(start);
    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "GameOfGeeM2", "CSharpPort", "validation", "wave11", "audit-assignments.json")))
        directory = directory.Parent;
    return directory?.FullName ?? throw new DirectoryNotFoundException("Could not find assignment manifest root.");
}

sealed class GroupHost(string path) : IGroupItemsHost
{
    public Dictionary<int, GroupStandardItem> Items { get; } = new();
    public string EnvironmentDirectory { get; } = path;
    public bool SupportsRenamedItems { get; set; }
    public bool JewelryCalculatesGroupAbilities { get; set; }
    public Encoding TextEncoding => Encoding.UTF8;
    public GroupStandardItem? GetStandardItem(int index) => Items.GetValueOrDefault(index);
    public bool IsValidSkillPowerItem(int skillId) => skillId is not (2 or 4 or 8 or >= 14 and <= 21 or 28 or 29 or 30 or 31 or 32 or 34 or 38 or 41 or 48 or 49 or 50 or 55 or 67 or 68 or >= 70 and <= 80);
    public int ReadSkillPowerPercent(string filePath, string section, string key, int defaultValue) => defaultValue;
    public void WriteSkillPowerPercent(string filePath, string section, string key, int value) { }
}

sealed class GuildRuntime(string root) : IGuildRuntime
{
    public Dictionary<string, GuildPlayer> Players { get; } = new(StringComparer.Ordinal);
    public string GuildDirectory => root;
    public string GuildListFile => Path.Combine(root, "GuildList.txt");
    public int ServerIndex => 0;
    public int DefaultMemberLimit => 3;
    public int RankNameLengthLimit => 30;
    public string ChiefRankName => "Chief";
    public string MemberRankName => "Member";
    public string NoticeHeader => "Notices";
    public string WarHeader => "Wars";
    public string AllyHeader => "Allies";
    public string MemberHeader => "Members";
    public string AttentionHeader => "Attention";
    public string RequestAllHeader => "RequestAll";
    public uint WarDurationMilliseconds => 180_000;
    public uint TickCount => 1000;
    public Encoding LegacyEncoding => Encoding.UTF8;
    public bool IsNewGuildSystemEnabled => true;
    public bool ShowGuildMessagePrefix => false;
    public string GuildMessagePrefix => "";
    public bool RecordGuildMessages => false;
    public string FormatGuildWarMessage(bool alreadyAtWar, string otherGuildName, uint durationMinutes) => otherGuildName;
    public bool IsGuildNameAllowed(string guildName) => true;
    public IGuildPlayer? FindPlayer(string characterName) => Players.GetValueOrDefault(characterName);
    public bool IsRankNameFiltered(string rankName) => false;
    public void SaveGuildList(IReadOnlyList<string> guildNames) => File.WriteAllLines(GuildListFile, guildNames);
    public void SaveGuildConfiguration(string guildName, GuildConfiguration configuration) { }
    public GuildConfiguration LoadGuildConfiguration(string guildName, GuildConfiguration defaults) => defaults;
    public void SendGuildScript(string label, Guild guild) { }
    public void Log(string message) { }
}

sealed class GuildPlayer(string name) : IGuildPlayer
{
    public string CharacterName { get; } = name;
    public Guild? CurrentGuild => null;
    public bool IsOffline => false;
    public bool BanGuildChat => true;
    public uint AdvertiseTick { get; private set; }
    public int AttachCount { get; private set; }
    public int RankRefreshCount { get; private set; }
    public int GuildNameChangedCount { get; private set; }
    public void SendGuildMessage(string message) { }
    public void SetGuildAdvertiseTick(uint tick) => AdvertiseTick = tick;
    public void RefreshGuildRank(int rankNumber, string rankName) => RankRefreshCount++;
    public void RefreshVisibleName() { }
    public void SendGuildNameChanged() => GuildNameChangedCount++;
    public void AttachGuild(Guild guild) => AttachCount++;
    public void ClearGuildMembership() { }
    public void RunGuildScript(string label) { }
}

sealed class NpcHost : INpcCommandHost
{
    public int HookCalls { get; private set; }
    public bool HookResult { get; set; }
    public int ActionCalls { get; set; }
    public int ActionHookCalls { get; set; }
    public int ActionTargetResolveCalls { get; private set; }
    public int InfiniteLoopLogCalls { get; private set; }
    public int? MissingActionTargetCommandCode { get; set; }
    public bool HasPluginManager { get; set; } = true;
    public object? ResolveConditionTarget(object npc, object user, NpcCommandInfo command) => new object();
    public object? ResolveActionTarget(object npc, object user, NpcCommandInfo command)
    {
        ActionTargetResolveCalls++;
        return command.CommandCode == MissingActionTargetCommandCode ? null : new object();
    }
    public bool IsPlayerObject(object candidate) => false;
    public bool ResolveRawVariable(object playObject, string rawText, ref string text, ref int number) => false;
    public void ResolveVariable(object playObject, string expression, ref string text, ref int number) { }
    public bool HookCondition(NpcCommandContext context) { HookCalls++; return HookResult; }
    public void HookAction(NpcCommandContext context, ActionControl control) => ActionHookCalls++;
    public void LogScriptException(string kind, Exception exception, object npc, NpcCommandInfo command, string label = "") { }
    public void LogInfiniteLoop(object npc, NpcCommandInfo command) => InfiniteLoopLogCalls++;
}

sealed class HttpListener : IHttpListenerAdapter
{
    public string Address { get; private set; } = "";
    public int Port { get; private set; }
    public bool Stopped { get; private set; }
    public void Start(string bindAddress, int port, Func<HttpServiceRequest, HttpServiceResponse> handler)
    { Address = bindAddress; Port = port; }
    public void Stop() => Stopped = true;
}

sealed class HttpHost : IHttpServiceHost
{
    public HttpPlayer Player { get; } = new();
    public List<(string Account, PendingPayment Payment)> Payments { get; } = [];
    public void Log(string message) { }
    public IHttpServicePlayer? FindByAccount(string account) => null;
    public IHttpServicePlayer? FindByName(string characterName) => characterName == "Alice" ? Player : null;
    public void WithPlayersReadLock(Action<IReadOnlyList<IHttpServicePlayer?>> action) => action([Player]);
    public void QueuePayment(string account, PendingPayment payment) => Payments.Add((account, payment));
}

sealed class HttpPlayer : IHttpServicePlayer
{
    public string Account => "acct";
    public string CharacterName => "Alice";
    public int Level => 10;
    public int Job => 1;
    public int Gold => 0;
    public int GameGold => 0;
    public int GamePoint => 0;
    public int GameDiamond => 0;
    public int GameGird => 0;
    public int GameGlory => 0;
    public bool IsDummy => false;
    public bool IsOffline => false;
    public bool Kicked { get; private set; }
    public void SetIntegerSlot(int index, int value) { }
    public void GotoLabel(string label, bool immediate) { }
    public void SendPaymentSuccess(int id, int type) { }
    public void RequestKick() => Kicked = true;
}
