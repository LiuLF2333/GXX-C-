using System;
using System.Collections.Generic;
using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// First-pass managed port of the behaviorally separable core of ObjPlayer.pas.
///
/// Coverage in this file: the 128-byte quest-flag bitset, bounded currency and
/// custom-money operations, experience scaling/level progression (including
/// hero sharing and internal cultivation), group membership, whisper policy,
/// and the warrior continuous-hit magic gate. ObjPlayer.pas is a roughly
/// 47,000-line engine class; client packet handlers, inventory/drop rules,
/// guild/auction/storage operations, login lifecycle, map visibility, combat,
/// persistence, and the many NPC/UI callbacks remain to be ported and wired to
/// the host M2Engine. They are deliberately not represented by empty methods.
/// </summary>
public partial class TPlayObject : TSmartObject
{
    public const int QuestFlagByteCount = 128;
    public const uint MaxStoredGold = uint.MaxValue - 1;

    private readonly byte[] _questFlags = new byte[QuestFlagByteCount];
    private readonly Dictionary<string, int> _moneyByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, string> _moneyNamesById = new();
    private readonly HashSet<string> _blockedWhispers = new(StringComparer.OrdinalIgnoreCase);

    public TPlayObject(string characterName, IObjectRuntime objectRuntime, IPlayObjectRuntime runtime) : base(objectRuntime)
    {
        CharacterName = characterName ?? throw new ArgumentNullException(nameof(characterName));
        PlayRuntime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        Experience = new TAbilityExperience();
        InternalExperience = new TAbilityExperience();
    }

    public IPlayObjectRuntime PlayRuntime { get; }
    public string AccountName { get; set; } = string.Empty;
    public bool IsReady { get; set; }
    /// <summary>Delphi ObjDummy/ObjBase script-label recursion guard counter.</summary>
    public int m_nScriptGotoCount { get; set; }
    public bool IsOffline { get; set; }
    public bool IsGhost { get; set; }
    public bool CanHearWhisper { get; set; } = true;
    public string OfflineAutoReply { get; set; } = string.Empty;
    public TPlayObject? WhisperMonitor { get; set; }
    public TPlayObject? GroupOwner { get; set; }
    public IList<TPlayObject> GroupMembers { get; } = new List<TPlayObject>();

    // TSmartObject does not expose a Gold member in the staged hierarchy; keep
    // this declaration unhidden so the portable audit does not report CS0109.
    public uint Gold { get; set; }
    public uint GoldMaximum { get; set; } = MaxStoredGold;
    public uint GameGold { get; private set; }
    public uint GamePoint { get; private set; }
    public uint GameGird { get; private set; }
    public uint GameDiamond { get; private set; }
    public int GameGlory { get; private set; }

    public TAbilityExperience Experience { get; }
    public TAbilityExperience InternalExperience { get; }
    public bool IsTrainingInternal { get; set; }
    public bool ExperienceComesFromHero { get; set; }
    public bool HasExperienceItemBonus { get; set; }
    public double ExperienceItemRate { get; set; } = 1.0;
    public int KillMonsterExperienceMultiple { get; set; } = 1;
    public int KillMonsterExperienceRate { get; set; }
    public int SuiteExperienceMultiple { get; set; }
    public uint RecordedBeadExperience { get; private set; }
    public TPlayObject? ExperienceHero { get; set; }
    public uint LastInternalExperienceAwarded { get; private set; }

    /// <summary>Registers a named custom currency and its initial balance.</summary>
    public void RegisterMoney(int id, string name, int initialValue = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _moneyNamesById[id] = name;
        _moneyByName[name] = Math.Max(initialValue, 0);
    }

    public void SetBlockedWhisper(string name, bool blocked)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (blocked) _blockedWhispers.Add(name);
        else _blockedWhispers.Remove(name);
    }

    /// <summary>Equivalent to GetQuestFlagStatus; flag numbering is one-based.</summary>
    public int GetQuestFlagStatus(int flag)
    {
        if (flag <= 0) return 0;
        int zeroBased = flag - 1;
        int byteIndex = zeroBased / 8;
        if ((uint)byteIndex >= QuestFlagByteCount) return 0;
        int mask = 0x80 >> (zeroBased & 7);
        return (_questFlags[byteIndex] & mask) != 0 ? 1 : 0;
    }

    /// <summary>Equivalent to SetQuestFlagStatus; flag numbering is one-based.</summary>
    public void SetQuestFlagStatus(int flag, int value)
    {
        if (flag <= 0) return;
        int zeroBased = flag - 1;
        int byteIndex = zeroBased / 8;
        if ((uint)byteIndex >= QuestFlagByteCount) return;
        byte mask = (byte)(0x80 >> (zeroBased & 7));
        if (value == 0) _questFlags[byteIndex] = (byte)(_questFlags[byteIndex] & ~mask);
        else _questFlags[byteIndex] |= mask;
    }

    public byte[] CopyQuestFlags() => (byte[])_questFlags.Clone();

    /// <summary>Mirrors the source's capped normal-gold addition.</summary>
    public bool IncGold(uint amount)
    {
        uint old = Gold;
        if (amount == 0) return false;
        uint wrapped = unchecked(Gold + amount);
        uint candidate = Math.Min(wrapped, MaxStoredGold);
        Gold = Math.Min(candidate, GoldMaximum);
        return Gold > old;
    }

    public bool DecGold(uint amount)
    {
        if (Gold < amount) return false;
        Gold -= amount;
        return true;
    }

    public void IncGameGold(uint amount) => GameGold = SaturatingAdd(GameGold, amount);
    public void IncGamePoint(uint amount) => GamePoint = SaturatingAdd(GamePoint, amount);
    public void IncGameGird(uint amount) => GameGird = SaturatingAdd(GameGird, amount);
    public void IncGameDiamond(uint amount) => GameDiamond = SaturatingAdd(GameDiamond, amount);
    public void DecGameGold(uint amount) => GameGold = FloorSubtract(GameGold, amount);
    public void DecGamePoint(uint amount) => GamePoint = FloorSubtract(GamePoint, amount);
    public void DecGameGird(uint amount) => GameGird = FloorSubtract(GameGird, amount);
    public void DecGameDiamond(uint amount) => GameDiamond = FloorSubtract(GameDiamond, amount);

    public void IncGameGlory(int amount)
    {
        long sum = (long)GameGlory + amount;
        GameGlory = (int)Math.Min(sum, int.MaxValue); // source only caps the upper bound
    }

    public void DecGameGlory(int amount) => GameGlory = GameGlory >= amount ? GameGlory - amount : 0;

    public bool CheckMoney(string name, int amount) => TryGetMoney(name, out int balance) && balance >= amount;
    public bool CheckMoney(int id, int amount) => TryGetMoney(id, out int balance) && balance >= amount;
    public int GetMoney(string name) => TryGetMoney(name, out int balance) ? balance : 0;
    public int GetMoney(int id) => TryGetMoney(id, out int balance) ? balance : 0;

    /// <summary>Returns the actual amount removed, matching the Delphi integer result.</summary>
    public int DecMoney(string name, int amount, out int newBalance) => ChangeMoney(name, -amount, out newBalance);
    public int DecMoney(int id, int amount, out int newBalance) => ChangeMoney(id, -amount, out newBalance);
    public void IncMoney(string name, int amount, out int newBalance) => ChangeMoney(name, amount, out newBalance);
    public void IncMoney(int id, int amount, out int newBalance) => ChangeMoney(id, amount, out newBalance);

    public bool IsGroupMember(TPlayObject? target)
    {
        if (target is null || GroupOwner?.GroupMembers is null) return false;
        return GroupOwner.GroupMembers.Contains(target);
    }

    public bool IsBlockWhisper(string name) => _blockedWhispers.Contains(name);

    /// <summary>
    /// Ports the routing and denial rules from Whisper. Text rendering, audit
    /// logging, and player lookup stay with the game runtime adapter.
    /// </summary>
    public void Whisper(string recipientName, string text)
    {
        TPlayObject? recipient = PlayRuntime.FindPlayer(recipientName);
        if (recipient is null)
        {
            PlayRuntime.SendSystemHint(this, recipientName + PlayRuntime.UserNotOnlineMessage);
            return;
        }

        if (!recipient.IsReady)
        {
            PlayRuntime.SendSystemHint(this, recipientName + PlayRuntime.CannotMessageNowMessage);
            return;
        }

        if (!recipient.CanHearWhisper || recipient.IsBlockWhisper(CharacterName))
        {
            PlayRuntime.SendSystemHint(this, recipientName + PlayRuntime.DeniesWhisperMessage);
            return;
        }

        if (PlayRuntime.RecordPrivateMessages && text.Length > 0)
            PlayRuntime.RecordPrivateMessage(CharacterName, recipient.CharacterName, text);

        if (recipient.IsOffline && recipient.OfflineAutoReply.Length > 0)
        {
            PlayRuntime.SendAutoReply(this, recipient, recipient.OfflineAutoReply, Permission >= 10);
            return;
        }

        PlayRuntime.RouteWhisper(this, recipient, text, Permission > 0);
        if (WhisperMonitor is { IsGhost: false } senderMonitor)
            PlayRuntime.RouteWhisperMonitor(senderMonitor, this, recipient, text, Permission > 0);
        if (recipient.WhisperMonitor is { IsGhost: false } recipientMonitor)
            PlayRuntime.RouteWhisperMonitor(recipientMonitor, this, recipient, text, Permission > 0);
    }

    /// <summary>
    /// Applies system, character, suite, map, and item experience rates before
    /// passing the result to GetExp, matching WinExp's order of operations.
    /// </summary>
    public void WinExp(uint amount)
    {
        if (amount == 0) return;
        amount = unchecked((uint)PlayRuntime.SystemKillMonsterExperienceMultiple * amount);
        amount = unchecked((uint)KillMonsterExperienceMultiple * amount);
        if (KillMonsterExperienceRate > 0)
        {
            int rate = SuiteExperienceMultiple > KillMonsterExperienceRate && SuiteExperienceMultiple > 0
                ? SuiteExperienceMultiple : KillMonsterExperienceRate;
            amount = ScaleRounded(amount, rate / 100.0);
        }
        else if (SuiteExperienceMultiple > 0)
        {
            amount = ScaleRounded(amount, SuiteExperienceMultiple / 100.0);
        }
        if (PlayRuntime.MapExperienceRateEnabled) amount = ScaleRounded(amount, PlayRuntime.MapExperienceRate / 100.0);
        if (HasExperienceItemBonus) amount = ScaleRounded(amount, ExperienceItemRate);
        if (!ExperienceComesFromHero && Experience.Level >= PlayRuntime.HighLevel)
            amount = (uint)Math.Max(PlayRuntime.HighLevelExperience, 0);
        GetExp(PlayRuntime.ApplyExperienceRate(amount), adjustHero: true, fromNpc: false, increaseBead: true, fromChange: false);
    }

    /// <summary>Implements the human experience and hero-sharing progression path.</summary>
    public void GetExp(uint amount, bool adjustHero, bool fromNpc, bool increaseBead, bool fromChange)
    {
        uint pending = amount;
        uint originalAmount = amount;
        if (ExperienceHero is { } hero && ExperienceComesFromHero && !PlayRuntime.ShareHeroExperienceSameMap &&
            !PlayRuntime.AreOnSameMap(this, hero))
        {
            hero.GetExp(pending, adjustHero: false, fromNpc, increaseBead, fromChange: false);
            return;
        }

        if (adjustHero && ExperienceHero is { } sharedHero && !sharedHero.RuntimeIsDead() &&
            (PlayRuntime.ShareHeroExperienceSameMap || PlayRuntime.AreOnSameMap(this, sharedHero)))
        {
            if (fromNpc)
            {
                uint share = ScaleRounded(originalAmount, PlayRuntime.HeroNotKillMonsterExperienceRate / 100.0);
                sharedHero.GetExp(share, adjustHero: false, fromNpc: true, increaseBead, fromChange: false);
                pending = PlayRuntime.HumanGetsAllExperience ? originalAmount : originalAmount - Math.Min(originalAmount, share);
            }
            else if (PlayRuntime.HeroGetsAllExperience)
            {
                sharedHero.GetExp(originalAmount, adjustHero: false, fromNpc: false, increaseBead, fromChange: false);
                pending = originalAmount;
            }
            else
            {
                uint share = ScaleRounded(originalAmount, PlayRuntime.HeroKillMonsterExperienceRate / 100.0);
                sharedHero.GetExp(share, adjustHero: false, fromNpc: false, increaseBead, fromChange: false);
                pending = PlayRuntime.HumanGetsAllExperience ? originalAmount : originalAmount - Math.Min(originalAmount, share);
            }
        }

        if (!fromChange && Experience.Level >= PlayRuntime.HighLevel)
        {
            originalAmount = (uint)Math.Max(PlayRuntime.HighLevelExperience, 0);
            pending = Math.Min(pending, (uint)Math.Max(PlayRuntime.HighLevelExperience, 0));
        }

        uint oldLevel = Experience.Level;
        bool leveled = AdvanceLevels(Experience, pending, PlayRuntime.MaximumNormalLevel, PlayRuntime.MaximumLevelUpsPerAward,
            internalCultivation: false);
        LastExperienceAwarded = originalAmount;
        if (increaseBead) PlayRuntime.AddBeadExperience(this, originalAmount, fromNpc);
        PlayRuntime.NotifyExperience(this, originalAmount, internalCultivation: false);
        PlayRuntime.RunExperienceScript(this, "@GetExp");
        if (!fromNpc) PlayRuntime.RunExperienceScript(this, "@KillMonGetExp");
        if (leveled || oldLevel != Experience.Level)
        {
            PlayRuntime.LogLevelChange(this, "等级", oldLevel, Experience.Level);
            PlayRuntime.RecalculateLevelAbilities(this, isInternal: false);
            PlayRuntime.RecalculateAbilities(this);
            PlayRuntime.SendLevelUpEffect(this);
            PlayRuntime.RefreshHealthAndSpell(this);
        }
    }

    public uint LastExperienceAwarded { get; private set; }

    public void IncExp(uint amount)
    {
        uint maxLevel = PlayRuntime.MaximumLevelMode switch
        {
            0 => PlayRuntime.MaximumNormalLevel,
            1 => int.MaxValue,
            _ => uint.MaxValue
        };
        uint oldLevel = Experience.Level;
        AdvanceLevels(Experience, amount, maxLevel, PlayRuntime.MaximumLevelUpsPerAward, internalCultivation: false);
        PlayRuntime.NotifyExperience(this, amount, internalCultivation: false);
        PlayRuntime.RunExperienceScript(this, "@GetExp");
        if (oldLevel != Experience.Level) PlayRuntime.LogLevelChange(this, "等级", oldLevel, Experience.Level);
    }

    public void WinExpNG(uint amount)
    {
        if (amount == 0 || !IsTrainingInternal) return;
        amount = unchecked((uint)PlayRuntime.SystemKillMonsterExperienceMultiple * amount);
        amount = unchecked((uint)KillMonsterExperienceMultiple * amount);
        if (KillMonsterExperienceRate > 0)
        {
            int rate = SuiteExperienceMultiple > KillMonsterExperienceRate && SuiteExperienceMultiple > 0
                ? SuiteExperienceMultiple : KillMonsterExperienceRate;
            amount = ScaleRounded(amount, rate / 100.0);
        }
        else if (SuiteExperienceMultiple > 0) amount = ScaleRounded(amount, SuiteExperienceMultiple / 100.0);
        if (PlayRuntime.MapExperienceRateEnabled) amount = ScaleRounded(amount, PlayRuntime.MapExperienceRate / 100.0);
        if (HasExperienceItemBonus) amount = ScaleRounded(amount, ExperienceItemRate);
        // The source applies Abs(Round(...)) for this rate specifically: a
        // negative configured internal-experience multiplier still awards the
        // corresponding positive amount. Keep this separate from the other
        // percentage stages, whose negative rates collapse to zero.
        amount = ScaleRounded(amount, Math.Abs(PlayRuntime.InternalKillMonsterExperienceRate / 100.0));
        if (!ExperienceComesFromHero && InternalExperience.Level >= PlayRuntime.MaximumInternalLevel)
            amount = (uint)Math.Max(PlayRuntime.HighLevelExperience, 0);
        GetExpNG(PlayRuntime.ApplyExperienceRate(amount));
    }

    public void GetExpNG(uint amount)
    {
        if (!IsTrainingInternal || amount == 0) return;

        uint progress = amount;
        if (InternalExperience.Level >= PlayRuntime.MaximumInternalLevel)
        {
            uint highLevelAward = (uint)Math.Max(PlayRuntime.HighLevelExperience, 0);
            amount = highLevelAward;
            progress = Math.Max(progress, highLevelAward);
        }

        if (InternalExperience.Level >= unchecked((uint)PlayRuntime.InternalLevelLimit)) return;

        AdvanceInternalLevels(progress, amount);
    }

    public void IncExpNG(uint amount)
    {
        if (!IsTrainingInternal) return;
        AdvanceInternalLevels(amount, amount);
    }

    private void AdvanceInternalLevels(uint progress, uint reportedAmount)
    {
        uint oldLevel = InternalExperience.Level;
        int iterations = 0;
        while (true)
        {
            iterations = unchecked(iterations + 1);
            uint needed = unchecked(InternalExperience.MaximumExperience - InternalExperience.Experience);
            if (progress >= needed && InternalExperience.MaximumExperience > InternalExperience.Experience)
            {
                if (InternalExperience.Level < PlayRuntime.MaximumInternalLevel)
                {
                    InternalExperience.Level = unchecked(InternalExperience.Level + 1);
                    progress = unchecked(progress - needed);
                    InternalExperience.Experience = 0;
                    InternalExperience.MaximumExperience = PlayRuntime.GetRequiredExperience(
                        this, InternalExperience.Level, internalCultivation: true);
                    PlayRuntime.RecalculateLevelAbilities(this, isInternal: true);

                    if (progress > 0)
                    {
                        if (iterations < PlayRuntime.MaximumLevelUpsPerAward) continue;
                        InternalExperience.Experience = unchecked(InternalExperience.Experience + progress);
                    }
                }
            }
            else if (InternalExperience.MaximumExperience > InternalExperience.Experience)
            {
                InternalExperience.Experience = unchecked(InternalExperience.Experience + progress);
            }
            else
            {
                // The source recovery branch intentionally has no maximum-level guard and
                // does not consume the incoming amount before retrying.
                InternalExperience.Level = unchecked(InternalExperience.Level + 1);
                InternalExperience.Experience = unchecked(
                    InternalExperience.Experience - InternalExperience.MaximumExperience);
                InternalExperience.MaximumExperience = PlayRuntime.GetRequiredExperience(
                    this, InternalExperience.Level, internalCultivation: true);
                PlayRuntime.RecalculateLevelAbilities(this, isInternal: true);
                if (iterations < PlayRuntime.MaximumLevelUpsPerAward) continue;
            }
            break;
        }

        LastInternalExperienceAwarded = reportedAmount;
        PlayRuntime.NotifyExperience(this, reportedAmount, internalCultivation: true);
        if (oldLevel != InternalExperience.Level)
            PlayRuntime.LogLevelChange(this, "内功等级", oldLevel, InternalExperience.Level);
    }

    private bool AdvanceLevels(TAbilityExperience ability, uint amount, uint maximumLevel, int maximumLevelUps,
        bool internalCultivation)
    {
        uint remaining = amount;
        int levelUps = 0;
        bool leveled = false;
        int limit = Math.Max(maximumLevelUps, 1);
        while (true)
        {
            levelUps++;
            uint needed = unchecked(ability.MaximumExperience - ability.Experience);
            if (remaining >= needed && ability.MaximumExperience > ability.Experience)
            {
                if (ability.Level < maximumLevel)
                {
                    ability.Level++;
                    remaining -= needed;
                    ability.Experience = 0;
                    ability.MaximumExperience = PlayRuntime.GetRequiredExperience(this, ability.Level, internalCultivation);
                    leveled = true;
                    if (!internalCultivation) PlayRuntime.AddBodyLuck(this, needed * 0.002);
                    PlayRuntime.RestoreLevelVitals(this, internalCultivation);
                    if (remaining > 0 && levelUps < limit) continue;
                    ability.Experience = SaturatingAdd(ability.Experience, remaining);
                }
                break;
            }

            if (ability.MaximumExperience > ability.Experience)
            {
                ability.Experience = SaturatingAdd(ability.Experience, remaining);
                if (!internalCultivation) PlayRuntime.AddBodyLuck(this, remaining * 0.002);
                break;
            }

            // Source has a recovery branch for already-full/overfull progress.
            ability.Level = SaturatingAdd(ability.Level, 1);
            ability.Experience = unchecked(ability.Experience - ability.MaximumExperience);
            ability.MaximumExperience = PlayRuntime.GetRequiredExperience(this, ability.Level, internalCultivation);
            leveled = true;
            PlayRuntime.RestoreLevelVitals(this, internalCultivation);
            if (levelUps < limit) continue;
            if (remaining > 0) ability.Experience = SaturatingAdd(ability.Experience, remaining);
            break;
        }
        return leveled;
    }

    private bool TryGetMoney(string name, out int balance)
    {
        if (_moneyByName.TryGetValue(name, out balance)) return true;
        PlayRuntime.ReportMissingMoney(this, name);
        return false;
    }

    private bool TryGetMoney(int id, out int balance)
    {
        if (_moneyNamesById.TryGetValue(id, out string? name) && _moneyByName.TryGetValue(name, out balance)) return true;
        PlayRuntime.ReportMissingMoney(this, id.ToString(CultureInfo.InvariantCulture));
        balance = 0;
        return false;
    }

    private int ChangeMoney(string name, int delta, out int newBalance)
    {
        newBalance = 0;
        if (!TryGetMoney(name, out int oldBalance)) return 0;
        newBalance = Math.Max(0, unchecked(oldBalance + delta));
        _moneyByName[name] = newBalance;
        if (newBalance != oldBalance) PlayRuntime.SendMoneyChanged(this, name, newBalance);
        return oldBalance - newBalance;
    }

    private int ChangeMoney(int id, int delta, out int newBalance)
    {
        newBalance = 0;
        if (!TryGetMoney(id, out int oldBalance) || !_moneyNamesById.TryGetValue(id, out string? name)) return 0;
        newBalance = Math.Max(0, unchecked(oldBalance + delta));
        _moneyByName[name] = newBalance;
        if (newBalance != oldBalance) PlayRuntime.SendMoneyChanged(this, name, newBalance);
        return oldBalance - newBalance;
    }

    private static uint SaturatingAdd(uint left, uint right)
    {
        ulong sum = (ulong)left + right;
        return sum > uint.MaxValue ? uint.MaxValue : (uint)sum;
    }

    private static uint FloorSubtract(uint left, uint right) => left >= right ? left - right : 0;

    private static uint ScaleRounded(uint amount, double multiplier)
    {
        if (double.IsNaN(multiplier) || multiplier <= 0) return 0;
        double result = Math.Round(amount * multiplier, MidpointRounding.ToEven);
        if (result >= uint.MaxValue) return uint.MaxValue;
        return (uint)result;
    }
}

public sealed class TAbilityExperience
{
    public uint Level { get; set; }
    public uint Experience { get; set; }
    public uint MaximumExperience { get; set; }
}

/// <summary>Engine-owned behaviors required to preserve ObjPlayer's side effects.</summary>
public interface IPlayObjectRuntime
{
    int SystemKillMonsterExperienceMultiple { get; }
    int HighLevel { get; }
    int HighLevelExperience { get; }
    uint MaximumNormalLevel { get; }
    uint MaximumInternalLevel { get; }
    int InternalLevelLimit { get; }
    int MaximumLevelMode { get; }
    int MaximumLevelUpsPerAward { get; }
    bool ShareHeroExperienceSameMap { get; }
    bool HeroGetsAllExperience { get; }
    bool HumanGetsAllExperience { get; }
    int HeroNotKillMonsterExperienceRate { get; }
    int HeroKillMonsterExperienceRate { get; }
    bool MapExperienceRateEnabled { get; }
    int MapExperienceRate { get; }
    int InternalKillMonsterExperienceRate { get; }
    bool RecordPrivateMessages { get; }
    string UserNotOnlineMessage { get; }
    string CannotMessageNowMessage { get; }
    string DeniesWhisperMessage { get; }

    uint ApplyExperienceRate(uint amount);
    uint GetRequiredExperience(TPlayObject player, uint nextLevel, bool internalCultivation);
    TPlayObject? FindPlayer(string name);
    bool AreOnSameMap(TPlayObject left, TPlayObject right);
    bool IsDead(TPlayObject player);
    void RestoreLevelVitals(TPlayObject player, bool internalCultivation);
    void AddBodyLuck(TPlayObject player, double amount);
    void AddBeadExperience(TPlayObject player, uint amount, bool fromNpc);
    void NotifyExperience(TPlayObject player, uint amount, bool internalCultivation);
    void RunExperienceScript(TPlayObject player, string label);
    void LogLevelChange(TPlayObject player, string category, uint oldLevel, uint newLevel);
    void RecalculateLevelAbilities(TPlayObject player, bool isInternal);
    void RecalculateAbilities(TPlayObject player);
    void SendLevelUpEffect(TPlayObject player);
    void RefreshHealthAndSpell(TPlayObject player);
    void ReportMissingMoney(TPlayObject player, string idOrName);
    void SendMoneyChanged(TPlayObject player, string currencyName, int newBalance);
    void SendSystemHint(TPlayObject player, string message);
    void RecordPrivateMessage(string from, string to, string text);
    void SendAutoReply(TPlayObject sender, TPlayObject recipient, string reply, bool showRecipientLevel);
    void RouteWhisper(TPlayObject sender, TPlayObject recipient, string text, bool privileged);
    void RouteWhisperMonitor(TPlayObject monitor, TPlayObject sender, TPlayObject recipient, string text, bool privileged);
}

internal static class TPlayObjectExtensions
{
    public static bool RuntimeIsDead(this TPlayObject player) => player.PlayRuntime.IsDead(player);
}

/// <summary>Ports TWarrContinueHitManager's configured-magic interval rule.</summary>
public sealed class TWarrContinueHitManager
{
    private readonly Func<bool> _isDisabled;
    private readonly Func<int> _minimumIntervalMilliseconds;
    private readonly Func<IEnumerable<ushort>> _configuredMagicIds;
    private readonly Func<uint> _tickCount;
    private ushort _lastMagicId;
    private uint _lastUseTick;

    public TWarrContinueHitManager(Func<bool> isDisabled, Func<int> minimumIntervalMilliseconds,
        Func<IEnumerable<ushort>> configuredMagicIds, Func<uint>? tickCount = null)
    {
        _isDisabled = isDisabled ?? throw new ArgumentNullException(nameof(isDisabled));
        _minimumIntervalMilliseconds = minimumIntervalMilliseconds ?? throw new ArgumentNullException(nameof(minimumIntervalMilliseconds));
        _configuredMagicIds = configuredMagicIds ?? throw new ArgumentNullException(nameof(configuredMagicIds));
        _tickCount = tickCount ?? (Func<uint>)(() => unchecked((uint)System.Environment.TickCount));
    }

    public bool CanOpenMagic(ushort magicId, ref string magicName) => true;

    public bool CanUseMagic(ushort magicId)
    {
        if (!_isDisabled() || _lastMagicId == 0 || _lastMagicId == magicId) return true;
        if (!_configuredMagicIds().Contains(magicId)) return true;
        uint elapsed = unchecked(_tickCount() - _lastUseTick);
        return elapsed >= (uint)Math.Max(_minimumIntervalMilliseconds(), 0);
    }

    public void UseMagic(ushort magicId)
    {
        if (_configuredMagicIds().Contains(magicId))
        {
            _lastMagicId = magicId;
            _lastUseTick = _tickCount();
        }
    }
}
