using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Runtime bridge for guild services that are owned by the Delphi server.</summary>
/// <remarks>
/// The original Guild.pas reaches into M2Share, UserEngine, global configuration, player
/// objects, NPC scripts and INI files. Those services are supplied here so this model can
/// preserve guild rules without manufacturing replacements for the server runtime.
/// </remarks>
public interface IGuildRuntime
{
    string GuildDirectory { get; }
    string GuildListFile { get; }
    int ServerIndex { get; }
    int DefaultMemberLimit { get; }
    int RankNameLengthLimit { get; }
    string ChiefRankName { get; }
    string MemberRankName { get; }
    string NoticeHeader { get; }
    string WarHeader { get; }
    string AllyHeader { get; }
    string MemberHeader { get; }
    string AttentionHeader { get; }
    string RequestAllHeader { get; }
    string FormatGuildWarMessage(bool alreadyAtWar, string otherGuildName, uint durationMinutes);
    uint WarDurationMilliseconds { get; }
    uint TickCount { get; }
    Encoding LegacyEncoding { get; }
    bool IsNewGuildSystemEnabled { get; }
    bool ShowGuildMessagePrefix { get; }
    string GuildMessagePrefix { get; }
    bool RecordGuildMessages { get; }

    bool IsGuildNameAllowed(string guildName);
    IGuildPlayer? FindPlayer(string characterName);
    bool IsRankNameFiltered(string rankName);
    void SaveGuildList(IReadOnlyList<string> guildNames);
    void SaveGuildConfiguration(string guildName, GuildConfiguration configuration);
    GuildConfiguration LoadGuildConfiguration(string guildName, GuildConfiguration defaults);
    void SendGuildScript(string label, Guild guild);
    void Log(string message);
}

/// <summary>Small managed view of the player operations used by Guild.pas.</summary>
public interface IGuildPlayer
{
    string CharacterName { get; }
    Guild? CurrentGuild { get; }
    bool IsOffline { get; }
    bool BanGuildChat { get; }
    void SetGuildAdvertiseTick(uint tick);
    void SendGuildMessage(string message);
    void RefreshGuildRank(int rankNumber, string rankName);
    void RefreshVisibleName();
    void SendGuildNameChanged();
    void AttachGuild(Guild guild);
    void ClearGuildMembership();
    void RunGuildScript(string label);
}

public sealed class GuildConfiguration
{
    public int BuildPoint { get; set; }
    public int Aurae { get; set; }
    public int Stability { get; set; }
    public int Flourishing { get; set; }
    public int ChiefItemCount { get; set; }
    public int MemberLimit { get; set; }
    public int JoinJob { get; set; } = 7;
    public uint JoinLevel { get; set; }
    public string JoinMessage { get; set; } = "欢迎加入本行会";
    public bool EnabledAlly { get; set; }
}

public sealed class GuildRank
{
    public GuildRank(int rankNumber, string rankName)
    {
        RankNumber = rankNumber;
        RankName = rankName;
    }

    public int RankNumber { get; set; }
    public string RankName { get; set; }
    public List<GuildMember> Members { get; } = new();
}

public sealed class GuildMember(string name, IGuildPlayer? player = null)
{
    public string Name { get; set; } = name;
    public IGuildPlayer? Player { get; set; } = player;
}

public sealed class GuildWar( Guild guild, uint startedAt, uint duration)
{
    public Guild Guild { get; } = guild;
    public uint StartedAt { get; set; } = startedAt;
    public uint Duration { get; set; } = duration;
}

public sealed record GuildJoinRequest(string UserName, byte Sex, byte Job, uint Level, DateTime AddTime);
public sealed class GuildFightScore(string name)
{
    public string Name { get; } = name;
    public ushort Deaths { get; set; }
    public ushort Points { get; set; }
}

/// <summary>Guild roster, diplomacy, persistence format, and join-request state.</summary>
public sealed class Guild
{
    private readonly IGuildRuntime _runtime;
    private readonly List<string> _exemptNames = new();
    private readonly List<GuildJoinRequest> _joinRequests = new();
    private uint _saveTick;
    private bool _changed;

    public Guild(string name, IGuildRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        Name = name ?? throw new ArgumentNullException(nameof(name));
        _runtime = runtime;
        Configuration = runtime.LoadGuildConfiguration(name, new GuildConfiguration
        {
            MemberLimit = runtime.DefaultMemberLimit
        });
        if (Configuration.MemberLimit <= 0)
            Configuration.MemberLimit = runtime.DefaultMemberLimit;
    }

    public string Name { get; }
    public GuildConfiguration Configuration { get; }
    public List<string> Notices { get; } = new();
    public List<GuildRank> Ranks { get; } = new();
    public List<GuildWar> Wars { get; } = new();
    public List<Guild> Allies { get; } = new();
    public List<Guild> AttentionGuilds { get; } = new();
    public List<Guild> RequestAllGuilds { get; } = new();
    public List<GuildFightScore> TeamFightScores { get; } = new();
    public int ContestPoints { get; private set; }
    public bool TeamFightActive { get; private set; }

    public int MemberCount => Ranks.Sum(rank => rank.Members.Count);
    public int OnlineMemberCount => Ranks.Sum(rank => rank.Members.Count(member =>
    {
        var player = _runtime.FindPlayer(member.Name);
        return player is { IsOffline: false };
    }));
    public bool IsFull => MemberCount >= Configuration.MemberLimit;
    public int WantAddMemberCount => _joinRequests.Count;
    public IReadOnlyList<GuildJoinRequest> WantAddMembers => _joinRequests;

    public bool IsMember(string name) => Ranks.Any(rank => rank.Members.Any(member => member.Name == name));
    public bool IsAllyGuild(Guild? other) => other is not null && Allies.Any(g => DelphiSameText(g.Name, other.Name));
    public bool IsWarGuild(Guild? other)
    {
        if (other is null) return false;
        if (Wars.Any(w => DelphiSameText(w.Guild.Name, other.Name))) return true;
        foreach (var theirAlly in other.Allies)
            if (theirAlly.Wars.Any(w => DelphiSameText(w.Guild.Name, Name))) return true;
        foreach (var ourAlly in Allies)
        {
            if (ourAlly.Wars.Any(w => DelphiSameText(w.Guild.Name, other.Name))) return true;
            foreach (var theirAlly in other.Allies)
                if (ourAlly.Wars.Any(w => DelphiSameText(w.Guild.Name, theirAlly.Name))) return true;
        }
        return false;
    }
    public bool IsAttentionGuild(Guild? other) => other is not null && AttentionGuilds.Any(g => ReferenceEquals(g, other));
    public bool IsRequestAllListGuild(Guild? other) => other is not null && RequestAllGuilds.Any(g => DelphiSameText(g.Name, other.Name));

    public bool AddAlly(Guild other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (Allies.Any(g => ReferenceEquals(g, other))) return false;
        Allies.Add(other);
        SaveGuildInfoFile();
        return true;
    }

    public bool DeleteAlly(Guild other) => RemoveDiplomaticEntry(Allies, other);
    public bool AddAttentionGuild(Guild other) => AddDiplomaticEntry(AttentionGuilds, other);
    public bool DeleteAttentionGuild(Guild other) => RemoveDiplomaticEntry(AttentionGuilds, other);
    public bool AddRequestAllGuild(Guild other) => AddDiplomaticEntry(RequestAllGuilds, other);
    public bool DeleteRequestAllGuild(Guild other) => RemoveDiplomaticEntry(RequestAllGuilds, other);

    private bool AddDiplomaticEntry(List<Guild> target, Guild other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (target.Any(g => ReferenceEquals(g, other))) return false;
        target.Add(other);
        SaveGuildInfoFile();
        return true;
    }
    private bool RemoveDiplomaticEntry(List<Guild> target, Guild other)
    {
        var index = target.FindIndex(g => ReferenceEquals(g, other));
        var removed = index >= 0;
        if (removed) target.RemoveAt(index);
        SaveGuildInfoFile();
        return removed;
    }

    public GuildWar? AddWarGuild(Guild? other)
    {
        GuildWar? result = null;
        if (other is not null && !IsAllyGuild(other))
        {
            result = Wars.FirstOrDefault(w => ReferenceEquals(w.Guild, other));
            var wasAlreadyAtWar = result is not null;
            if (result is not null)
            {
                result.StartedAt = _runtime.TickCount;
                result.Duration = _runtime.WarDurationMilliseconds;
            }
            else
            {
                result = new GuildWar(other, _runtime.TickCount, _runtime.WarDurationMilliseconds);
                Wars.Add(result);
            }
            SendGuildMessage(_runtime.FormatGuildWarMessage(wasAlreadyAtWar, other.Name, result.Duration / 60000));
        }
        RefreshMemberNames();
        UpdateGuildFile();
        return result;
    }

    public void StopWarGuild(Guild other)
    {
        SendGuildMessage($"***{other.Name}行会战争结束");
    }

    public bool AddMember(IGuildPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        var rank = Ranks.FirstOrDefault(r => r.RankNumber == 99);
        if (rank is null)
        {
            rank = new GuildRank(99, _runtime.MemberRankName);
            Ranks.Add(rank);
        }
        rank.Members.Add(new GuildMember(player.CharacterName, player));
        UpdateGuildFile();
        return true;
    }

    public bool AddMember(string userName)
    {
        var rank = Ranks.FirstOrDefault(r => r.RankNumber == 99);
        if (rank is null)
        {
            rank = new GuildRank(99, _runtime.MemberRankName);
            Ranks.Add(rank);
        }
        rank.Members.Add(new GuildMember(userName));
        UpdateGuildFile();
        return true;
    }

    public bool SetGuildInfo(string chiefName)
    {
        if (Ranks.Count == 0)
        {
            var chiefRank = new GuildRank(1, _runtime.ChiefRankName);
            chiefRank.Members.Add(new GuildMember(chiefName));
            Ranks.Add(chiefRank);
            SaveGuildInfoFile();
        }
        return true;
    }

    public bool DeleteMember(string name)
    {
        foreach (var rank in Ranks)
        {
            var member = rank.Members.FirstOrDefault(m => m.Name == name);
            if (member is null) continue;
            member.Player?.RunGuildScript("@ExitGuildBefore");
            if (IsExemptedPersonnel(name)) return false; // Match Delphi's one-shot exemption check.
            rank.Members.Remove(member);
            UpdateGuildFile();
            return true;
        }
        return false;
    }

    public bool CancelGuild(string chiefName)
    {
        if (Ranks.Count != 1 || Ranks[0].Members.Count != 1 || Ranks[0].Members[0].Name != chiefName)
            return false;
        BackupGuildFile();
        Ranks.Clear();
        Notices.Clear();
        Wars.Clear();
        Allies.Clear();
        AttentionGuilds.Clear();
        RequestAllGuilds.Clear();
        SaveGuildInfoFile();
        return true;
    }

    public string GetRankName(string userName, out int rankNumber)
    {
        foreach (var rank in Ranks)
            if (rank.Members.Any(m => DelphiSameText(m.Name, userName)))
            {
                rankNumber = rank.RankNumber;
                return rank.RankName;
            }
        rankNumber = 0;
        return string.Empty;
    }

    public string GetRankName(IGuildPlayer player, out int rankNumber)
    {
        foreach (var rank in Ranks)
        {
            var member = rank.Members.FirstOrDefault(m => DelphiSameText(m.Name, player.CharacterName));
            if (member is null) continue;
            member.Player = player;
            rankNumber = rank.RankNumber;
            player.SendGuildNameChanged();
            return rank.RankName;
        }
        rankNumber = 0;
        return string.Empty;
    }

    public string ChiefName => Ranks.FirstOrDefault()?.Members.FirstOrDefault()?.Name ?? string.Empty;
    public int GuildMasterCount => Ranks.LastOrDefault(r => r.RankNumber == 1)?.Members.Count ?? 0;
    public (IGuildPlayer? First, IGuildPlayer? Second) GetGuildMasters()
    {
        var masters = Ranks.FirstOrDefault(r => r.RankNumber == 1 && r.Members.Count > 0)?.Members;
        return masters is null ? (null, null) :
            (masters.ElementAtOrDefault(0)?.Player, masters.ElementAtOrDefault(1)?.Player);
    }
    public (string First, string Second) GetGuildMasterNames()
    {
        var masters = Ranks.FirstOrDefault(r => r.RankNumber == 1 && r.Members.Count > 0)?.Members;
        return masters is null ? (string.Empty, string.Empty) :
            (masters.ElementAtOrDefault(0)?.Name ?? string.Empty, masters.ElementAtOrDefault(1)?.Name ?? string.Empty);
    }

    public bool DetachPlayer(IGuildPlayer player)
    {
        CheckSaveGuildFile();
        foreach (var member in Ranks.SelectMany(r => r.Members))
            if (ReferenceEquals(member.Player, player)) { member.Player = null; return true; }
        return false;
    }

    public void RefreshMemberNames()
    {
        foreach (var player in Ranks.SelectMany(r => r.Members).Select(m => m.Player)
                     .Where(p => p is not null && ReferenceEquals(p.CurrentGuild, this)))
        {
            player!.RefreshVisibleName();
        }
    }

    public void SendGuildMessage(string message)
    {
        var outgoing = _runtime.ShowGuildMessagePrefix ? _runtime.GuildMessagePrefix + message : message;
        var sent = false;
        foreach (var player in Ranks.SelectMany(r => r.Members).Select(m => m.Player))
        {
            if (player is null || !player.BanGuildChat) continue;
            player.SendGuildMessage(outgoing);
            sent = true;
        }
        if (sent && _runtime.RecordGuildMessages && message.Length > 0)
            _runtime.Log($"[行会] {Name}:{message}");
    }

    public void SendGuildMessageEx(string message)
    {
        var outgoing = _runtime.ShowGuildMessagePrefix ? _runtime.GuildMessagePrefix + message : message;
        var sent = false;
        foreach (var player in Ranks.SelectMany(r => r.Members).Select(m => m.Player))
        {
            if (player is null || !player.BanGuildChat) continue;
            player.SetGuildAdvertiseTick(_runtime.TickCount);
            player.SendGuildMessage(outgoing);
            sent = true;
        }
        if (sent && _runtime.RecordGuildMessages && message.Length > 0)
            _runtime.Log($"[行会] {Name}:{message}");
    }

    public void StartTeamFight()
    {
        ContestPoints = 0;
        TeamFightActive = true;
        TeamFightScores.Clear();
    }
    public void EndTeamFight() => TeamFightActive = false;
    public void AddTeamFightMember(string name) => TeamFightScores.Add(new GuildFightScore(name));
    public void TeamFightWhoDead(string name)
    {
        if (!TeamFightActive) return;
        foreach (var score in TeamFightScores.Where(s => s.Name == name)) score.Deaths = unchecked((ushort)(score.Deaths + 1));
    }
    public void TeamFightWhoWinPoint(string name, int points)
    {
        if (!TeamFightActive) return;
        ContestPoints = unchecked(ContestPoints + points);
        foreach (var score in TeamFightScores.Where(s => s.Name == name)) score.Points = unchecked((ushort)(score.Points + points));
    }

    public void AddExemptedPersonnel(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!_exemptNames.Any(existing => DelphiSameText(existing, name)))
            _exemptNames.Add(name);
    }

    public bool IsExemptedPersonnel(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int index = _exemptNames.FindIndex(existing => DelphiSameText(existing, name));
        if (index < 0) return false;
        _exemptNames.RemoveAt(index);
        return true;
    }
    public void UpdateJoinCondition(int job, int level, string message)
    {
        Configuration.JoinJob = Math.Clamp(job, 0, 7);
        Configuration.JoinLevel = (uint)Math.Max(level, 0);
        Configuration.JoinMessage = message;
        UpdateGuildFile();
    }

    public void AddWantAddMember(IGuildPlayer player, byte sex, byte job, uint level)
    {
        var index = FindWantAddMemberIndex(player.CharacterName);
        var request = new GuildJoinRequest(player.CharacterName, sex, job, level, DateTime.Now);
        if (index < 0) _joinRequests.Add(request); else _joinRequests[index] = request;
        UpdateGuildFile();
    }
    public int FindWantAddMemberIndex(string name) => _joinRequests.FindIndex(r => DelphiSameText(r.UserName, name));
    public GuildJoinRequest? FindWantAddMember(string name)
    {
        var index = FindWantAddMemberIndex(name);
        return index < 0 ? null : _joinRequests[index];
    }
    public bool DeleteWantAddMember(string name)
    {
        var index = FindWantAddMemberIndex(name);
        if (index < 0) return false;
        _joinRequests.RemoveAt(index);
        UpdateGuildFile();
        return true;
    }
    public void ClearWantAddMembers() => _joinRequests.Clear();

    public bool LoadGuild()
    {
        var fileName = Path.Combine(_runtime.GuildDirectory, Name + ".txt");
        var loaded = LoadGuildFile(fileName);
        LoadWantAddMembers(Path.Combine(_runtime.GuildDirectory, Name + ".add"));
        return loaded;
    }

    public bool LoadWantAddMembers(string fileName)
    {
        if (!File.Exists(fileName)) return false;
        foreach (var line in File.ReadAllLines(fileName, _runtime.LegacyEncoding))
        {
            if (line.Length == 0) continue;
            var remainder = TakeDelphiField(line, out var userName);
            if (userName.Length == 0) continue;
            remainder = TakeDelphiField(remainder, out var sexText);
            remainder = TakeDelphiField(remainder, out var jobText);
            remainder = TakeDelphiField(remainder, out var levelText);
            TakeDelphiField(remainder, out var dateText);
            var sex = unchecked((byte)ParseDelphiStrToIntDef(sexText, 0));
            var job = unchecked((byte)ParseDelphiStrToIntDef(jobText, 0));
            var level = unchecked((uint)ParseDelphiStrToIntDef(levelText, 0));
            var request = new GuildJoinRequest(userName, sex, job, level, DateTime.MinValue);
            _joinRequests.Add(request);
            if (!DateTime.TryParseExact(dateText, ["yyyy/MM/dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss"],
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                // Delphi adds the record before StrToDateTime; its enclosing try
                // catches the conversion exception and stops processing the file.
                _runtime.Log($"打开文件出错 文件:{fileName}");
                break;
            }
            _joinRequests[^1] = request with { AddTime = parsed };
        }
        return true;
    }

    public bool LoadGuildFile(string fileName)
    {
        if (!File.Exists(fileName)) return false;
        var lines = File.ReadAllLines(fileName, _runtime.LegacyEncoding);
        Ranks.Clear(); Notices.Clear(); Wars.Clear(); Allies.Clear(); AttentionGuilds.Clear(); RequestAllGuilds.Clear();
        var section = 0;
        GuildRank? currentRank = null;
        foreach (var raw in lines)
        {
            if (raw.Length == 0 || raw[0] == ';') continue;
            if (raw[0] != '+')
            {
                if (raw == _runtime.NoticeHeader) section = 1;
                else if (raw == _runtime.WarHeader) section = 2;
                else if (raw == _runtime.AllyHeader) section = 3;
                else if (raw == _runtime.MemberHeader) section = 4;
                else if (raw == _runtime.AttentionHeader) section = 5;
                else if (raw == _runtime.RequestAllHeader) section = 6;
                if (raw[0] == '#')
                {
                    var remainder = TakeDelphiToken(raw[1..], out var numberText, ' ', ',');
                    if (section == 4)
                    {
                        var rankNo = ParseGuildRankNumber(numberText, 0);
                        var rankName = TrimToLength(DelphiTrim(remainder), _runtime.RankNameLengthLimit);
                        if (rankNo > 0 && rankName.Length > 0)
                        {
                            currentRank = new GuildRank(rankNo, rankName);
                            Ranks.Add(currentRank);
                        }
                    }
                }
                continue;
            }
            var value = raw[1..];
            switch (section)
            {
                case 1: Notices.Add(value); break;
                case 2:
                    // Delphi never assigns s20 in the war branch. It usually stays empty, so
                    // Str_ToInt defaults reloaded durations to zero, and every token is looked
                    // up as a guild name (including self) rather than as remaining milliseconds.
                    var warRemainder = value;
                    while (warRemainder.Length != 0)
                    {
                        warRemainder = TakeDelphiToken(warRemainder, out var guildName, ' ', ',');
                        if (guildName.Length == 0) break;
                        var other = _runtimeGuildLookup?.Invoke(guildName);
                        if (other is not null)
                            Wars.Add(new GuildWar(other, _runtime.TickCount, 0));
                    }
                    break;
                case 3: AddLoadedGuild(value, Allies); break;
                case 4:
                    if (currentRank is not null)
                    {
                        var memberRemainder = value;
                        while (memberRemainder.Length != 0)
                        {
                            memberRemainder = TakeDelphiToken(memberRemainder, out var memberName, ' ', ',');
                            if (memberName.Length == 0) break;
                            var player = _runtime.FindPlayer(memberName);
                            currentRank.Members.Add(new GuildMember(memberName,
                                player is not null && ReferenceEquals(player.CurrentGuild, this) ? player : null));
                        }
                    }
                    break;
                case 5: AddLoadedGuild(value, AttentionGuilds); break;
                case 6: AddLoadedGuild(value, RequestAllGuilds); break;
            }
        }
        RemoveDuplicateMembers();
        return true;
    }

    // A manager binds this lookup when a guild file is loaded so diplomacy references resolve by identity.
    internal Func<string, Guild?>? _runtimeGuildLookup { get; set; }

    private void AddLoadedGuild(string name, List<Guild> target)
    {
        var remainder = name;
        while (remainder.Length != 0)
        {
            remainder = TakeDelphiToken(remainder, out var guildName, ' ', ',');
            remainder = TakeDelphiToken(remainder, out _, ' ', ',');
            if (guildName.Length == 0) break;
            var other = _runtimeGuildLookup?.Invoke(guildName);
            if (other is not null) target.Add(other);
        }
    }

    private void RemoveDuplicateMembers()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in Ranks.SelectMany(r => r.Members).ToArray())
            if (!seen.Add(member.Name))
                foreach (var rank in Ranks)
                    if (rank.Members.Remove(member)) break;
    }

    public int UpdateRanks(string rankData)
    {
        var newRanks = ParseRanks(rankData);
        if (RanksEquivalent(Ranks, newRanks)) return -1;
        if (newRanks.Count == 0 || newRanks[0].RankNumber != 1) return -2;
        if (newRanks[0].RankName.Length == 0) return -3;
        if (newRanks.Any(r => _runtime.IsRankNameFiltered(r.RankName))) return -100;
        var firstRank = newRanks[0];
        if (firstRank.Members.Count > 2) return -4;
        if (!_runtime.IsNewGuildSystemEnabled && firstRank.Members.Count <= 2)
        {
            // Delphi initializes the remaining-chief count from the first rank,
            // then decrements once and stops at the first offline member. This
            // only rejects a single-member chief rank whose first member is offline.
            var remainingChiefs = firstRank.Members.Count;
            foreach (var member in firstRank.Members)
            {
                if (_runtime.FindPlayer(member.Name) is not null) continue;
                remainingChiefs--;
                break;
            }
            if (remainingChiefs <= 0) return -5;
        }
        var oldNames = Ranks.SelectMany(r => r.Members).Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        var newNames = newRanks.SelectMany(r => r.Members).Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        if (!oldNames.IsSubsetOf(newNames) || !newNames.IsSubsetOf(oldNames)) return -6;
        var rankNos = new HashSet<int>();
        foreach (var rank in newRanks)
            if (rank.RankNumber <= 0 || rank.RankNumber > 99) return -7;
        foreach (var rank in newRanks)
            if (!rankNos.Add(rank.RankNumber)) return -7;
        if (newRanks.SelectMany(r => r.Members).GroupBy(m => m.Name, StringComparer.Ordinal).Any(g => g.Count() > 1))
            return -7;
        Ranks.Clear();
        Ranks.AddRange(newRanks);
        foreach (var rank in Ranks)
        foreach (var member in rank.Members)
        {
            member.Player = _runtime.FindPlayer(member.Name);
            if (member.Player is not null && !ReferenceEquals(member.Player.CurrentGuild, this)) member.Player = null;
            if (member.Player is { } player)
            {
                player.RefreshGuildRank(rank.RankNumber, rank.RankName);
                player.RefreshVisibleName();
            }
        }
        UpdateGuildFile();
        return 0;
    }

    private List<GuildRank> ParseRanks(string data)
    {
        var ranks = new List<GuildRank>();
        GuildRank? current = null;
        foreach (var line in data.Replace("\r\n", "\n").Split('\n'))
        {
            var value = DelphiTrim(line);
            if (value.Length == 0) continue;
            if (value[0] == '#')
            {
                if (current is not null) ranks.Add(current);
                var header = value[1..];
                var remainder = TakeDelphiToken(header, out var numberText, ' ', '<');
                TakeDelphiToken(remainder, out var rawRankName, '<', '>');
                int rankNumber = ParseGuildRankNumber(numberText, 99);
                // Delphi UpdateRank truncates sRankName first, then assigns Trim(sRankName).
                string rankName = DelphiTrim(TrimToLength(rawRankName, _runtime.RankNameLengthLimit));
                current = new GuildRank(rankNumber, rankName);
            }
            else if (current is not null)
            {
                var memberRemainder = value;
                while (memberRemainder.Length != 0)
                {
                    memberRemainder = TakeDelphiToken(memberRemainder, out var member, ' ', ',');
                    if (member.Length == 0) break;
                    if (ranks.Sum(r => r.Members.Count) + current.Members.Count > Configuration.MemberLimit) break;
                    current.Members.Add(new GuildMember(member));
                }
            }
        }
        if (current is not null) ranks.Add(current);
        return ranks;
    }

    /// <summary>Matches Delphi 10.3 SysUtils SameText/CompareText's ordinal ASCII fold.</summary>
    public static bool DelphiSameText(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
        {
            static char FoldAscii(char value) => value is >= 'a' and <= 'z' ? (char)(value - ('a' - 'A')) : value;
            if (FoldAscii(left[i]) != FoldAscii(right[i])) return false;
        }
        return true;
    }

    private static bool RanksEquivalent(IReadOnlyList<GuildRank> left, IReadOnlyList<GuildRank> right) => RankSignature(left) == RankSignature(right);
    private static string RankSignature(IEnumerable<GuildRank> ranks) => string.Join("\n", ranks.Select(r => $"{r.RankNumber}|{r.RankName}|{string.Join(',', r.Members.Select(m => m.Name))}"));
    private static string TrimToLength(string text, int maximum) => maximum > 0 && text.Length > maximum ? text[..maximum] : text;

    private static int ParseGuildRankNumber(string value, int defaultValue)
    {
        // HUtil32.Str_ToInt only invokes StrToInt64 when the first code unit is a
        // digit or sign, then assigns that Int64 to Delphi LongInt with range checks off.
        if (value.Length == 0 || !(char.IsAsciiDigit(value[0]) || value[0] is '+' or '-'))
            return defaultValue;
        return TryParseDelphiInt64(value, out long parsed) ? unchecked((int)parsed) : defaultValue;
    }

    private static bool TryParseDelphiInt64(string value, out long parsed)
    {
        parsed = 0;
        if (value.Length == 0) return false;
        int index = 0;
        bool negative = false;
        if (value[index] is '+' or '-')
        {
            negative = value[index] == '-';
            index++;
        }
        if (index >= value.Length) return false;

        bool hexPrefix = value[index] == '0' && index + 1 < value.Length && value[index + 1] is 'x' or 'X';
        if (hexPrefix || value[index] is '$' or 'x' or 'X')
        {
            index += hexPrefix ? 2 : 1;
            return TryParseDelphiHex64(value, index, negative, out parsed);
        }

        int digitsStart = index;
        while (index < value.Length && char.IsAsciiDigit(value[index])) index++;
        if (index == digitsStart || !IsDelphiStringTerminator(value, index)) return false;
        if (!ulong.TryParse(value.AsSpan(digitsStart, index - digitsStart), NumberStyles.None,
                CultureInfo.InvariantCulture, out ulong magnitude))
            return false;

        if (negative)
        {
            if (magnitude > 0x8000000000000000UL) return false;
            parsed = magnitude == 0x8000000000000000UL ? long.MinValue : -(long)magnitude;
        }
        else
        {
            if (magnitude > long.MaxValue) return false;
            parsed = (long)magnitude;
        }
        return true;
    }

    private static bool TryParseDelphiHex64(string value, int index, bool negative, out long parsed)
    {
        parsed = 0;
        long result = 0;
        int start = index;
        while (index < value.Length && TryGetHexDigit(value[index], out int digit))
        {
            if (result < 0 || result > (long.MaxValue >> 3)) return false;
            result = unchecked((result << 4) + digit);
            index++;
        }
        if (index == start || !IsDelphiStringTerminator(value, index)) return false;
        parsed = negative ? unchecked(-result) : result;
        return true;
    }

    private static bool TryGetHexDigit(char value, out int digit)
    {
        if (value is >= '0' and <= '9')
        {
            digit = value - '0';
            return true;
        }
        if (value is >= 'A' and <= 'F')
        {
            digit = value - 'A' + 10;
            return true;
        }
        if (value is >= 'a' and <= 'f')
        {
            digit = value - 'a' + 10;
            return true;
        }
        digit = 0;
        return false;
    }

    private static bool IsDelphiStringTerminator(string value, int index) =>
        index == value.Length || value[index] == '\0';

    private static string DelphiTrim(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    // Matches HUtil32.GetValidStr3's array-divider overload used by rank parsing.
    private static string TakeDelphiToken(string input, out string token, char firstDivider, char secondDivider)
    {
        token = input;
        int start = 0;
        bool started = false;
        for (int index = 0; index < input.Length; index++)
        {
            char current = input[index];
            if (current == firstDivider || current == secondDivider)
            {
                if (started)
                {
                    token = input[start..index];
                    return index + 1 < input.Length ? input[(index + 1)..] : string.Empty;
                }
            }
            else if (!started)
            {
                started = true;
                start = index;
            }
        }
        if (start > 0) token = input[start..];
        return string.Empty;
    }

    // Matches HUtil32.GetValidStr3_Ex for the tab-delimited join-request format.
    private static string TakeDelphiField(string input, out string field)
    {
        int start = 0;
        while (start < input.Length && input[start] == '\t') start++;
        if (start == input.Length)
        {
            field = string.Empty;
            return string.Empty;
        }
        int end = input.IndexOf('\t', start);
        if (end < 0)
        {
            field = input[start..];
            return string.Empty;
        }
        field = input[start..end];
        return input[(end + 1)..];
    }

    private static int ParseDelphiStrToIntDef(string? value, int defaultValue)
    {
        ReadOnlySpan<char> text = (value ?? string.Empty).AsSpan();
        int terminator = text.IndexOf('\0');
        if (terminator >= 0) text = text[..terminator];
        while (!text.IsEmpty && text[0] == ' ') text = text[1..];
        if (text.IsEmpty) return defaultValue;

        bool negative = false;
        if (text[0] is '+' or '-')
        {
            negative = text[0] == '-';
            text = text[1..];
            if (text.IsEmpty || text[0] is '+' or '-') return defaultValue;
        }

        bool hexadecimal = false;
        if (text[0] == '$')
        {
            hexadecimal = true;
            text = text[1..];
        }
        else if (text.Length >= 2 && text[0] == '0' && (text[1] is 'x' or 'X'))
        {
            hexadecimal = true;
            text = text[2..];
        }
        else if (text[0] is 'x' or 'X')
        {
            hexadecimal = true;
            text = text[1..];
        }

        if (!hexadecimal)
        {
            string decimalText = (negative ? "-" : string.Empty) + text.ToString();
            return int.TryParse(decimalText, NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out int decimalValue)
                ? decimalValue
                : defaultValue;
        }

        if (text.IsEmpty || !uint.TryParse(text, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out uint raw))
            return defaultValue;

        int signedValue = unchecked((int)raw);
        return negative ? unchecked(-signedValue) : signedValue;
    }

    public void SaveGuildInfoFile()
    {
        if (_runtime.ServerIndex == 0)
        {
            SaveGuildFile(Path.Combine(_runtime.GuildDirectory, Name + ".txt"));
            _runtime.SaveGuildConfiguration(Name, Configuration);
            SaveGuildWantAddMembers(Path.Combine(_runtime.GuildDirectory, Name + ".add"));
        }
        else SaveGuildFile(Path.Combine(_runtime.GuildDirectory, $"{Name}.{_runtime.ServerIndex}"));
    }

    public void SaveGuildFile(string fileName)
    {
        var lines = new List<string> { _runtime.NoticeHeader };
        lines.AddRange(Notices.Select(s => "+" + s));
        lines.Add(" "); lines.Add(_runtime.WarHeader);
        foreach (var war in Wars)
        {
            var elapsed = unchecked(_runtime.TickCount - war.StartedAt);
            var remaining = unchecked((int)(war.Duration - elapsed));
            if (remaining > 0) lines.Add($"+{war.Guild.Name} {remaining}");
        }
        lines.Add(" "); lines.Add(_runtime.AllyHeader); lines.AddRange(Allies.Select(g => "+" + g.Name));
        lines.Add(" "); lines.Add(_runtime.AttentionHeader); lines.AddRange(AttentionGuilds.Select(g => "+" + g.Name));
        lines.Add(" "); lines.Add(_runtime.RequestAllHeader); lines.AddRange(RequestAllGuilds.Select(g => "+" + g.Name));
        lines.Add(" "); lines.Add(_runtime.MemberHeader);
        foreach (var rank in Ranks)
        {
            lines.Add($"#{rank.RankNumber} {rank.RankName}");
            lines.AddRange(rank.Members.Select(m => "+" + m.Name));
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(fileName))!);
            File.WriteAllLines(fileName, lines, _runtime.LegacyEncoding);
        }
        catch (Exception ex) { _runtime.Log("保存行会信息失败！ " + fileName + " " + ex.Message); }
    }

    public void SaveGuildConfig() => _runtime.SaveGuildConfiguration(Name, Configuration);
    public void SaveGuildWantAddMembers(string fileName)
    {
        var lines = _joinRequests.Select(request => string.Join('\t', request.UserName, request.Sex,
            request.Job, request.Level, request.AddTime.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture)));
        try { File.WriteAllLines(fileName, lines, _runtime.LegacyEncoding); }
        catch (Exception ex) { _runtime.Log("打开文件出错 文件:" + fileName + " " + ex.Message); }
    }
    public void UpdateGuildFile() { _changed = true; _saveTick = _runtime.TickCount; SaveGuildInfoFile(); }
    public void CheckSaveGuildFile()
    {
        if (_changed && unchecked(_runtime.TickCount - _saveTick) > 30_000)
        { _changed = false; SaveGuildInfoFile(); }
    }
    public void BackupGuildFile()
    {
        if (_runtime.ServerIndex == 0)
            SaveGuildFile(Path.Combine(_runtime.GuildDirectory, $"{Name}.{_runtime.TickCount}.bak"));
        foreach (var member in Ranks.SelectMany(r => r.Members))
        {
            member.Player?.ClearGuildMembership();
            member.Player?.RefreshGuildRank(0, string.Empty);
            member.Player?.RefreshVisibleName();
        }
        Ranks.Clear(); Notices.Clear(); Wars.Clear(); Allies.Clear(); AttentionGuilds.Clear(); RequestAllGuilds.Clear();
        SaveGuildInfoFile();
    }

    public void SetBuildPoint(int value) { Configuration.BuildPoint = value; _changed = true; }
    public void SetAuraePoint(int value) { Configuration.Aurae = value; _changed = true; }
    public void SetStabilityPoint(int value) { Configuration.Stability = value; _changed = true; }
    public void SetFlourishPoint(int value) { Configuration.Flourishing = value; _changed = true; }
    public void SetChiefItemCount(int value) { Configuration.ChiefItemCount = value; _changed = true; }
    public void SetEnabledAlly(bool value)
    {
        if (Configuration.EnabledAlly == value) return;
        Configuration.EnabledAlly = value;
        UpdateGuildFile();
    }
}

/// <summary>Guild registry and persistence coordinator.</summary>
public sealed class GuildManager
{
    private readonly IGuildRuntime _runtime;
    public GuildManager(IGuildRuntime runtime) => _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    public List<Guild> Guilds { get; } = new();

    public Guild? FindGuild(string name) => Guilds.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.Ordinal));
    public Guild? MemberOfGuild(string characterName) => Guilds.FirstOrDefault(g => g.IsMember(characterName));

    public bool AddGuild(string name, string chief)
    {
        if (!_runtime.IsGuildNameAllowed(name) || FindGuild(name) is not null) return false;
        var guild = new Guild(name, _runtime);
        guild.SetGuildInfo(chief);
        Guilds.Add(guild);
        SaveGuildList();
        _runtime.SendGuildScript("@LoadGuild", guild);
        return true;
    }

    public bool DeleteGuild(string name, out bool found)
    {
        found = false;
        var guild = Guilds.FirstOrDefault(g => Guild.DelphiSameText(g.Name, name));
        if (guild is null) return false;
        found = true;
        if (guild.Ranks.Count > 1) return false;
        guild.BackupGuildFile();
        Guilds.Remove(guild);
        SaveGuildList();
        return true;
    }

    public void ClearGuilds() => Guilds.Clear();
    public void SaveGuildList()
    {
        if (_runtime.ServerIndex == 0)
            _runtime.SaveGuildList(Guilds.Select(g => g.Name).ToArray());
    }

    public void LoadGuildInfo()
    {
        foreach (var name in ReadGuildNames()) Guilds.Add(new Guild(name, _runtime));
        foreach (var guild in Guilds) guild._runtimeGuildLookup = FindGuild;
        var removedAny = false;
        for (var i = Guilds.Count - 1; i >= 0; --i)
            if (!Guilds[i].LoadGuild()) { Guilds.RemoveAt(i); removedAny = true; }
        if (removedAny) SaveGuildList();
    }

    private IReadOnlyList<string> ReadGuildNames()
    {
        if (!File.Exists(_runtime.GuildListFile)) return Array.Empty<string>();
        return File.ReadAllLines(_runtime.GuildListFile, _runtime.LegacyEncoding)
            .Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
    }

    public void SaveGuildVariable()
    {
        foreach (var guild in Guilds.AsEnumerable().Reverse()) _runtime.SendGuildScript("@LoadGuild", guild);
    }

    public void Run()
    {
        foreach (var guild in Guilds)
        {
            bool changed = false;
            // Delphi walks GuildWarList from Count - 1 down to zero, stopping and
            // removing each expired war immediately. Keep that order because the
            // stop messages are observable by every online guild member.
            for (int index = guild.Wars.Count - 1; index >= 0; index--)
            {
                var war = guild.Wars[index];
                if (unchecked(_runtime.TickCount - war.StartedAt) <= war.Duration) continue;
                guild.StopWarGuild(war.Guild);
                guild.Wars.RemoveAt(index);
                changed = true;
            }
            if (changed) { guild.UpdateGuildFile(); guild.RefreshMemberNames(); }
            guild.CheckSaveGuildFile();
        }
    }
}
