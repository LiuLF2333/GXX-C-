using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed first-pass port of uCustomMonsterUtils.pas. This unit owns the per-monster
/// INI settings and the client-configuration export envelope. Engine enums, packed
/// Grobal2 records, BufferCRC and g_Config are supplied by Delphi-owned units; the
/// contracts below keep those ABI dependencies explicit instead of guessing sizes.
/// </summary>
public enum MonsterClientActionType
{
    Stand, Walk, DefaultAttack, Struck, Die, StoneRevive,
    Attack1, Attack2, Attack3, Attack4, Attack5, Attack6
}

public enum MonsterType { Normal, StoneMode, DigUp }
public enum MoveOption { MoveNormal, NoMove, Protect }
public enum CustomOperateMode { Attack, Protect }
public enum CustomAttackMode { Near, Far }
public enum CustomDrawMode { Blend, Normal }
public enum CustomDirCount { Dir8, Dir16 }
public enum CustomDirCalcType { None, Normal, Center }
public enum CustomAttackTarget { Single, Group, Line, SwordWide, Dir8, Dir16 }
public enum CustomAttackPowerCalc { DC, MC, SC, FromJob }
public enum CustomDrawOrder { PriorSelf, PriorMagic }
public enum MonsterDrawOrder2 { Self_Eff1_Eff2, Eff1_Self_Eff2, Eff1_Eff2_Self }
public enum MonsterSoundType { Normal, DigUp, Attack, Struck, Die, Attack1, Attack2, Attack3, Attack4, Attack5, Attack6 }

public sealed class MonsterAdditionalDamageSetting
{
    public bool Checked { get; set; }
    public byte Rate { get; set; } = 3;
    public ushort Time { get; set; } = 3;
}

/// <summary>INI groups and keys are retained verbatim; Delphi's typed records are an integration layer.</summary>
public sealed class MonsterIniDocument
{
    private readonly Dictionary<string, Dictionary<string, string>> _sections =
        new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<string> Sections => _sections.Keys;

    public IEnumerable<KeyValuePair<string, string>> Entries(string section) =>
        _sections.TryGetValue(section, out var values) ? values : Array.Empty<KeyValuePair<string, string>>();

    public bool Contains(string section, string key) =>
        _sections.TryGetValue(section, out var values) && values.ContainsKey(key);

    public string ReadString(string section, string key, string fallback = "") =>
        _sections.TryGetValue(section, out var values) && values.TryGetValue(key, out var value) ? value : fallback;

    public int ReadInt32(string section, string key, int fallback = 0)
    {
        ReadOnlySpan<char> value = ReadString(section, key).AsSpan();
        int leadingWhitespace = 0;
        while (leadingWhitespace < value.Length && value[leadingWhitespace] <= '\u0020')
            leadingWhitespace++;
        value = value[leadingWhitespace..];
        if (value.Length == 0) return fallback;

        ReadOnlySpan<char> numericValue = value;
        bool negative = false;
        if (value[0] is '+' or '-')
        {
            negative = value[0] == '-';
            value = value[1..];
        }
        if (value.Length == 0) return fallback;

        ReadOnlySpan<char> hexadecimalDigits = default;
        if (value[0] == '$')
            hexadecimalDigits = value[1..];
        else if (value.Length > 1 && value[0] == '0' && value[1] is 'x' or 'X')
            hexadecimalDigits = value[2..];
        else if (value.Length > 1 && value[0] is 'x' or 'X')
            hexadecimalDigits = value[1..];

        if (!hexadecimalDigits.IsEmpty)
        {
            if (!uint.TryParse(hexadecimalDigits, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint bits))
                return fallback;

            int parsedHex = unchecked((int)bits);
            return negative ? unchecked(-parsedHex) : parsedHex;
        }

        if (int.TryParse(numericValue, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int parsed))
            return parsed;
        return fallback;
    }

    public bool ReadBoolean(string section, string key, bool fallback = false) =>
        ReadInt32(section, key, fallback ? 1 : 0) != 0;

    public void WriteString(string section, string key, string value)
    {
        if (!_sections.TryGetValue(section, out var values))
            _sections.Add(section, values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        values[key] = value;
    }

    public void WriteInt32(string section, string key, int value) =>
        WriteString(section, key, value.ToString(CultureInfo.InvariantCulture));

    public void WriteBoolean(string section, string key, bool value) => WriteString(section, key, value ? "1" : "0");

    public bool DeleteKey(string section, string key) =>
        _sections.TryGetValue(section, out var values) && values.Remove(key);

    public static MonsterIniDocument Load(string path, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        var document = new MonsterIniDocument();
        if (!File.Exists(path)) return document;

        string? section = null;
        foreach (var rawLine in File.ReadLines(path, encoding))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                section = line[1..^1].Trim();
                if (!document._sections.ContainsKey(section))
                    document._sections.Add(section, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
                continue;
            }

            if (section is null) continue;
            var separator = line.IndexOf('=');
            if (separator <= 0) continue;
            document.WriteString(section, line[..separator].Trim(), line[(separator + 1)..].Trim());
        }

        return document;
    }

    public void Save(string path, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        using var writer = new StreamWriter(path, append: false, encoding);
        foreach (var (section, entries) in _sections)
        {
            writer.Write('[');
            writer.Write(section);
            writer.WriteLine(']');
            foreach (var (key, value) in entries)
            {
                writer.Write(key);
                writer.Write('=');
                writer.WriteLine(value);
            }
            writer.WriteLine();
        }
    }
}

public interface IMonsterClientConfigCodec
{
    /// <summary>Writes the exact packed TClientCustomMonsterConfig layout from Grobal2.pas.</summary>
    void Write(BinaryWriter writer, CustomMonsterConfig config);
}

/// <summary>
/// Serializes the published packed Grobal2 TClientCustomMonsterConfig record
/// (1-byte enum/Boolean ordinals, little-endian integers and Delphi ShortString[30]).
/// Strings use a caller-selected legacy encoding, matching the original Delphi build.
/// </summary>
public sealed class MonsterClientConfigCodec : IMonsterClientConfigCodec
{
    private readonly Encoding _legacyEncoding;

    public MonsterClientConfigCodec(Encoding legacyEncoding) =>
        _legacyEncoding = legacyEncoding ?? throw new ArgumentNullException(nameof(legacyEncoding));

    public void Write(BinaryWriter writer, CustomMonsterConfig config)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(config);
        var data = config.Settings;
        writer.Write(config.MonsterAppr);

        var section = "ClientConfig";
        WriteEnum(writer, data, section, "DrawMode", 0, 1);
        WriteEnum(writer, data, section, "DrawMode2", 0, 1);
        WriteEnum(writer, data, section, "DrawOrder", 0, 2);
        WriteBool(writer, data, section, "DieNoCalcDir");
        foreach (var key in new[] { "HPBgOffsetX", "HPBgOffsetY", "HPOffsetX", "HPOffsetY", "HPFile", "HPStartIndex", "HPTextOffsetX", "HPTextOffsetY" })
            writer.Write(data.ReadInt32(section, key));

        foreach (var sound in CustomMonsterConfig.SoundNames)
            WriteShortString(writer, data.ReadString("ClientSounds", sound), 30);

        for (var action = 0; action < CustomMonsterConfig.ClientActionSections.Count; action++)
        {
            section = CustomMonsterConfig.ClientActionSections[action];
            writer.Write((byte)action);
            WriteInt16(writer, data, section, "ActionFile");
            WriteInt16(writer, data, section, "StartIndex");
            WriteUInt16(writer, data, section, "PlayCount");
            WriteUInt16(writer, data, section, "EmptyCount");
            WriteUInt16(writer, data, section, "PlayTime");
            WriteInt16(writer, data, section, "EffectFile");
            WriteInt16(writer, data, section, "EffectIndex");
            WriteInt16(writer, data, section, "EffectFile2");
            WriteInt16(writer, data, section, "EffectIndex2");
            WriteBool(writer, data, section, "CalcDir");
        }

        for (var index = 0; index < 6; index++)
            WriteAttackConfig(writer, data, "ClientAttack" + index.ToString(CultureInfo.InvariantCulture));
    }

    private void WriteAttackConfig(BinaryWriter writer, MonsterIniDocument data, string section)
    {
        WriteInt16(writer, data, section, "Fly_File");
        WriteInt16(writer, data, section, "Fly_StartIndex");
        WriteUInt16(writer, data, section, "Fly_PlayCount");
        WriteUInt16(writer, data, section, "Fly_EmptyCount");
        WriteUInt16(writer, data, section, "Fly_PlayTime");
        WriteEnum(writer, data, section, "Fly_DrawMode", 0, 1);
        WriteEnum(writer, data, section, "Fly_DirCount", 0, 1);
        WriteBool(writer, data, section, "Fly_CalcDir");
        WriteByte(writer, data, section, "Fly_LightRange");
        WriteInt16(writer, data, section, "FlyEff_File");
        WriteInt16(writer, data, section, "FlyEff_StartIndex");
        WriteEnum(writer, data, section, "FlyEff_DrawMode", 0, 1);
        WriteInt16(writer, data, section, "Self_File");
        WriteInt16(writer, data, section, "Self_StartIndex");
        WriteUInt16(writer, data, section, "Self_PlayCount");
        WriteUInt16(writer, data, section, "Self_EmptyCount");
        WriteUInt16(writer, data, section, "Self_PlayTime");
        WriteEnum(writer, data, section, "Self_DrawOrder", 0, 1);
        WriteEnum(writer, data, section, "Self_DrawMode", 0, 1);
        WriteEnum(writer, data, section, "Self_DirCalcType", 0, 2);
        WriteEnum(writer, data, section, "Self_DirCount", 0, 1);
        WriteBool(writer, data, section, "Self_PlayDelayAction");
        WriteByte(writer, data, section, "Self_LightRange");
        WriteInt16(writer, data, section, "SelfKeep_File");
        WriteInt16(writer, data, section, "SelfKeep_StartIndex");
        WriteInt16(writer, data, section, "SelfKeep_StartIndex2");
        WriteUInt16(writer, data, section, "SelfKeep_PlayCount");
        WriteUInt16(writer, data, section, "SelfKeep_PlayTime");
        WriteEnum(writer, data, section, "SelfKeep_DrawMode", 0, 1);
        WriteEnum(writer, data, section, "SelfKeep_DrawMode2", 0, 1);
        WriteEnum(writer, data, section, "SelfKeep_DrawOrder", 0, 1);
        WriteUInt16(writer, data, section, "SelfKeep_KeepTime");
        WriteInt16(writer, data, section, "Explosion_File");
        WriteInt16(writer, data, section, "Explosion_StartIndex");
        WriteInt16(writer, data, section, "Explosion_StartIndex2");
        WriteUInt16(writer, data, section, "Explosion_PlayCount");
        WriteEnum(writer, data, section, "Explosion_DrawMode", 0, 1);
        WriteEnum(writer, data, section, "Explosion_DrawMode2", 0, 1);
        WriteUInt16(writer, data, section, "Explosion_PlayTime");
        WriteBool(writer, data, section, "Explosion_LockDraw");
        WriteByte(writer, data, section, "Explosion_LightRange");
        WriteBool(writer, data, section, "Explosion_KeepPlay");
        WriteUInt16(writer, data, section, "Explosion_KeepTime");
        WriteByte(writer, data, section, "Explosion_KeepAttackRange");
        WriteBool(writer, data, section, "Explosion_KeepMultiPlay");
        WriteByte(writer, data, section, "Explosion_KeepAttackInterval");
        WriteByte(writer, data, section, "Explosion_KeepLightRange");
        WriteInt16(writer, data, section, "Target_File");
        WriteInt16(writer, data, section, "Target_StartIndex");
        WriteInt16(writer, data, section, "Target_StartIndex2");
        WriteUInt16(writer, data, section, "Target_PlayCount");
        WriteUInt16(writer, data, section, "Target_PlayTime");
        WriteEnum(writer, data, section, "Target_DrawMode", 0, 1);
        WriteEnum(writer, data, section, "Target_DrawMode2", 0, 1);
        WriteBool(writer, data, section, "Target_MultiPlay");
        WriteBool(writer, data, section, "Target_LockDraw");
        WriteByte(writer, data, section, "Target_LightRange");
        WriteBool(writer, data, section, "Target_KeepPlay");
        WriteUInt16(writer, data, section, "Target_KeepTime");
        WriteByte(writer, data, section, "Target_KeepAttackRange");
        WriteBool(writer, data, section, "Target_KeepMultiPlay");
        WriteByte(writer, data, section, "Target_KeepAttackInterval");
        WriteByte(writer, data, section, "Target_KeepLightRange");
    }

    private void WriteShortString(BinaryWriter writer, string value, int capacity)
    {
        var bytes = _legacyEncoding.GetBytes(value);
        var count = Math.Min(bytes.Length, capacity);
        writer.Write((byte)count);
        writer.Write(bytes, 0, count);
        for (var i = count; i < capacity; i++) writer.Write((byte)0);
    }

    private static void WriteBool(BinaryWriter writer, MonsterIniDocument data, string section, string key) =>
        writer.Write((byte)(data.ReadBoolean(section, key) ? 1 : 0));
    // The Delphi project compiles with range checking disabled. Assigning the INI
    // Int32 value into the packed Byte/SmallInt/Word record field keeps its low bits.
    private static void WriteByte(BinaryWriter writer, MonsterIniDocument data, string section, string key) =>
        writer.Write(unchecked((byte)data.ReadInt32(section, key)));
    private static void WriteInt16(BinaryWriter writer, MonsterIniDocument data, string section, string key) =>
        writer.Write(unchecked((short)data.ReadInt32(section, key)));
    private static void WriteUInt16(BinaryWriter writer, MonsterIniDocument data, string section, string key) =>
        writer.Write(unchecked((ushort)data.ReadInt32(section, key)));
    private static void WriteEnum(BinaryWriter writer, MonsterIniDocument data, string section, string key, int min, int max)
    {
        var value = data.ReadInt32(section, key);
        writer.Write((byte)(value >= min && value <= max ? value : min));
    }
}

public interface IMonsterLegacyBufferCrc
{
    uint Compute(ReadOnlySpan<byte> bytes);
}

/// <summary>The CheckCrc.pas reflected CRC-32 variant, including its project-specific seed.</summary>
public sealed class MonsterLegacyBufferCrc : IMonsterLegacyBufferCrc
{
    private static readonly uint[] Table = BuildTable();

    public uint Compute(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return 0;
        uint crc = 0xDBC66688;
        crc ^= uint.MaxValue;
        foreach (var value in bytes)
            crc = Table[(crc ^ value) & 0xFF] ^ (crc >> 8);
        return crc ^ uint.MaxValue;
    }

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            var value = index;
            for (var bit = 0; bit < 8; bit++)
                value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
            table[index] = value;
        }
        return table;
    }
}

public static class CustomMonsterConfigExport
{
    public static readonly Guid HeaderFlag = new("196BE159-E170-41DB-B2F0-35A1D2EBFA8B");

    /// <summary>
    /// Writes {GUID, Int32 count, UInt32 CRC32, packed records}, with the CRC covering
    /// only the record bytes. The Delphi ABI record serializer and BufferCRC algorithm
    /// must be injected from the migrated Grobal2/CheckUnit equivalents.
    /// </summary>
    public static void SaveClientConfigs(
        IReadOnlyList<CustomMonsterConfig> configs,
        string fileName,
        IMonsterClientConfigCodec codec,
        IMonsterLegacyBufferCrc crc)
    {
        ArgumentNullException.ThrowIfNull(configs);
        ArgumentNullException.ThrowIfNull(codec);
        ArgumentNullException.ThrowIfNull(crc);

        using var records = new MemoryStream();
        using (var recordWriter = new BinaryWriter(records, Encoding.UTF8, leaveOpen: true))
        {
            foreach (var config in configs) codec.Write(recordWriter, config);
        }

        var recordBytes = records.ToArray();
        using var output = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(output);
        writer.Write(HeaderFlag.ToByteArray());
        writer.Write(configs.Count);
        writer.Write(crc.Compute(recordBytes));
        writer.Write(recordBytes);
    }

    public static void SaveClientConfigs(
        IReadOnlyList<CustomMonsterConfig> configs,
        string fileName,
        Encoding legacyEncoding) =>
        SaveClientConfigs(configs, fileName, new MonsterClientConfigCodec(legacyEncoding), new MonsterLegacyBufferCrc());
}

public sealed class CustomMonsterConfig
{
    private bool _isChanged;

    public string MonsterName { get; }
    public ushort MonsterRace { get; }
    public ushort MonsterAppr { get; }
    public MonsterIniDocument Settings { get; private set; }
    public bool IsChanged => _isChanged;

    public static IReadOnlyList<string> ClientActionSections { get; } = new[]
    {
        "ActStand", "ActWalk", "ActDefAttack", "ActStruck", "ActDie", "ActStoneMode",
        "ActAttack1", "ActAttack2", "ActAttack3", "ActAttack4", "ActAttack5", "ActAttack6"
    };

    public static IReadOnlyList<string> SoundNames { get; } = new[]
    {
        "Normal", "DigUP", "Attack", "Struck", "Die", "Attack1", "Attack2", "Attack3", "Attack4", "Attack5", "Attack6"
    };

    public static IReadOnlyList<string> ClientActionNames { get; } = new[]
    {
        "站", "走", "默认攻击", "被攻击", "死亡", "石化苏醒", "攻击1", "攻击2", "攻击3", "攻击4", "攻击5", "攻击6"
    };

    public static IReadOnlyList<string> MonsterTypeNames { get; } = new[] { "普通怪物", "石化怪物", "苏醒怪物" };
    public static IReadOnlyList<string> MoveOptionNames { get; } = new[] { "自由移动", "不可移动", "守护区域" };
    public static IReadOnlyList<string> DrawOrderNames { get; } = new[] { "自身→特效1→特效2", "特效1→自身→特效2", "特效1→特效2→自身" };

    public CustomMonsterConfig(string monsterName, ushort monsterRace, ushort monsterAppr)
    {
        MonsterName = monsterName ?? throw new ArgumentNullException(nameof(monsterName));
        MonsterRace = monsterRace;
        MonsterAppr = monsterAppr;
        Settings = CreateDefaults();
    }

    public void SetChanged(bool value = true) => _isChanged = value;

    public void LoadFromIniFile(string directory, Encoding legacyEncoding)
    {
        ArgumentNullException.ThrowIfNull(directory);
        _isChanged = false;
        var path = Path.Combine(directory, MonsterName + ".ini");
        if (!File.Exists(path)) return;

        var loaded = MonsterIniDocument.Load(path, legacyEncoding);
        var defaults = CreateDefaults();
        foreach (var section in defaults.Sections)
        foreach (var (key, defaultValue) in defaults.Entries(section))
            if (!loaded.Contains(section, key)) loaded.WriteString(section, key, defaultValue);

        // Compatibility with the retired Self_AttackDirType / Self_AttackDir keys.
        for (var index = 0; index < 6; index++)
        {
            var section = "ClientAttack" + index.ToString(CultureInfo.InvariantCulture);
            if (!loaded.Contains(section, "Self_AttackDirType") || !loaded.ReadBoolean(section, "Self_AttackDirType"))
                continue;
            loaded.WriteInt32(section, "Self_DirCalcType", (int)CustomDirCalcType.Center);
            var directionCount = loaded.ReadInt32(section, "Self_AttackDir", -1);
            if (directionCount is >= 0 and <= 1) loaded.WriteInt32(section, "Self_DirCount", directionCount);
        }
        Settings = loaded;
    }

    public void SaveToIniFile(string directory, Encoding legacyEncoding)
    {
        ArgumentNullException.ThrowIfNull(directory);
        Directory.CreateDirectory(directory);
        for (var index = 0; index < 6; index++)
        {
            var section = "ClientAttack" + index.ToString(CultureInfo.InvariantCulture);
            Settings.DeleteKey(section, "Self_AttackDir");
            Settings.DeleteKey(section, "Self_AttackDirType");
        }
        Settings.Save(Path.Combine(directory, MonsterName + ".ini"), legacyEncoding);
        _isChanged = false;
    }

    private static MonsterIniDocument CreateDefaults()
    {
        // Core defaults taken from TCustomMonsterConfig.Create. Fields absent here are
        // read with their record's zero-initialized default by the host adapter.
        var settings = new MonsterIniDocument();
        void I(string section, string key, int value) => settings.WriteInt32(section, key, value);
        void B(string section, string key, bool value) => settings.WriteBoolean(section, key, value);
        void S(string section, string key, string value) => settings.WriteString(section, key, value);

        I("ClientConfig", "DrawMode", (int)CustomDrawMode.Blend);
        I("ClientConfig", "DrawMode2", (int)CustomDrawMode.Blend);
        I("ClientConfig", "DrawOrder", (int)MonsterDrawOrder2.Self_Eff1_Eff2);
        B("ClientConfig", "DieNoCalcDir", false);
        foreach (var key in new[] { "HPBgOffsetX", "HPBgOffsetY", "HPOffsetX", "HPOffsetY", "HPTextOffsetX", "HPTextOffsetY" }) I("ClientConfig", key, 0);
        I("ClientConfig", "HPFile", -1);
        I("ClientConfig", "HPStartIndex", -1);
        foreach (var sound in SoundNames) S("ClientSounds", sound, string.Empty);

        I("ServerConfig", "ViewRange", 8);
        I("ServerConfig", "MonsterType", (int)MonsterType.Normal);
        I("ServerConfig", "MoveOption", (int)MoveOption.MoveNormal);
        I("ServerConfig", "ProtectRange", 0);
        I("ServerConfig", "MinAttackNearRange", 1);
        I("ServerConfig", "LightRange", 0);
        B("ServerConfig", "NoAttack", false);

        for (var action = 0; action < ClientActionSections.Count; action++)
        {
            var section = ClientActionSections[action];
            I(section, "ActionFile", -1); I(section, "StartIndex", -1);
            I(section, "PlayCount", 0); I(section, "EmptyCount", 0); I(section, "PlayTime", 100);
            I(section, "EffectFile", -1); I(section, "EffectIndex", -1);
            I(section, "EffectFile2", -1); I(section, "EffectIndex2", -1);
            B(section, "CalcDir", true);
        }

        for (var index = 0; index < 6; index++)
        {
            var server = "ServerAttack" + index.ToString(CultureInfo.InvariantCulture);
            B(server, "AttackEnabled", false); I(server, "OperateMode", (int)CustomOperateMode.Attack);
            B(server, "AttackSelfDie", false); I(server, "AttackDelayTime", 400); I(server, "AttackHPPercent", 101);
            I(server, "AttackRate", 100); I(server, "AttackTargetCount", 0); I(server, "AttackMode", (int)CustomAttackMode.Near);
            I(server, "AttackTarget", (int)CustomAttackTarget.Single); I(server, "AttackPowerCalc", (int)CustomAttackPowerCalc.DC);
            I(server, "AttackPowerRate", 100); B(server, "AttackTeleportAttack", false);
            I(server, "AttackTeleportTargetDistance", 5); I(server, "AttackTeleportDistance", 4); I(server, "AttackTeleportRate", 0);
            B(server, "AttackTeleportRush", false); B(server, "AttackIgnoreDefence", false);
            I(server, "AttackNearRange", 1); I(server, "AttackGroupRange", 2); B(server, "NearAttackTargetCenter", false);
            I(server, "AttackPowerInc", 0); B(server, "MoveTarget", false); I(server, "MoveTargetRate", 0); B(server, "MoveTargetHighLevel", false);

            var additional = "Additionals" + index.ToString(CultureInfo.InvariantCulture);
            for (var item = 0; item < 12; item++)
            {
                B(additional, "Checked" + item.ToString(CultureInfo.InvariantCulture), false);
                I(additional, "Rate" + item.ToString(CultureInfo.InvariantCulture), 3);
                I(additional, "Time" + item.ToString(CultureInfo.InvariantCulture), 3);
            }
            I(additional, "HP0", 3); B(additional, "HighLevel4", false); I(additional, "AdditionalImprisonRange", 3);

            var call = "CallMonster" + index.ToString(CultureInfo.InvariantCulture);
            B(call, "EnabledCallMonster", false); I(call, "CallMonstersRate", 0);
            for (var item = 0; item < 4; item++)
            {
                S(call, "MonsterName" + item.ToString(CultureInfo.InvariantCulture), string.Empty);
                I(call, "MonsterNum" + item.ToString(CultureInfo.InvariantCulture), 0);
            }

            var protect = "Protect" + index.ToString(CultureInfo.InvariantCulture);
            foreach (var stat in new[] { "HP", "Defence", "MagDefence", "DC", "MC", "SC" })
            {
                B(protect, "ProtectAdd" + stat, false);
                I(protect, "ProtectAdd" + stat + "Rate", 0);
                I(protect, "ProtectAdd" + stat + "Percent", stat == "HP" ? 50 : stat.EndsWith("Defence", StringComparison.Ordinal) ? 100 : 10);
                if (stat != "HP") I(protect, "ProtectAdd" + stat + "Time", stat.EndsWith("Defence", StringComparison.Ordinal) ? 60 : 10);
            }
            I(protect, "ProtectTargetRange", 3); I(protect, "ProtectSelfRate", 50);
        }

        // Client attack effect defaults use the same names consumed by the source INI.
        for (var index = 0; index < 6; index++)
        {
            var section = "ClientAttack" + index.ToString(CultureInfo.InvariantCulture);
            foreach (var key in new[] { "Fly_File", "Fly_StartIndex", "FlyEff_File", "FlyEff_StartIndex", "Self_File", "Self_StartIndex", "SelfKeep_File", "SelfKeep_StartIndex2", "Explosion_File", "Explosion_StartIndex", "Explosion_StartIndex2", "Target_File", "Target_StartIndex", "Target_StartIndex2" }) I(section, key, -1);
            I(section, "SelfKeep_StartIndex", 0);
            foreach (var key in new[] { "Fly_PlayCount", "Fly_EmptyCount", "Self_PlayCount", "Self_EmptyCount", "SelfKeep_PlayCount", "SelfKeep_PlayTime", "SelfKeep_KeepTime", "Explosion_PlayCount", "Target_PlayCount" }) I(section, key, 0);
            I(section, "Explosion_KeepTime", 30); I(section, "Target_KeepTime", 30);
            foreach (var key in new[] { "Fly_PlayTime", "Self_PlayTime", "Explosion_PlayTime", "Target_PlayTime" }) I(section, key, 100);
            foreach (var key in new[] { "Fly_DrawMode", "FlyEff_DrawMode", "Self_DrawMode", "SelfKeep_DrawMode", "SelfKeep_DrawMode2", "Explosion_DrawMode", "Explosion_DrawMode2", "Target_DrawMode", "Target_DrawMode2" }) I(section, key, (int)CustomDrawMode.Blend);
            foreach (var key in new[] { "Fly_DirCount", "Self_DirCount" }) I(section, key, (int)CustomDirCount.Dir8);
            foreach (var key in new[] { "Fly_LightRange", "Self_LightRange", "Explosion_LightRange", "Target_LightRange", "Explosion_KeepLightRange", "Target_KeepLightRange" }) I(section, key, 0);
            B(section, "Fly_CalcDir", true);
            foreach (var key in new[] { "Self_PlayDelayAction", "Explosion_LockDraw", "Target_MultiPlay", "Target_LockDraw", "Explosion_KeepPlay", "Explosion_KeepMultiPlay", "Target_KeepPlay", "Target_KeepMultiPlay" }) B(section, key, false);
            I(section, "Self_DrawOrder", (int)CustomDrawOrder.PriorSelf); I(section, "Self_DirCalcType", (int)CustomDirCalcType.None);
            I(section, "SelfKeep_DrawOrder", (int)CustomDrawOrder.PriorSelf);
            foreach (var key in new[] { "Explosion_KeepAttackRange", "Target_KeepAttackRange" }) I(section, key, 0);
            foreach (var key in new[] { "Explosion_KeepAttackInterval", "Target_KeepAttackInterval" }) I(section, key, 5);
        }

        return settings;
    }
}
