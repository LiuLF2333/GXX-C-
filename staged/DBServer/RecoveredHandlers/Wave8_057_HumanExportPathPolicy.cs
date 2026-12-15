namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>Delphi SysUtils ExtractFileExt/ChangeFileExt behavior for the Windows export handler.</summary>
public static class HumanExportPathPolicy
{
    public static string NormalizeTextFileName(string selectedPath)
    {
        ArgumentNullException.ThrowIfNull(selectedPath);
        return string.Equals(ExtractFileExtension(selectedPath), ".txt", StringComparison.Ordinal)
            ? selectedPath
            : ChangeFileExtension(selectedPath, ".txt");
    }

    public static string ExtractFileExtension(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        var delimiter = LastDelimiter(fileName);
        if (delimiter < 0 || fileName[delimiter] != '.')
        {
            return string.Empty;
        }

        // Delphi's ExtractFileExt returns the whole filename when the dot is at index zero.
        return delimiter == 0 ? fileName : fileName[(delimiter + 1)..];
    }

    public static string ChangeFileExtension(string fileName, string extension)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(extension);
        var delimiter = LastDelimiter(fileName);
        return delimiter < 0 || fileName[delimiter] != '.'
            ? fileName + extension
            : fileName[..delimiter] + extension;
    }

    private static int LastDelimiter(string fileName)
    {
        // System.SysUtils uses LastDelimiter(['.', PathDelim, DriveDelim]); on Windows
        // PathDelim is '\\' and DriveDelim is ':'.
        return Math.Max(fileName.LastIndexOf('.'), Math.Max(fileName.LastIndexOf('\\'), fileName.LastIndexOf(':')));
    }
}
