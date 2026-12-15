using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed magic-category values from <c>Common/Grobal2.pas:TMagicAttr</c>.
/// This enum is a data-model projection, not a native ABI declaration.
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
/// The subset of <c>M2Definition.pas:TMagic</c> that is needed by player/dummy
/// magic ownership and training-level validation.  The full Delphi packed
/// record contains additional fields and has its own ABI mapping elsewhere.
/// </summary>
public sealed class TMagic
{
    public const int TrainLevelCount = 16;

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
}

/// <summary>Source-backed part of TDummyObject.Initialize's magic sanitation.</summary>
public static class DummyMagicTrainingPolicy
{
    /// <summary>
    /// Delphi resets a user's level to zero when it exceeds the final configured
    /// <c>TMagic.TrainLevel</c> slot.  Null records/info retain the original
    /// invalid-data failure rather than silently inventing a magic definition.
    /// </summary>
    public static void NormalizeUserMagicLevels(System.Collections.Generic.IList<TUserMagic> magics)
    {
        ArgumentNullException.ThrowIfNull(magics);
        for (int i = 0; i < magics.Count; i++)
        {
            TUserMagic userMagic = magics[i] ?? throw new InvalidOperationException("The M2 magic list contains a null entry.");
            TMagic magic = userMagic.MagicInfo ?? throw new InvalidOperationException("The user magic has no M2 magic definition.");
            if ((uint)userMagic.btLevel >= (uint)magic.TrainLevel.Length)
                userMagic.btLevel = 0;
        }
    }
}
