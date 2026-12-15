using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// First staged slice of Delphi M2Share.pas: stable engine constants, byte-sized
/// enums, fixed-layout records, direction/variable helpers, and ShortString codec.
/// The original unit is ~1.47 MB and also owns mutable global configuration,
/// persistence lists, client/server serialization, logging, and engine services;
/// those surfaces remain to be migrated and are intentionally not stubbed here.
/// </summary>
public static class M2ShareConstants
{
    public const int LowVersionRunGateNormal = 20210120;
    public const int LowVersionRunGatePlugin = 20210120;
    public const int LowVersionRunGateIocp = 20210120;
    public const int LowVersionRunGateIocp2 = 20210120;
    public const int LowVersionRunGateIocp3 = 20210120;
    public const int LowVersionRunGateIocpStd = 20210211;

    public const int NeedKey = 1;
    public const int LuaScript = 0;
    public const int MultiThread = 0;
    public const int RegisterTest = 0;
    public const int LogLoginInfo = 0;
    public const int DebugSpellDelay = 0;

    public const int MaxLevel = ushort.MaxValue;
    public const int MaxChangeLevel = 1000;
    public const int SlaveMaxLevel = 9;
    public const int MaxUploadPickItems = 10000;
    public const int DefaultMagicCount = 250;
    public const int CustomMagicCount = 300;
    public const int CustomPropertyBindTypeCount = 60;
    public const int MaxCustomMoneyCount = 30;
    public const int DefaultHit = 5;
    public const int DefaultSpeed = 15;
    public const int SizeOfHumanLegacy = 659297;
    public const int SizeOfHeroLegacy = 0x5766;

    public const ulong MinuteTicks = 60_000;
    public const ulong HourTicks = 60UL * MinuteTicks;
    public const ulong DayTicks = 24UL * HourTicks;

    public const string EngineProgramName32 = "M2Server";
    public const string EngineProgramName64 = "M2Server64";
    public const string EngineName = "ArdgUf#4+";
    public const string EngineDescription = "ArdgUf#qOsMIkrNvD91hzqVbf444++";
    public const string EngineWebSite = "/zdjB3#EZPY8AEAkGfJtb9YKWSv4+";
    public const string EngineVersionText = "wxnqQVee";
    public const string EngineWebSiteDeclaration = "ArdgrhqWQQjLty5uGBrxqXhItOeplmdNRgiMb/39iQQn8CB1w444++";

    public const int DirectionCount = 8;
    public const int JobWarrior = 0;
    public const int JobWizard = 1;
    public const int JobTaoist = 2;
}

/// <summary>Delphi enums are one byte in M2Server.cfg (-$Z1).</summary>
public enum LogActorType : byte
{
    None = 0,
    Human = 1,
    DummyHuman = 2,
    Hero = 3,
    DummyHero = 4,
    PlayerMonster = 5,
    Monster = 6
}

/// <summary>Delphi enum ordinals retained for the packed item-bind byte.</summary>
public enum UserItemBindValueType : byte
{
    NoDrop = 0,
    NoDeal = 1,
    NoStorage = 2,
    NoRepair = 3,
    NoSell = 4,
    NoScatter = 5,
    DropDelete = 6,
    NoTakeOff = 7
}

/// <summary>8-way map directions from Common/Grobal2.pas; serialized values are 0..7.</summary>
public enum GameDirection : byte
{
    Up = 0,
    UpRight = 1,
    Right = 2,
    DownRight = 3,
    Down = 4,
    DownLeft = 5,
    Left = 6,
    UpLeft = 7
}

/// <summary>Equip-slot indices from Common/Grobal2.pas. These are array indices, not StdMode IDs.</summary>
public enum EquipmentSlot : int
{
    Dress = 0, Weapon = 1, RightHand = 2, Necklace = 3, Helmet = 4,
    ArmRingLeft = 5, ArmRingRight = 6, RingLeft = 7, RingRight = 8,
    Talisman = 9, Belt = 10, Boots = 11, Charm = 12, Hat = 13, Drum = 14,
    Horse = 15, Shield = 16, Jade = 17, FashionDress = 18, FashionWeapon = 19,
    FashionNecklace = 20, FashionHelmet = 21, FashionArmRingLeft = 22,
    FashionArmRingRight = 23, FashionRingLeft = 24, FashionRingRight = 25,
    FashionRightHand = 26, FashionBelt = 27, FashionBoots = 28, FashionCharm = 29
}

/// <summary>
/// Packed Delphi TVersionNumber (four 16-bit words, exactly 8 bytes).
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 8)]
public struct VersionNumber
{
    public ushort Major;
    public ushort Minor;
    public ushort Release;
    public ushort Build;
}

/// <summary>Packed Delphi TConsoleData (two 32-bit integers, exactly 8 bytes).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 8)]
public struct ConsoleData
{
    public int CrcExtInt;
    public int CrcDllInt;
}

/// <summary>
/// TKeyOption's exact packed representation. Boolean fields are preserved as raw
/// bytes so parsing/re-emitting a license blob does not normalize unknown values.
/// The Delphi record is 4-byte CheckValue + 105 Boolean bytes + four InitFunc bytes.
/// FeatureBytes[0..11] are named options; [12..104] correspond to Others[0..92].
/// </summary>
public sealed class KeyOptionBytes
{
    public const int FeatureByteCount = 105;
    public const int InitFunctionByteCount = 4;
    public const int SerializedSize = 4 + FeatureByteCount + InitFunctionByteCount;

    public uint CheckValue { get; set; }
    public byte[] FeatureBytes { get; } = new byte[FeatureByteCount];
    public byte[] InitFunc { get; } = new byte[InitFunctionByteCount];

    public bool GetFeature(int index)
    {
        if ((uint)index >= FeatureByteCount) throw new ArgumentOutOfRangeException(nameof(index));
        return FeatureBytes[index] != 0;
    }

    public void SetFeature(int index, bool value)
    {
        if ((uint)index >= FeatureByteCount) throw new ArgumentOutOfRangeException(nameof(index));
        FeatureBytes[index] = value ? (byte)1 : (byte)0;
    }

    public static KeyOptionBytes Read(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < SerializedSize) throw new ArgumentException("Key option buffer is truncated.", nameof(bytes));
        var value = new KeyOptionBytes { CheckValue = BinaryPrimitives.ReadUInt32LittleEndian(bytes) };
        bytes.Slice(4, FeatureByteCount).CopyTo(value.FeatureBytes);
        bytes.Slice(4 + FeatureByteCount, InitFunctionByteCount).CopyTo(value.InitFunc);
        return value;
    }

    public byte[] Write()
    {
        var bytes = new byte[SerializedSize];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, CheckValue);
        FeatureBytes.CopyTo(bytes, 4);
        InitFunc.CopyTo(bytes, 4 + FeatureByteCount);
        return bytes;
    }
}

/// <summary>
/// TKeyInfo's packed 241-byte envelope (version, 11 reserved DWORDs, 20 random
/// DWORDs, then TKeyOption). This preserves the original bytes exactly.
/// </summary>
public sealed class KeyInfoBytes
{
    public const int ReservedWordCount = 11;
    public const int RandomCodeWordCount = 20;
    public const int SerializedSize = 4 + ReservedWordCount * 4 + RandomCodeWordCount * 4 + KeyOptionBytes.SerializedSize;

    public uint KeyVersion { get; set; }
    public uint[] Reserved { get; } = new uint[ReservedWordCount];
    public uint[] RandomCode1 { get; } = new uint[RandomCodeWordCount];
    public KeyOptionBytes KeyOption { get; set; } = new();

    public static KeyInfoBytes Read(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < SerializedSize) throw new ArgumentException("Key info buffer is truncated.", nameof(bytes));
        var info = new KeyInfoBytes { KeyVersion = BinaryPrimitives.ReadUInt32LittleEndian(bytes) };
        var offset = 4;
        for (var i = 0; i < ReservedWordCount; i++, offset += 4)
            info.Reserved[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]);
        for (var i = 0; i < RandomCodeWordCount; i++, offset += 4)
            info.RandomCode1[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]);
        info.KeyOption = KeyOptionBytes.Read(bytes[offset..]);
        return info;
    }

    public byte[] Write()
    {
        var bytes = new byte[SerializedSize];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, KeyVersion);
        var offset = 4;
        foreach (var word in Reserved) { BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), word); offset += 4; }
        foreach (var word in RandomCode1) { BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), word); offset += 4; }
        KeyOption.Write().CopyTo(bytes, offset);
        return bytes;
    }
}

/// <summary>
/// Delphi TBaseAbilInfo under M2Server's default alignment. It contains fifteen
/// 32-bit fields and is exactly 60 bytes. Weight values are signed; combat/HP/MP
/// values retain their unsigned source type.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 60)]
public struct BaseAbilityInfo
{
    public uint AC1, AC2, MAC1, MAC2, DC1, DC2, MC1, MC2, SC1, SC2, MaxHP, MaxMP;
    public int MaxWeight, MaxWearWeight, MaxHandWeight;
}

/// <summary>Mutable 1000-level table model; no binary ABI is implied by this managed type.</summary>
public sealed class ActorBaseAbilityTable
{
    public const int LevelCount = M2ShareConstants.MaxChangeLevel;
    public bool AutoCalcLevel1000 { get; set; }
    public BaseAbilityInfo[] Base { get; } = new BaseAbilityInfo[LevelCount];
    public BaseAbilityInfo Add { get; set; }
}

/// <summary>Delphi TGameCmd record with managed strings, not a wire-layout substitute.</summary>
public sealed record GameCommandEntry(string Command, int MinimumPermission, int MaximumPermission);

/// <summary>Byte preserving Delphi ShortString field helpers used by legacy record adapters.</summary>
public static class DelphiShortString
{
    public static string Read(ReadOnlySpan<byte> field, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        if (field.Length == 0) throw new ArgumentException("A ShortString field must include its length byte.", nameof(field));
        var length = Math.Min(field[0], field.Length - 1);
        return encoding.GetString(field.Slice(1, length));
    }

    public static void Write(Span<byte> field, string value, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(encoding);
        if (field.Length == 0) throw new ArgumentException("A ShortString field must include its length byte.", nameof(field));
        field.Clear();
        var encoded = encoding.GetBytes(value);
        var length = Math.Min(Math.Min(encoded.Length, field.Length - 1), byte.MaxValue);
        field[0] = (byte)length;
        encoded.AsSpan(0, length).CopyTo(field[1..]);
    }
}

/// <summary>Skill identifiers copied with their exact legacy values (including historical gaps).</summary>
public static class SkillIds
{
    public const ushort SKILL_ONESWORD = 3;
    public const ushort SKILL_ILKWANG = 4;
    public const ushort SKILL_YEDO = 7;
    public const ushort SKILL_ERGUM = 12;
    public const ushort SKILL_BANWOL = 25;
    public const ushort SKILL_FIRESWORD = 26;
    public const ushort SKILL_MOOTEBO = 27;
    public const ushort SKILL_FIREBALL = 1;
    public const ushort SKILL_FIREBALL2 = 5;
    public const ushort SKILL_HEALLING = 2;
    public const ushort SKILL_AMYOUNSUL = 6;
    public const ushort SKILL_FIREWIND = 8;
    public const ushort SKILL_FIRE = 9;
    public const ushort SKILL_SHOOTLIGHTEN = 10;
    public const ushort SKILL_LIGHTENING = 11;
    public const ushort SKILL_FIRECHARM = 13;
    public const ushort SKILL_HANGMAJINBUB = 14;
    public const ushort SKILL_DEJIWONHO = 15;
    public const ushort SKILL_HOLYSHIELD = 16;
    public const ushort SKILL_SKELLETON = 17;
    public const ushort SKILL_CLOAK = 18;
    public const ushort SKILL_BIGCLOAK = 19;
    public const ushort SKILL_TAMMING = 20;
    public const ushort SKILL_SPACEMOVE = 21;
    public const ushort SKILL_EARTHFIRE = 22;
    public const ushort SKILL_FIREBOOM = 23;
    public const ushort SKILL_LIGHTFLOWER = 24;
    public const ushort SKILL_SHOWHP = 28;
    public const ushort SKILL_BIGHEALLING = 29;
    public const ushort SKILL_SINSU = 30;
    public const ushort SKILL_SHIELD = 31;
    public const ushort SKILL_KILLUNDEAD = 32;
    public const ushort SKILL_SNOWWIND = 33;
    public const ushort SKILL_UNAMYOUNSUL = 34;
    public const ushort SKILL_WINDTEBO = 35;
    public const ushort SKILL_MABE = 36;
    public const ushort SKILL_GROUPLIGHTENING = 37;
    public const ushort SKILL_38 = 38;
    public const ushort SKILL_GROUPAMYOUNSUL = 51;
    public const ushort SKILL_GROUPDEDING = 39;
    public const ushort SKILL_40 = 40;
    public const ushort SKILL_41 = 41;
    public const ushort SKILL_42 = 42;
    public const ushort SKILL_43 = 43;
    public const ushort SKILL_44 = 44;
    public const ushort SKILL_45 = 45;
    public const ushort SKILL_46 = 46;
    public const ushort SKILL_47 = 47;
    public const ushort SKILL_48 = 48;
    public const ushort SKILL_49 = 49;
    public const ushort SKILL_50 = 50;
    public const ushort SKILL_52 = 52;
    public const ushort SKILL_53 = 53;
    public const ushort SKILL_54 = 54;
    public const ushort SKILL_55 = 55;
    public const ushort SKILL_56 = 56;
    public const ushort SKILL_57 = 57;
    public const ushort SKILL_58 = 58;
    public const ushort SKILL_59 = 59;
    public const ushort SKILL_60 = 60;
    public const ushort SKILL_61 = 61;
    public const ushort SKILL_62 = 62;
    public const ushort SKILL_63 = 63;
    public const ushort SKILL_64 = 64;
    public const ushort SKILL_65 = 65;
    public const ushort SKILL_66 = 66;
    public const ushort SKILL_67 = 67;
    public const ushort SKILL_68 = 68;
    public const ushort SKILL_69 = 69;
    public const ushort SKILL_70 = 70;
    public const ushort SKILL_71 = 71;
    public const ushort SKILL_72 = 72;
    public const ushort SKILL_73 = 73;
    public const ushort SKILL_74 = 74;
    public const ushort SKILL_75 = 75;
    public const ushort SKILL_76 = 76;
    public const ushort SKILL_77 = 77;
    public const ushort SKILL_78 = 78;
    public const ushort SKILL_79 = 79;
    public const ushort SKILL_80 = 80;
    public const ushort SKILL_81 = 81;
    public const ushort SKILL_82 = 82;
    public const ushort SKILL_83 = 83;
    public const ushort SKILL_85 = 84;
    public const ushort SKILL_86 = 86;
    public const ushort SKILL_87 = 87;
    public const ushort SKILL_88 = 88;
    public const ushort SKILL_89 = 89;
    public const ushort SKILL_90 = 90;
    public const ushort SKILL_91 = 91;
    public const ushort SKILL_100 = 100;
    public const ushort SKILL_101 = 101;
    public const ushort SKILL_102 = 102;
    public const ushort SKILL_103 = 103;
    public const ushort SKILL_104 = 104;
    public const ushort SKILL_105 = 105;
    public const ushort SKILL_106 = 106;
    public const ushort SKILL_107 = 107;
    public const ushort SKILL_108 = 108;
    public const ushort SKILL_109 = 109;
    public const ushort SKILL_110 = 110;
    public const ushort SKILL_111 = 111;
    public const ushort SKILL_112 = 112;
    public const ushort SKILL_113 = 113;
    public const ushort SKILL_114 = 114;
    public const ushort SKILL_115 = 115;
    public const ushort SKILL_116 = 116;
    public const ushort SKILL_117 = 117;
    public const ushort SKILL_NEW_TEST = 201;
    public const ushort SKILL_202 = 202;
    public const ushort SKILL_203 = 203;
    public const ushort SKILL_204 = 204;
    public const ushort SKILL_205 = 205;
    public const ushort SKILL_206 = 206;
    public const ushort SKILL_207 = 207;
    public const ushort SKILL_208 = 208;
    public const ushort SKILL_209 = 209;
    public const ushort SKILL_210 = 210;
}

/// <summary>Deterministic helpers ported from the pure M2Share routines.</summary>
public static class M2ShareHelpers
{
    public static (int VersionBase, int OldVersion) GetExtendedVersionNumber(int versionDate)
    {
        var versionBase = 0;
        while (versionDate > 100_000_000)
        {
            versionDate -= 100_000_000;
            versionBase += 100_000_000;
        }
        return (versionBase, versionDate);
    }

    public static int GetDifferenceDirection(byte direction) => direction switch
    {
        0 => 4, 1 => 5, 2 => 6, 3 => 7, 4 => 0, 5 => 1, 6 => 2, 7 => 3, _ => 4
    };

    public static byte GetNextDirection(byte direction) => direction switch
    {
        0 => 1, 1 => 2, 2 => 3, 3 => 4, 4 => 5, 5 => 6, 6 => 7, 7 => 0, _ => 4
    };

    public static byte GetPreviousDirection(byte direction) => direction switch
    {
        0 => 7, 1 => 0, 2 => 1, 3 => 2, 4 => 3, 5 => 4, 6 => 5, 7 => 6, _ => 4
    };

    public static byte GetNextDirectionLeft4(byte direction) => direction switch
    {
        1 => 7, 3 => 1, 5 => 3, 7 => 5, _ => 7
    };

    public static byte GetNextDirectionRight4(byte direction) => direction switch
    {
        1 => 3, 3 => 5, 5 => 7, 7 => 1, _ => 3
    };

    public static byte GetNextDirection(int sourceX, int sourceY, int destinationX, int destinationY)
    {
        var x = Math.Sign((long)destinationX - sourceX);
        var y = Math.Sign((long)destinationY - sourceY);
        if (Math.Abs((long)sourceY - destinationY) > 2 && sourceX >= destinationX - 1L && sourceX <= destinationX + 1L)
            x = 0;
        if (Math.Abs((long)sourceX - destinationX) > 2 && sourceY > destinationY - 1L && sourceY <= destinationY + 1L)
            y = 0;

        return (x, y) switch
        {
            (0, -1) => 0, (1, -1) => 1, (1, 0) => 2, (1, 1) => 3,
            (0, 1) => 4, (-1, 1) => 5, (-1, 0) => 6, (-1, -1) => 7,
            _ => 4
        };
    }

    /// <summary>
    /// Preserves Delphi M2Share's current result, including its horizontal-axis
    /// expression Abs(sX - dy). This looks like a source typo but affects behavior.
    /// </summary>
    public static int GetPointDistance(int sourceX, int sourceY, int destinationX, int destinationY)
    {
        return GetNextDirection(sourceX, sourceY, destinationX, destinationY) switch
        {
            0 or 4 => (int)Math.Abs((long)sourceY - destinationY),
            2 or 6 => (int)Math.Abs((long)sourceX - destinationY),
            _ => (int)Math.Round(Math.Sqrt(Math.Pow((double)sourceX - destinationX, 2) + Math.Pow((double)sourceY - destinationY, 2)), MidpointRounding.ToEven)
        };
    }

    public static int GetGoldShape(int gold) => gold >= 1000 ? 116 : gold >= 300 ? 115 : gold >= 70 ? 114 : gold >= 30 ? 113 : 112;

    public static int GetEquipPosition(int standardMode) => standardMode switch
    {
        5 or 6 => (int)EquipmentSlot.Weapon,
        10 or 11 => (int)EquipmentSlot.Dress,
        15 => (int)EquipmentSlot.Helmet,
        19 or 20 or 21 => (int)EquipmentSlot.Necklace,
        22 or 23 => (int)EquipmentSlot.RingLeft,
        24 or 26 => (int)EquipmentSlot.ArmRingRight,
        30 => (int)EquipmentSlot.RightHand,
        25 or 51 => (int)EquipmentSlot.Talisman,
        52 or 62 => (int)EquipmentSlot.Boots,
        7 or 53 or 63 or 94 => (int)EquipmentSlot.Charm,
        54 or 64 => (int)EquipmentSlot.Belt,
        16 => (int)EquipmentSlot.Hat,
        28 => (int)EquipmentSlot.Horse,
        12 => (int)EquipmentSlot.Shield,
        65 => (int)EquipmentSlot.Drum,
        66 or 67 => (int)EquipmentSlot.FashionDress,
        68 or 69 => (int)EquipmentSlot.FashionWeapon,
        75 or 76 or 77 => (int)EquipmentSlot.FashionNecklace,
        78 => (int)EquipmentSlot.FashionHelmet,
        79 or 80 => (int)EquipmentSlot.FashionArmRingRight,
        81 or 82 => (int)EquipmentSlot.FashionRingLeft,
        83 => (int)EquipmentSlot.FashionRightHand,
        84 or 85 => (int)EquipmentSlot.FashionBelt,
        86 or 87 => (int)EquipmentSlot.FashionBoots,
        88 or 89 => (int)EquipmentSlot.FashionCharm,
        90 => (int)EquipmentSlot.Jade,
        _ => -1
    };

    /// <summary>Equivalent to M2Share.GetValNameNo; -1 means this is not a built-in variable.</summary>
    public static int GetVariableNumber(string text)
    {
        if (text is null) return -1;
        text = TrimDelphiWhitespace(text);
        if (text.Length < 2) return -1;
        var name = char.ToUpperInvariant(text[0]);
        var indexText = text[1..];
        if (name is 'N' or 'S' or 'L' && indexText.StartsWith('$')) return -1;
        if (!TryParseDelphiInteger(indexText, out var index)) return -1;

        var (min, max, offset) = name switch
        {
            'P' => (0, 1000, 0), 'D' => (0, 1000, 1000), 'M' => (0, 1000, 2000),
            'N' => (0, 1000, 3000), 'I' => (0, 1000, 4000), 'G' => (0, 1000, 5000),
            'A' => (0, 1000, 6000), 'S' => (0, 1000, 7000), 'U' => (0, 500, 8000),
            'T' => (0, 500, 8500), 'J' => (0, 500, 9000), 'Z' => (0, 500, 9500),
            'L' => (0, 1000, 10000), _ => (0, 0, int.MinValue)
        };
        return offset != int.MinValue && index >= min && index < max ? index + offset : -1;
    }

    /// <summary>Equivalent to M2Share.ExtractVar, retaining the caller's values for too-short text.</summary>
    public static bool TryExtractVariable(string text, ref char variableName, ref int index)
    {
        if (text is null) return false;
        text = TrimDelphiWhitespace(text);
        if (text.Length < 2) return false;
        variableName = char.ToUpperInvariant(text[0]);
        var indexText = text[1..];
        index = TryParseDelphiInteger(indexText, out var parsed) ? parsed : -1;
        var limit = variableName is 'U' or 'T' or 'J' or 'Z' ? 500 : 1000;
        if (variableName is not ('P' or 'D' or 'M' or 'N' or 'I' or 'G' or 'A' or 'S' or 'L' or 'U' or 'T' or 'J' or 'Z')) return false;
        if (variableName is 'N' or 'S' or 'L' && indexText.StartsWith('$')) return false;
        return index >= 0 && index < limit;
    }

    private static bool TryParseDelphiInteger(string text, out int value)
    {
        value = 0;
        text = TrimDelphiWhitespace(text);
        if (text.Length == 0) return false;
        var sign = 1;
        if (text[0] is '+' or '-')
        {
            if (text[0] == '-') sign = -1;
            text = text[1..];
            if (text.Length == 0 || text[0] is '+' or '-') return false;
        }
        if (text.StartsWith('$'))
        {
            if (!uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex)) return false;
            var signed = unchecked((int)hex);
            value = sign < 0 ? unchecked(-signed) : signed;
            return true;
        }
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return false;
        if (sign < 0) value = unchecked(-value);
        return true;
    }

    /// <summary>Matches SysUtils.Trim: remove only leading/trailing chars U+0000..U+0020.</summary>
    private static string TrimDelphiWhitespace(string text)
    {
        var start = 0;
        var end = text.Length - 1;
        while (start <= end && text[start] <= ' ') start++;
        while (end >= start && text[end] <= ' ') end--;
        return start == 0 && end == text.Length - 1 ? text : text.Substring(start, end - start + 1);
    }
}
