namespace GameOfGeeM2.CSharp.LogDataServer.RecoveredSlices;

/// <summary>Path helpers recovered from LogDataServer/LogManage.pas.</summary>
public static class LogManagePathPolicy
{
    /// <summary>
    /// Ports LastDirectoryName exactly: remove at most one trailing Windows
    /// backslash, then return the suffix after the last remaining backslash.
    /// A path without a backslash returns an empty string; forward slashes are
    /// deliberately not treated as separators by the Delphi source routine.
    /// </summary>
    public static string LastDirectoryName(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);

        if (directory.Length > 0 && directory[^1] == '\\')
            directory = directory[..^1];

        for (int index = directory.Length - 1; index >= 0; index--)
        {
            if (directory[index] == '\\')
                return directory[(index + 1)..];
        }

        return string.Empty;
    }
}
