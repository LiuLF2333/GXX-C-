namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Delphi-compatible name handling used by uFrmCombatPowerAddVar.</summary>
public static class Wave8_037_CombatPowerVariableNamePolicy
{
    /// <summary>
    /// Matches SysUtils.Trim for this legacy Windows unit by stripping only
    /// leading and trailing UTF-16 code units at or below U+0020.
    /// </summary>
    public static string TrimSysUtils(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020') start++;
        while (end >= start && value[end] <= '\u0020') end--;
        return value.Substring(start, end - start + 1);
    }

    /// <summary>
    /// Mirrors CheckCombatPowerVarSupport after its caller has applied Trim.
    /// The legacy N$ fallback is unreachable because every N-prefixed name is
    /// already accepted by the first-character check.
    /// </summary>
    public static bool IsSupportedAfterTrim(string? trimmedName)
    {
        if (string.IsNullOrEmpty(trimmedName)) return false;
        char first = char.ToUpperInvariant(trimmedName[0]);
        return first is 'D' or 'M' or 'N' or 'U' or 'J';
    }

    public static string? ValidateAfterTrim(string? rawName)
    {
        string trimmed = TrimSysUtils(rawName);
        if (trimmed.Length == 0) return "变量名不能为空";
        if (!IsSupportedAfterTrim(trimmed)) return "不支持的变量";
        return null;
    }
}
