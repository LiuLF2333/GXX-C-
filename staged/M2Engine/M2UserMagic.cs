using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed magic-category values from <c>Common/Grobal2.pas:TMagicAttr</c>.
/// <c>M2Server.cfg</c> uses <c>-$Z1</c>, so the stored Delphi enum width is one byte.
/// </summary>
public enum M2MagicAttribute : byte
{
    Human = 0,
    Hero = 1,
    Continuous = 2,
    Defense = 3,
    Attack = 4
}

/// <summary>
/// Managed projection of <c>M2Definition.pas:TMagic</c>. Strings are managed
/// values rather than ANSI ShortStrings; wire/native layouts use a separate codec.
/// </summary>
public sealed class TMagic
{
    public const int TrainLevelCount = 16;
    public const int TrainLevelHigh = TrainLevelCount - 1;

    public M2MagicAttribute MagicAttr { get; set; }
    public ushort wMagicId { get; set; }
    public string sMagicName { get; set; } = string.Empty;
    public byte btEffectType { get; set; }
    public byte btEffect { get; set; }
    public ushort wSpell { get; set; }
    public ushort wPower { get; set; }
    public byte[] TrainLevel { get; } = new byte[TrainLevelCount];
    public int[] MaxTrain { get; } = new int[TrainLevelCount];
    public byte btTrainLv { get; set; }
    public byte btJob { get; set; }
    public ushort wMagicIdx { get; set; }
    public uint dwMagicDelayTime { get; set; }
    public ushort wDefSpell { get; set; }
    public ushort wDefPower { get; set; }
    public ushort wMaxPower { get; set; }
    public ushort wDefMaxPower { get; set; }
    public string sDescr { get; set; } = string.Empty;
    public int CanUpgrade { get; set; }
    public int MaxUpgradeLevel { get; set; }
}

/// <summary>
/// Managed reference projection of the pointer-backed
/// <c>M2Definition.pas:TUserMagic</c> record.  It deliberately is not marked
/// sequential/packed: Delphi stores a pointer to this record, while C# ports
/// pass the managed object by reference and use separate ABI structures when
/// crossing a native boundary.
/// </summary>
public sealed class TUserMagic
{
    public TMagic? MagicInfo { get; set; }
    public M2MagicAttribute MagicAttr { get; set; }
    public ushort wMagIdx { get; set; }
    public byte btLevel { get; set; }
    public byte btNewLevel { get; set; }
    public byte btKey { get; set; }
    public int nTranPoint { get; set; }
    public bool boUsesItemAdd { get; set; }

    /// <summary>
    /// Mirrors Delphi's whole-record assignment: <c>MagicInfo</c> remains a
    /// pointer/reference copy and every persisted scalar, including
    /// <c>boUsesItemAdd</c>, is copied verbatim.
    /// </summary>
    public TUserMagic Clone() => new()
    {
        MagicInfo = MagicInfo,
        MagicAttr = MagicAttr,
        wMagIdx = wMagIdx,
        btLevel = btLevel,
        btNewLevel = btNewLevel,
        btKey = btKey,
        nTranPoint = nTranPoint,
        boUsesItemAdd = boUsesItemAdd
    };
}

/// <summary>Source-backed part of TDummyObject.Initialize's magic sanitation.</summary>
public static class DummyMagicTrainingPolicy
{
    /// <summary>
    /// Delphi resets a user's level to zero when
    /// <c>btLevel &gt; High(MagicInfo.TrainLevel)</c> (15). Null
    /// records/info retain an invalid-data failure instead of inventing a magic
    /// definition.
    /// </summary>
    public static void NormalizeUserMagicLevels(IList<TUserMagic> magics)
    {
        ArgumentNullException.ThrowIfNull(magics);
        for (int i = 0; i < magics.Count; i++)
        {
            TUserMagic userMagic = magics[i] ?? throw new InvalidOperationException("The M2 magic list contains a null entry.");
            TMagic magic = userMagic.MagicInfo ?? throw new InvalidOperationException("The user magic has no M2 magic definition.");
            if (userMagic.btLevel > magic.TrainLevel.Length - 1)
                userMagic.btLevel = 0;
        }
    }
}

/// <summary>
/// Explicit conversions for assignments compiled with Delphi's <c>-$R-</c> and
/// <c>-$Q-</c> switches. The source values are narrowed to the target field width
/// without range or overflow exceptions.
/// </summary>
public static class DelphiMagicNarrowing
{
    public static ushort NarrowWord(long value) => unchecked((ushort)value);

    public static byte NarrowByte(long value) => unchecked((byte)value);

    public static M2MagicAttribute NarrowMagicAttribute(long value) =>
        unchecked((M2MagicAttribute)(byte)value);

    /// <summary>
    /// Models Assignments such as <c>btLevel := Min(Level, 255)</c> and
    /// <c>btNewLevel := Min(100, nNewLevel)</c>. A negative value survives
    /// <c>Min</c> and is then narrowed unchecked to a byte.
    /// </summary>
    public static byte NarrowByteAfterMin(int value, int maximum = byte.MaxValue) =>
        unchecked((byte)Math.Min(value, maximum));
}

/// <summary>Managed RM_MAGIC_LVEXP payload produced by TrainSkillNG/CheckMagicLevelup.</summary>
public readonly record struct UserMagicExperienceMessage(
    ushort MagicId,
    byte Level,
    byte NewLevel,
    int TrainPoint,
    M2MagicAttribute MagicAttribute,
    uint DelayMilliseconds)
{
    /// <summary>Delphi MakeWord(btLevel, btNewLevel): level is low byte, new level is high byte.</summary>
    public ushort PackedLevels => unchecked((ushort)(Level | (NewLevel << 8)));
}

/// <summary>
/// Actor state and side effects consumed by the source-backed training methods.
/// Implementations bind the real object and message queue; the policy retains
/// Delphi's synchronous callback order and does not synthesize network traffic.
/// </summary>
public interface IUserMagicTrainingHost
{
    byte RaceServer { get; }
    bool FastTrain { get; }
    ushort InternalPowerLevel { get; }
    ushort HitPoint { get; set; }
    bool SeeHealGauge { get; set; }

    void RecalcAbilitys();
    void SendSubAbility();

    /// <summary>
    /// Corresponds to SendDelayMsg(RM_MAGIC_LVEXP, ..., 3000): append without
    /// removing an existing queued update for the same magic id.
    /// </summary>
    void SendDelayMagicExperience(UserMagicExperienceMessage message);

    /// <summary>
    /// Corresponds to SendUpdateDelayMsg(RM_MAGIC_LVEXP, ..., 800): replace an
    /// existing queued update for the same magic id, then append this update.
    /// </summary>
    void SendUpdateDelayMagicExperience(UserMagicExperienceMessage message);
}

/// <summary>
/// Source-backed port of TBaseObject.TrainSkillNG, TrainSkill,
/// CheckMagicLevelup, and sub_4C713C from <c>ObjBase.pas</c>.
/// </summary>
public static class UserMagicTrainingPolicy
{
    public const byte PlayerRace = 0;
    public const byte HeroRace = 1;
    public const byte PlayMonsterRace = 150;

    public const ushort SeeHealGaugeMagicId = 28;
    public const byte SeeHealGaugeRequiredLevel = 2;

    public const uint LevelUpUpdateDelayMilliseconds = 800;
    public const uint TrainingUpdateDelayMilliseconds = 3000;

    /// <summary>
    /// Evaluates the TrainSkillNG gate in Delphi's short-circuit order:
    /// non-null record/info, player or hero race, level below btTrainLv, then
    /// TrainLevel[btLevel] &lt;= m_AbilNG.Level.
    /// </summary>
    public static bool CanTrain(TUserMagic? userMagic, IUserMagicTrainingHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (userMagic?.MagicInfo is not { } magic)
            return false;

        if (host.RaceServer is not (PlayerRace or HeroRace))
            return false;

        if (userMagic.btLevel >= magic.btTrainLv)
            return false;

        byte requiredLevel = GetTrainingLevel(magic, userMagic.btLevel);
        return requiredLevel <= host.InternalPowerLevel;
    }

    /// <summary>
    /// Ports TrainSkill: fast-train multiplication applies only to races 0, 1,
    /// and 150, and both multiplication and addition wrap as Int32.
    /// </summary>
    public static void TrainSkill(TUserMagic userMagic, int trainPoint, IUserMagicTrainingHost host)
    {
        ArgumentNullException.ThrowIfNull(userMagic);
        ArgumentNullException.ThrowIfNull(host);

        if (host.RaceServer is PlayerRace or HeroRace or PlayMonsterRace && host.FastTrain)
            trainPoint = unchecked(trainPoint * 3);

        userMagic.nTranPoint = unchecked(userMagic.nTranPoint + trainPoint);
    }

    /// <summary>
    /// Ports TrainSkillNG. Returns true when the training path executed, including
    /// a non-leveling train; returns false when the source guards reject it.
    /// <paramref name="randomNext"/> supplies Delphi Random(3), so it must return 0..2.
    /// The source's unused nTranPoint argument is intentionally not represented.
    /// </summary>
    public static bool TrainSkillNG(
        TUserMagic? userMagic,
        IUserMagicTrainingHost host,
        Func<int, int> randomNext)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(randomNext);

        if (!CanTrain(userMagic, host) || userMagic is null || userMagic.MagicInfo is null)
            return false;

        int randomValue = randomNext(3);
        if ((uint)randomValue >= 3u)
        {
            throw new InvalidOperationException(
                $"The Delphi Random(3) source returned {randomValue}; expected 0..2.");
        }

        TrainSkill(userMagic, randomValue + 1, host);
        if (!CheckMagicLevelup(userMagic, host))
        {
            TMagic magic = userMagic.MagicInfo ?? throw new InvalidOperationException(
                "The M2 magic definition disappeared during training.");
            host.SendDelayMagicExperience(
                CreateExperienceMessage(userMagic, magic, TrainingUpdateDelayMilliseconds));
        }

        return true;
    }

    /// <summary>
    /// Ports CheckMagicLevelup. A successful update subtracts MaxTrain, increments
    /// btLevel, sends the 800 ms replacement update, recalculates player/hero
    /// abilities, conditionally sends RM_SUBABILITY, and finally applies sub_4C713C.
    /// </summary>
    public static bool CheckMagicLevelup(TUserMagic userMagic, IUserMagicTrainingHost host)
    {
        ArgumentNullException.ThrowIfNull(userMagic);
        ArgumentNullException.ThrowIfNull(host);

        TMagic? magic = userMagic.MagicInfo;
        if (magic is null)
            return false;

        if (magic.btTrainLv <= userMagic.btLevel)
            return false;

        byte tableIndex = userMagic.btLevel;
        int requiredTrainPoint = GetMaxTrain(magic, tableIndex);
        if (requiredTrainPoint > userMagic.nTranPoint)
            return false;

        userMagic.nTranPoint = unchecked(userMagic.nTranPoint - requiredTrainPoint);
        userMagic.btLevel = unchecked((byte)(userMagic.btLevel + 1));

        host.SendUpdateDelayMagicExperience(
            CreateExperienceMessage(userMagic, magic, LevelUpUpdateDelayMilliseconds));

        if (host.RaceServer is PlayerRace or HeroRace)
        {
            // m_btHitPoint is Word in ObjBase.pas, while btOldHitPoint is Byte.
            // Preserve the source low-byte snapshot and its Word comparison.
            byte oldHitPoint = unchecked((byte)host.HitPoint);
            host.RecalcAbilitys();
            if (oldHitPoint != host.HitPoint)
                host.SendSubAbility();
        }

        ApplyHealGaugeVisibility(userMagic, host);
        return true;
    }

    /// <summary>Ports TBaseObject.sub_4C713C; only sets m_boAbilSeeHealGauge true.</summary>
    public static void ApplyHealGaugeVisibility(TUserMagic? userMagic, IUserMagicTrainingHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (userMagic is null)
            return;

        if (userMagic.MagicAttr is not (M2MagicAttribute.Human or M2MagicAttribute.Hero))
            return;

        TMagic? magic = userMagic.MagicInfo;
        if (magic is null || magic.wMagicId != SeeHealGaugeMagicId)
            return;

        if (userMagic.btLevel >= SeeHealGaugeRequiredLevel)
            host.SeeHealGauge = true;
    }

    private static byte GetTrainingLevel(TMagic magic, byte level)
    {
        RequireArrayIndex(magic.TrainLevel.Length, level, nameof(TMagic.TrainLevel));
        return magic.TrainLevel[level];
    }

    private static int GetMaxTrain(TMagic magic, byte level)
    {
        RequireArrayIndex(magic.MaxTrain.Length, level, nameof(TMagic.MaxTrain));
        return magic.MaxTrain[level];
    }

    private static void RequireArrayIndex(int length, byte level, string arrayName)
    {
        if ((uint)level >= (uint)length)
        {
            throw new InvalidOperationException(
                $"TMagic.{arrayName}[{level}] is outside the managed {length}-element array; " +
                "Delphi performs an unchecked out-of-bounds read at this state.");
        }
    }

    private static UserMagicExperienceMessage CreateExperienceMessage(
        TUserMagic userMagic,
        TMagic magic,
        uint delayMilliseconds) =>
        new(
            magic.wMagicId,
            userMagic.btLevel,
            userMagic.btNewLevel,
            userMagic.nTranPoint,
            userMagic.MagicAttr,
            delayMilliseconds);
}

/// <summary>
/// Source-backed defaults, learned-skill lookup, magic-key toggling, and the
/// boUsesItemAdd ownership flag from ObjBase/ObjPlayer/ObjHero/HandleCommands.
/// </summary>
public static class UserMagicStatePolicy
{
    public const byte F1Key = 0x70; // Windows VK_F1
    public const int MaxLevelByte = byte.MaxValue;
    public const int CommandNewLevelCap = 100;

    /// <summary>
    /// Shared default from HandleCommands/npc teaching paths: heroes, dummies,
    /// defense skills, and attack skills start on F1; other learned skills use 0.
    /// </summary>
    public static byte DefaultTrainedMagicKey(bool isHero, bool isDummy, M2MagicAttribute magicAttr) =>
        isHero || isDummy || magicAttr is M2MagicAttribute.Defense or M2MagicAttribute.Attack
            ? F1Key
            : (byte)0;

    /// <summary>
    /// Ports TPlayObject.ClientMagicKeyChange: defense/attack entries toggle
    /// between 0 and VK_F1; all other attributes assign the requested key to Byte.
    /// </summary>
    public static byte CommandKeyAfterChange(
        byte currentKey,
        long requestedKey,
        M2MagicAttribute magicAttr)
    {
        if (magicAttr is M2MagicAttribute.Defense or M2MagicAttribute.Attack)
            return currentKey == 0 ? F1Key : (byte)0;

        return DelphiMagicNarrowing.NarrowByte(requestedKey);
    }

    /// <summary>
    /// Ports the fresh TPlayObject.ReadBook/THeroObject.ReadBook record shape.
    /// Player books use key 0; hero books use VK_F1.
    /// </summary>
    public static TUserMagic CreateBookLearnedMagic(TMagic magic, byte key = 0)
    {
        ArgumentNullException.ThrowIfNull(magic);
        return new TUserMagic
        {
            MagicInfo = magic,
            MagicAttr = magic.MagicAttr,
            wMagIdx = magic.wMagicId,
            btLevel = 0,
            btNewLevel = 0,
            btKey = key,
            nTranPoint = 0,
            boUsesItemAdd = false
        };
    }

    /// <summary>
    /// Ports TSmartObject.AddItemSkill's fresh record shape, including
    /// boUsesItemAdd = True and Delphi's Min(Level, 255) then Byte narrowing.
    /// </summary>
    public static TUserMagic CreateItemAddedMagic(TMagic magic, int level, bool isNewLevel)
    {
        ArgumentNullException.ThrowIfNull(magic);
        byte narrowedLevel = DelphiMagicNarrowing.NarrowByteAfterMin(level, MaxLevelByte);
        return new TUserMagic
        {
            MagicInfo = magic,
            MagicAttr = magic.MagicAttr,
            wMagIdx = magic.wMagicId,
            btLevel = isNewLevel ? (byte)1 : narrowedLevel,
            btNewLevel = isNewLevel ? narrowedLevel : (byte)0,
            btKey = 0,
            nTranPoint = 0,
            boUsesItemAdd = true
        };
    }

    /// <summary>
    /// Ports TSmartObject.IsTrainingSkill(nIndex: Integer; MagicAttr). The Word
    /// field is widened for comparison; nIndex is not narrowed to Word first.
    /// Null list entries are skipped, matching the source's explicit nil guard.
    /// </summary>
    public static bool IsTrainingSkill(
        IEnumerable<TUserMagic> magicList,
        int magicIndex,
        M2MagicAttribute magicAttr)
    {
        ArgumentNullException.ThrowIfNull(magicList);
        foreach (TUserMagic userMagic in magicList)
        {
            if (userMagic is not null &&
                userMagic.wMagIdx == magicIndex &&
                userMagic.MagicAttr == magicAttr)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Ports AddItemSkill after the caller has resolved the selected skill name/id.
    /// A matching learned entry suppresses the item-added duplicate.
    /// </summary>
    public static TUserMagic? TryAddItemAddedMagic(
        IList<TUserMagic> magicList,
        TMagic? magic,
        int level,
        bool isNewLevel)
    {
        ArgumentNullException.ThrowIfNull(magicList);
        if (magic is null ||
            IsTrainingSkill(magicList, magic.wMagicId, magic.MagicAttr))
        {
            return null;
        }

        TUserMagic userMagic = CreateItemAddedMagic(magic, level, isNewLevel);
        magicList.Add(userMagic);
        return userMagic;
    }

    /// <summary>
    /// Applies the DelItemSkill selection guard after a name/ID match is found:
    /// only players may remove a matched entry, and only when boUsesItemAdd is true.
    /// </summary>
    public static bool CanRemoveItemAddedMagic(byte raceServer, TUserMagic? matchedMagic) =>
        raceServer == UserMagicTrainingPolicy.PlayerRace &&
        matchedMagic is { MagicInfo: not null, boUsesItemAdd: true };
}
