namespace GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

/// <summary>
/// Delphi-compatible input boundary for TFrmFindUserId's search handlers.
/// SysUtils.Trim removes UTF-16 code units through U+0020, not every Unicode
/// whitespace character recognized by .NET String.Trim.
/// </summary>
public static class Wave9_018_FindAccountInputPolicy
{
    public static string TrimAccount(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }

    /// <summary>Button search leaves old rows intact when the trimmed prefix is empty.</summary>
    public static void SearchPrefix(
        string? input,
        Action clearRows,
        Func<string, IEnumerable<object>> find,
        Action<object> addRow,
        Action<string> reportError)
    {
        ArgumentNullException.ThrowIfNull(clearRows);
        ArgumentNullException.ThrowIfNull(find);
        ArgumentNullException.ThrowIfNull(addRow);
        ArgumentNullException.ThrowIfNull(reportError);

        string account = TrimAccount(input);
        if (account.Length == 0) return;

        clearRows();
        try
        {
            foreach (object row in find(account)) addRow(row);
        }
        catch
        {
            reportError("TFrmFindUserId.BtnFindAllClick");
        }
    }

    /// <summary>Enter lookup clears rows before exact lookup and has no outer catch.</summary>
    public static void SearchExact(
        bool enterPressed,
        string? input,
        Action clearRows,
        Action<string> findExact)
    {
        ArgumentNullException.ThrowIfNull(clearRows);
        ArgumentNullException.ThrowIfNull(findExact);
        if (!enterPressed) return;

        string account = TrimAccount(input);
        clearRows();
        findExact(account);
    }
}
