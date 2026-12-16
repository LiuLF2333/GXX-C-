// C# port of M2Engine/uCustomNpcUtils.pas.
// The Delphi unit depends on M2Share globals and compiler-specific packed records.
// This port keeps the INI model and writes the client record explicitly so the
// wire layout is independent of CLR struct marshalling.
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

public enum CustomNpcActionType : byte { Stand = 0, Action = 1 }
public enum CustomNpcDrawMode : byte { Blend = 0, Normal = 1 }
public enum CustomNpcDrawOrder : byte
{
    KeepCharacterEffect = 0,
    KeepEffectCharacter = 1,
    CharacterKeepEffect = 2,
    CharacterEffectKeep = 3,
    EffectKeepCharacter = 4,
    EffectCharacterKeep = 5
}

/// <summary>Runtime integration boundary for g_Config.sSmartNpcDir and ANSI text encoding.</summary>
public interface ICustomNpcConfigEnvironment
{
    string SmartNpcDirectory { get; }
    Encoding LegacyEncoding { get; }
}

/// <summary>Managed projection of packed Grobal2.TNpcDirAction (28 bytes in the active -$Z1 build).</summary>
public sealed class CustomNpcDirectionAction
{
    public bool Enabled { get; set; } = true;
    public ushort StandFile { get; set; }
    public short StandIndex { get; set; } = -1;
    public ushort StandCount { get; set; }
    public ushort StandTime { get; set; } = 200;
    public ushort StandEffectFile { get; set; }
    public short StandEffectIndex { get; set; } = -1;
    public ushort ActionFile { get; set; }
    public short ActionIndex { get; set; } = -1;
    public ushort ActionCount { get; set; }
    public ushort ActionTime { get; set; } = 200;
    public ushort ActionEffectFile { get; set; }
    public short ActionEffectIndex { get; set; } = -1;

    public CustomNpcDirectionAction Copy() => (CustomNpcDirectionAction)MemberwiseClone();
}

/// <summary>Managed projection of packed Grobal2.TNpcBaseConfig (62 bytes with one-byte enums).</summary>
public sealed class CustomNpcBaseConfig
{
    public int HpBackgroundOffsetX { get; set; }
    public int HpBackgroundOffsetY { get; set; }
    public int HpOffsetX { get; set; }
    public int HpOffsetY { get; set; }
    public int HpFile { get; set; } = -1;
    public int HpStartIndex { get; set; } = -1;
    public int HpTextOffsetX { get; set; }
    public int HpTextOffsetY { get; set; }
    public CustomNpcDrawMode StandDrawMode { get; set; } = CustomNpcDrawMode.Normal;
    public CustomNpcDrawMode StandEffectDrawMode { get; set; } = CustomNpcDrawMode.Blend;
    public CustomNpcDrawMode ActionDrawMode { get; set; } = CustomNpcDrawMode.Normal;
    public CustomNpcDrawMode ActionEffectDrawMode { get; set; } = CustomNpcDrawMode.Blend;
    public int KeepPlayFile { get; set; }
    public int KeepPlayIndex { get; set; } = -1;
    public int KeepPlayCount { get; set; }
    public int KeepPlayTime { get; set; } = 100;
    public bool KeepPlayBlendDraw { get; set; } = true;
    public int KeepPlayOffsetX { get; set; }
    public int KeepPlayOffsetY { get; set; }
    public CustomNpcDrawOrder DrawOrder { get; set; } = CustomNpcDrawOrder.KeepCharacterEffect;

    public CustomNpcBaseConfig Copy() => (CustomNpcBaseConfig)MemberwiseClone();
}

/// <summary>Equivalent to TCustomNpcConfig. Directory and code page come from the host.</summary>
public sealed class CustomNpcConfig
{
    public const int DirectionCount = 8;
    public const int PackedDirectionActionSize = 28;
    public const int PackedBaseConfigSize = 62;
    public const int PackedClientRecordSize = 2 + 2 + PackedBaseConfigSize + DirectionCount * PackedDirectionActionSize;
    public static readonly Guid ClientConfigFlag = Guid.Parse("3630817C-5AFB-4A06-873A-C7A2F8AF1F6C");

    private readonly ICustomNpcConfigEnvironment _environment;
    private bool _changed;

    public CustomNpcConfig(ushort npcAppearance, ICustomNpcConfigEnvironment environment)
    {
        NpcAppearance = npcAppearance;
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        BaseConfig = new CustomNpcBaseConfig();
        Directions = Enumerable.Range(0, DirectionCount).Select(_ => new CustomNpcDirectionAction()).ToArray();
        LoadFromIniFile();
    }

    public ushort NpcAppearance { get; }
    public bool IsChanged => _changed;
    public CustomNpcBaseConfig BaseConfig { get; }
    public CustomNpcDirectionAction[] Directions { get; }

    public void SetChanged(bool value = true) => _changed = value;

    public string IniFilePath
    {
        get => CustomNpcIniPathPolicy.GetPath(_environment.SmartNpcDirectory, NpcAppearance);
    }

    public void LoadFromIniFile()
    {
        _changed = false;
        string path = IniFilePath;
        if (!File.Exists(path)) return;

        // The Delphi TIniFileEx parser trims each complete line and the key/value
        // sides of '='. Keep that behavior here so padded section/key names still
        // resolve (TMemoryIniFile deliberately preserves such padding).
        using var ini = new TIniFileEx(path, encoding: _environment.LegacyEncoding);
        const string baseSection = "BaseConfig";
        CustomNpcBaseConfig b = BaseConfig;
        b.HpBackgroundOffsetX = ini.ReadInteger(baseSection, "HPBgOffsetX", b.HpBackgroundOffsetX);
        b.HpBackgroundOffsetY = ini.ReadInteger(baseSection, "HPBgOffsetY", b.HpBackgroundOffsetY);
        b.HpOffsetX = ini.ReadInteger(baseSection, "HPOffsetX", b.HpOffsetX);
        b.HpOffsetY = ini.ReadInteger(baseSection, "HPOffsetY", b.HpOffsetY);
        b.HpFile = ini.ReadInteger(baseSection, "HPFile", b.HpFile);
        b.HpStartIndex = ini.ReadInteger(baseSection, "HPStartIndex", b.HpStartIndex);
        b.HpTextOffsetX = ini.ReadInteger(baseSection, "HPTextOffsetX", b.HpTextOffsetX);
        b.HpTextOffsetY = ini.ReadInteger(baseSection, "HPTextOffsetY", b.HpTextOffsetY);
        b.StandDrawMode = ReadEnum(ini, baseSection, "StandDrawMode", b.StandDrawMode, 0, 1);
        b.StandEffectDrawMode = ReadEnum(ini, baseSection, "StandEffectDrawMode", b.StandEffectDrawMode, 0, 1);
        b.ActionDrawMode = ReadEnum(ini, baseSection, "ActionDrawMode", b.ActionDrawMode, 0, 1);
        b.ActionEffectDrawMode = ReadEnum(ini, baseSection, "ActionEffectDrawMode", b.ActionEffectDrawMode, 0, 1);
        b.KeepPlayFile = ini.ReadInteger(baseSection, "KeepPlayFile", b.KeepPlayFile);
        b.KeepPlayIndex = ini.ReadInteger(baseSection, "KeepPlayIndex", b.KeepPlayIndex);
        b.KeepPlayCount = ini.ReadInteger(baseSection, "KeepPlayCount", b.KeepPlayCount);
        b.KeepPlayTime = ini.ReadInteger(baseSection, "KeepPlayTime", b.KeepPlayTime);
        b.KeepPlayOffsetX = ini.ReadInteger(baseSection, "KeepPlayOffsetX", b.KeepPlayOffsetX);
        b.KeepPlayOffsetY = ini.ReadInteger(baseSection, "KeepPlayOffsetY", b.KeepPlayOffsetY);
        b.KeepPlayBlendDraw = ini.ReadBool(baseSection, "KeepPlayBlendDraw", b.KeepPlayBlendDraw);
        b.DrawOrder = ReadEnum(ini, baseSection, "DrawOrder", b.DrawOrder, 0, 5);

        for (int i = 0; i < Directions.Length; i++)
        {
            CustomNpcDirectionAction a = Directions[i];
            string section = "Dir" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            a.Enabled = ini.ReadBool(section, "Enabled", a.Enabled);
            // The active Delphi build has range checking disabled; assignments to
            // Word/SmallInt retain the low 16 bits of the INI integer.
            a.StandFile = U16(ini.ReadInteger(section, "StdFile", a.StandFile));
            a.StandIndex = I16(ini.ReadInteger(section, "StdIndex", a.StandIndex));
            a.StandCount = U16(ini.ReadInteger(section, "StdCount", a.StandCount));
            a.StandTime = U16(ini.ReadInteger(section, "StdTime", a.StandTime));
            a.StandEffectFile = U16(ini.ReadInteger(section, "StdEffFile", a.StandEffectFile));
            a.StandEffectIndex = I16(ini.ReadInteger(section, "StdEffIndex", a.StandEffectIndex));
            a.ActionFile = U16(ini.ReadInteger(section, "ActFile", a.ActionFile));
            a.ActionIndex = I16(ini.ReadInteger(section, "ActIndex", a.ActionIndex));
            a.ActionCount = U16(ini.ReadInteger(section, "ActCount", a.ActionCount));
            a.ActionTime = U16(ini.ReadInteger(section, "ActTime", a.ActionTime));
            a.ActionEffectFile = U16(ini.ReadInteger(section, "ActEffFile", a.ActionEffectFile));
            a.ActionEffectIndex = I16(ini.ReadInteger(section, "ActEffIndex", a.ActionEffectIndex));
            // Delphi source has StdEffCount/Time and ActEffCount/Time reads commented out.
        }
    }

    public void SaveToIniFile()
    {
        _changed = false;
        string path = IniFilePath;
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        using var ini = new TIniFileEx(path, encoding: _environment.LegacyEncoding);
        const string s = "BaseConfig";
        var b = BaseConfig;
        ini.WriteInteger(s, "HPBgOffsetX", b.HpBackgroundOffsetX);
        ini.WriteInteger(s, "HPBgOffsetY", b.HpBackgroundOffsetY);
        ini.WriteInteger(s, "HPOffsetX", b.HpOffsetX);
        ini.WriteInteger(s, "HPOffsetY", b.HpOffsetY);
        ini.WriteInteger(s, "HPFile", b.HpFile);
        ini.WriteInteger(s, "HPStartIndex", b.HpStartIndex);
        ini.WriteInteger(s, "HPTextOffsetX", b.HpTextOffsetX);
        ini.WriteInteger(s, "HPTextOffsetY", b.HpTextOffsetY);
        ini.WriteInteger(s, "StandDrawMode", (int)b.StandDrawMode);
        ini.WriteInteger(s, "StandEffectDrawMode", (int)b.StandEffectDrawMode);
        ini.WriteInteger(s, "ActionDrawMode", (int)b.ActionDrawMode);
        ini.WriteInteger(s, "ActionEffectDrawMode", (int)b.ActionEffectDrawMode);
        ini.WriteInteger(s, "DrawOrder", (int)b.DrawOrder);
        ini.WriteInteger(s, "KeepPlayFile", b.KeepPlayFile);
        ini.WriteInteger(s, "KeepPlayIndex", b.KeepPlayIndex);
        ini.WriteInteger(s, "KeepPlayCount", b.KeepPlayCount);
        ini.WriteInteger(s, "KeepPlayTime", b.KeepPlayTime);
        ini.WriteInteger(s, "KeepPlayOffsetX", b.KeepPlayOffsetX);
        ini.WriteInteger(s, "KeepPlayOffsetY", b.KeepPlayOffsetY);
        ini.WriteBool(s, "KeepPlayBlendDraw", b.KeepPlayBlendDraw);
        for (int i = 0; i < Directions.Length; i++)
        {
            CustomNpcDirectionAction a = Directions[i];
            string section = "Dir" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            ini.WriteBool(section, "Enabled", a.Enabled);
            ini.WriteInteger(section, "StdFile", a.StandFile);
            ini.WriteInteger(section, "StdIndex", a.StandIndex);
            ini.WriteInteger(section, "StdCount", a.StandCount);
            ini.WriteInteger(section, "StdTime", a.StandTime);
            ini.WriteInteger(section, "StdEffFile", a.StandEffectFile);
            ini.WriteInteger(section, "StdEffIndex", a.StandEffectIndex);
            ini.WriteInteger(section, "ActFile", a.ActionFile);
            ini.WriteInteger(section, "ActIndex", a.ActionIndex);
            ini.WriteInteger(section, "ActCount", a.ActionCount);
            ini.WriteInteger(section, "ActTime", a.ActionTime);
            ini.WriteInteger(section, "ActEffFile", a.ActionEffectFile);
            ini.WriteInteger(section, "ActEffIndex", a.ActionEffectIndex);
        }
        // TIniFileEx persists its in-memory image on Dispose, like the Delphi
        // class used by TCustomNpcConfig.
    }

    public CustomNpcClientConfig ToClientConfig()
    {
        CustomNpcDirectionAction[] enabled = Directions.Where(a => a.Enabled).Select(a => a.Copy()).ToArray();
        CustomNpcDirectionAction[] disabled = Directions.Where(a => !a.Enabled).Select(a => a.Copy()).ToArray();
        return new(NpcAppearance, checked((ushort)enabled.Length), BaseConfig.Copy(), enabled.Concat(disabled).ToArray());
    }

    private static T ReadEnum<T>(TCustomIniFileEx ini, string section, string key, T current, int min, int max) where T : struct, Enum
    {
        int n = ini.ReadInteger(section, key, Convert.ToInt32(current, System.Globalization.CultureInfo.InvariantCulture));
        return n >= min && n <= max ? (T)Enum.ToObject(typeof(T), n) : current;
    }

    private static ushort U16(int value) => unchecked((ushort)value);
    private static short I16(int value) => unchecked((short)value);

    public static byte[] EncodeClientConfigRecord(CustomNpcClientConfig config)
    {
        if (config.Actions.Count != DirectionCount) throw new ArgumentException("Exactly eight directional records are required.", nameof(config));
        byte[] record = new byte[PackedClientRecordSize];
        int p = 0;
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(p), config.Appearance); p += 2;
        BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(p), config.EnabledDirectionCount); p += 2;
        WriteBase(record, ref p, config.BaseConfig);
        foreach (CustomNpcDirectionAction action in config.Actions) WriteAction(record, ref p, action);
        if (p != record.Length) throw new InvalidOperationException("Packed NPC client record size mismatch.");
        return record;
    }

    private static void WriteBase(Span<byte> dst, ref int p, CustomNpcBaseConfig b)
    {
        WriteI32(dst, ref p, b.HpBackgroundOffsetX); WriteI32(dst, ref p, b.HpBackgroundOffsetY);
        WriteI32(dst, ref p, b.HpOffsetX); WriteI32(dst, ref p, b.HpOffsetY);
        WriteI32(dst, ref p, b.HpFile); WriteI32(dst, ref p, b.HpStartIndex);
        WriteI32(dst, ref p, b.HpTextOffsetX); WriteI32(dst, ref p, b.HpTextOffsetY);
        dst[p++] = (byte)b.StandDrawMode; dst[p++] = (byte)b.StandEffectDrawMode;
        dst[p++] = (byte)b.ActionDrawMode; dst[p++] = (byte)b.ActionEffectDrawMode;
        WriteI32(dst, ref p, b.KeepPlayFile); WriteI32(dst, ref p, b.KeepPlayIndex);
        WriteI32(dst, ref p, b.KeepPlayCount); WriteI32(dst, ref p, b.KeepPlayTime);
        dst[p++] = b.KeepPlayBlendDraw ? (byte)1 : (byte)0;
        WriteI32(dst, ref p, b.KeepPlayOffsetX); WriteI32(dst, ref p, b.KeepPlayOffsetY);
        dst[p++] = (byte)b.DrawOrder;
    }

    private static void WriteAction(Span<byte> dst, ref int p, CustomNpcDirectionAction a)
    {
        // Delphi LongBool true is all bits set (-1), not Win32 BOOL's common 1 literal.
        BinaryPrimitives.WriteInt32LittleEndian(dst[p..], a.Enabled ? -1 : 0); p += 4;
        WriteU16(dst, ref p, a.StandFile); WriteI16(dst, ref p, a.StandIndex);
        WriteU16(dst, ref p, a.StandCount); WriteU16(dst, ref p, a.StandTime);
        WriteU16(dst, ref p, a.StandEffectFile); WriteI16(dst, ref p, a.StandEffectIndex);
        WriteU16(dst, ref p, a.ActionFile); WriteI16(dst, ref p, a.ActionIndex);
        WriteU16(dst, ref p, a.ActionCount); WriteU16(dst, ref p, a.ActionTime);
        WriteU16(dst, ref p, a.ActionEffectFile); WriteI16(dst, ref p, a.ActionEffectIndex);
    }

    public static byte[] BuildClientConfigRecords(IReadOnlyList<CustomNpcConfig> configs)
    {
        ArgumentNullException.ThrowIfNull(configs);
        byte[] payload = new byte[checked(configs.Count * PackedClientRecordSize)];
        int offset = 0;
        foreach (CustomNpcConfig config in configs)
        {
            EncodeClientConfigRecord(config.ToClientConfig()).CopyTo(payload, offset);
            offset += PackedClientRecordSize;
        }
        return payload;
    }

    public static byte[] BuildClientConfigFile(IReadOnlyList<CustomNpcConfig> configs)
    {
        ArgumentNullException.ThrowIfNull(configs);
        byte[] records = BuildClientConfigRecords(configs);
        byte[] file = new byte[28 + records.Length];
        ClientConfigFlag.ToByteArray().CopyTo(file, 0); // Windows TGUID byte order matches Guid.ToByteArray.
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(16), configs.Count);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(20), PackedClientRecordSize);
        records.CopyTo(file, 28);
        uint crc = CheckUnit.Crc32(file.AsSpan(28));
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(24), crc);
        return file;
    }

    public static void SaveCustomNpcClientConfigs(IReadOnlyList<CustomNpcConfig> configs, string fileName) =>
        File.WriteAllBytes(fileName, BuildClientConfigFile(configs));

    /// <summary>Compresses raw packed records using zlib; compressed bytes may differ from Delphi zlib 1.2.3.</summary>
    public static byte[] CompressClientConfigRecords(IReadOnlyList<CustomNpcConfig> configs)
    {
        byte[] raw = BuildClientConfigRecords(configs);
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(raw);
        return output.ToArray();
    }

    private static void WriteU16(Span<byte> dst, ref int p, ushort value) { BinaryPrimitives.WriteUInt16LittleEndian(dst[p..], value); p += 2; }
    private static void WriteI16(Span<byte> dst, ref int p, short value) { BinaryPrimitives.WriteInt16LittleEndian(dst[p..], value); p += 2; }
    private static void WriteI32(Span<byte> dst, ref int p, int value) { BinaryPrimitives.WriteInt32LittleEndian(dst[p..], value); p += 4; }
}

public sealed record CustomNpcClientConfig(ushort Appearance, ushort EnabledDirectionCount,
    CustomNpcBaseConfig BaseConfig, IReadOnlyList<CustomNpcDirectionAction> Actions);
