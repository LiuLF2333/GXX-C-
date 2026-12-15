namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Windows SysUtils path parsing primitives used by Client-HGE SDK.pas. These intentionally
/// model Delphi's delimiter-based routines instead of relying on host Path.GetExtension,
/// whose treatment of dotfiles differs from Delphi's ExtractFileExt.
/// </summary>
public static class ClientSdkPathHelpers
{
    public static string ExtractFilePath(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        int delimiter = LastPathDelimiter(fileName);
        return delimiter < 0 ? string.Empty : fileName[..(delimiter + 1)];
    }

    public static string ExtractFileDir(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        int delimiter = LastPathDelimiter(fileName);
        if (delimiter < 0) return string.Empty;
        // A drive delimiter is part of the directory component in a drive-relative path.
        return fileName[delimiter] == ':' ? fileName[..(delimiter + 1)] : fileName[..delimiter];
    }

    public static string ExtractFileName(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        int delimiter = LastPathDelimiter(fileName);
        return delimiter < 0 ? fileName : fileName[(delimiter + 1)..];
    }

    public static string ExtractFileExt(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        string baseName = ExtractFileName(fileName);
        int dot = baseName.LastIndexOf('.');
        if (dot < 0) return string.Empty;
        // SysUtils.ExtractFileExt returns a dotfile as a whole filename (e.g. .ui).
        return dot == 0 ? baseName : baseName[dot..];
    }

    public static string ChangeFileExt(string fileName, string extension)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(extension);
        int delimiter = LastPathDelimiter(fileName);
        int dot = fileName.LastIndexOf('.');
        return dot > delimiter ? fileName[..dot] + extension : fileName + extension;
    }

    public static string IncludeTrailingPathDelimiter(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        // Windows Delphi SysUtils uses PathDelim ('\\') for IsPathDelimiter;
        // a forward slash in a legacy string is therefore not a trailing path
        // delimiter and receives the normal backslash suffix.
        return path.EndsWith('\\') ? path : path + "\\";
    }

    private static int LastPathDelimiter(string value) =>
        Math.Max(value.LastIndexOf('\\'), value.LastIndexOf(':'));
}
