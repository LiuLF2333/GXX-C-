using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Host boundary for the GameConfig SoftVersionDate setup-key path.</summary>
public interface ISoftVersionDateConfigHost
{
    int DefaultSoftVersionDate { get; }
    int SoftVersionDate { get; }
    int ReadInteger(string section, string key, int defaultValue);
    void WriteInteger(string section, string key, int value);
    void SetSoftVersionDate(int value);
    void ShowError(string message, string caption);
    void FocusSoftVersionDateEditor();
}

/// <summary>
/// Exact Setup/SoftVersionDate behavior shared by TfrmGameConfig.Open and
/// ButtonGeneralSaveClick. Other general-page settings are outside this slice.
/// </summary>
public static class GameConfigSoftVersionDatePolicy
{
    public const string Section = "Setup";
    public const string Key = "SoftVersionDate";

    /// <summary>
    /// Mirrors Open's three operations: probe with -1; write the configured global
    /// default for any negative/missing value; then read again with that default.
    /// A nonnegative persisted value is left untouched and assigned to the host.
    /// </summary>
    public static int Load(ISoftVersionDateConfigHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        int probe = host.ReadInteger(Section, Key, -1);
        if (probe < 0)
            host.WriteInteger(Section, Key, host.DefaultSoftVersionDate);

        int loaded = host.ReadInteger(Section, Key, host.DefaultSoftVersionDate);
        host.SetSoftVersionDate(loaded);
        return loaded;
    }

    /// <summary>
    /// Mirrors the first part of ButtonGeneralSaveClick. Invalid or negative text
    /// reports the original error and focuses the editor; it performs no assignment
    /// or INI write. On success it assigns the global value before writing the key.
    /// </summary>
    public static bool TrySaveEditorText(string? editorText, ISoftVersionDateConfigHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        int parsed = ParseDelphiIntegerDef(editorText, -1);
        if (parsed < 0)
        {
            host.ShowError("客户端版号设置错误！", "错误信息");
            host.FocusSoftVersionDateEditor();
            return false;
        }

        host.SetSoftVersionDate(parsed);
        host.WriteInteger(Section, Key, host.SoftVersionDate);
        return true;
    }

    /// <summary>
    /// Relevant StrToIntDef subset: trims surrounding whitespace, accepts signed
    /// decimal and Delphi '$' hexadecimal integers, and returns the supplied default
    /// for empty, malformed, or Int32-overflow input.
    /// </summary>
    public static int ParseDelphiIntegerDef(string? text, int defaultValue)
    {
        string value = (text ?? string.Empty).Trim();
        if (value.Length == 0) return defaultValue;

        bool negative = false;
        if (value[0] is '+' or '-')
        {
            negative = value[0] == '-';
            value = value[1..];
            if (value.Length == 0) return defaultValue;
        }

        if (value[0] == '$')
        {
            string digits = value[1..];
            if (digits.Length == 0 || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint raw))
                return defaultValue;
            if (negative)
            {
                if (raw > 0x80000000U) return defaultValue;
                return raw == 0x80000000U ? int.MinValue : -(int)raw;
            }
            return unchecked((int)raw);
        }

        if (!int.TryParse((negative ? "-" : string.Empty) + value,
                NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int parsed))
            return defaultValue;
        return parsed;
    }
}
