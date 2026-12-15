// Recovered save-page slice from M2Engine/Forms/ConfigClient.pas.
// ButtonPrguseSaveClick is already covered by Forms/ConfigClient.cs; this file covers the
// distinct, previously uncovered btnArrBtnSettingClick handler at source line 4030.
using System.Buffers.Binary;
using System.Globalization;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Live projection of one packed TArrButtonGroupConfig. The Delphi enums occupy one byte
/// each; retaining byte ordinals also preserves unchecked values assigned by its combo boxes.
/// This object remains mutable because the source reads the live global configuration.
/// </summary>
public sealed class ConfigClientArrayButtonGroup
{
    public byte HorizontalAlignment { get; set; }
    public byte VerticalAlignment { get; set; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public int NextOffsetX { get; set; }
    public int NextOffsetY { get; set; }
}

/// <summary>INI and the two state assignments made by btnArrBtnSettingClick.</summary>
public interface IConfigClientArrayButtonSaveHost
{
    void WriteInteger(string section, string key, int value);
    uint ArrayButtonConfigCrc { set; }
    bool ArrayButtonSettingEnabled { set; }
}

/// <summary>
/// Exact ordered persistence from TFrmConfigClient.btnArrBtnSettingClick. The program-use,
/// auxiliary and hint-window page mappings belong to earlier slices. This save event writes
/// only the ArrButton section, replaces its CRC, and disables only its own save button.
/// </summary>
public static class ConfigClientProgramUseSave
{
    public const int GroupCount = 7; // TArrButtonConfig = array[0..6]
    public const int PackedGroupSize = 18; // two byte enums and four little-endian Integers
    public const int PackedConfigSize = GroupCount * PackedGroupSize;

    public static void SaveArrayButtonLayout(IConfigClientArrayButtonSaveHost host,
        IReadOnlyList<ConfigClientArrayButtonGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(host);
        ValidateGroups(groups);

        for (int i = 0; i < GroupCount; i++)
        {
            // Read each live field only when its matching INI call is made, in source order.
            ConfigClientArrayButtonGroup group = groups[i];
            string suffix = i.ToString(CultureInfo.InvariantCulture);
            host.WriteInteger("ArrButton", "HorzAlign" + suffix, group.HorizontalAlignment);
            host.WriteInteger("ArrButton", "OffsetX" + suffix, group.OffsetX);
            host.WriteInteger("ArrButton", "VertAlign" + suffix, group.VerticalAlignment);
            host.WriteInteger("ArrButton", "OffsetY" + suffix, group.OffsetY);
            host.WriteInteger("ArrButton", "NextOffsetX" + suffix, group.NextOffsetX);
            host.WriteInteger("ArrButton", "NextOffsetY" + suffix, group.NextOffsetY);
        }

        // The CRC is calculated after all writes over the packed global array, with the
        // existing CheckUnit implementation of Delphi BufferCrc's custom seed/table.
        byte[] packedConfig = SerializeArrayButtonConfig(groups);
        host.ArrayButtonConfigCrc = CheckUnit.BufferCrc(packedConfig, packedConfig.Length);
        host.ArrayButtonSettingEnabled = false;
    }

    /// <summary>Explicit packed-record representation used by the source BufferCrc call.</summary>
    public static byte[] SerializeArrayButtonConfig(IReadOnlyList<ConfigClientArrayButtonGroup> groups)
    {
        ValidateGroups(groups);
        byte[] packedConfig = new byte[PackedConfigSize];
        for (int i = 0; i < GroupCount; i++)
        {
            ConfigClientArrayButtonGroup group = groups[i];
            Span<byte> record = packedConfig.AsSpan(i * PackedGroupSize, PackedGroupSize);
            record[0] = group.HorizontalAlignment;
            record[1] = group.VerticalAlignment;
            BinaryPrimitives.WriteInt32LittleEndian(record[2..6], group.OffsetX);
            BinaryPrimitives.WriteInt32LittleEndian(record[6..10], group.OffsetY);
            BinaryPrimitives.WriteInt32LittleEndian(record[10..14], group.NextOffsetX);
            BinaryPrimitives.WriteInt32LittleEndian(record[14..18], group.NextOffsetY);
        }
        return packedConfig;
    }

    private static void ValidateGroups(IReadOnlyList<ConfigClientArrayButtonGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        if (groups.Count != GroupCount)
            throw new ArgumentException("TArrButtonConfig contains exactly seven groups (indexes 0 through 6).", nameof(groups));
        for (int i = 0; i < groups.Count; i++)
            if (groups[i] is null)
                throw new ArgumentException("An array-button group cannot be null.", nameof(groups));
    }
}
