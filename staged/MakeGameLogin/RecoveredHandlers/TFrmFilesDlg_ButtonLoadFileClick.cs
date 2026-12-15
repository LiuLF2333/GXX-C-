using System.Globalization;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

public enum ClientDirectoryBrowseOptions
{
    NewUi = 0x01,
    ShowEdit = 0x10,
    NewFolder = 0x40
}

public enum ClientFileMemo
{
    Wil,
    Wzl,
    ResourcesData,
    ResourcesMap,
    ResourcesWav
}

public sealed record ClientFileSystemEntry(string Name, bool IsDirectory);

/// <summary>
/// Filesystem boundary corresponding to FindFirst/FindNext. Return null when
/// FindFirst fails; otherwise preserve native enumeration order and entry names.
/// </summary>
public interface IClientFileSystem
{
    char DirectorySeparatorChar { get; }
    IReadOnlyList<ClientFileSystemEntry>? EnumerateEntries(string directory);
}

/// <summary>Filesystem adapter for the original recursive and nonrecursive scans.</summary>
public sealed class WindowsClientFileSystem : IClientFileSystem
{
    public char DirectorySeparatorChar => '\\';

    public IReadOnlyList<ClientFileSystemEntry>? EnumerateEntries(string directory)
    {
        try
        {
            var entries = new List<ClientFileSystemEntry>();
            foreach (var path in Directory.EnumerateFileSystemEntries(directory, "*.*", SearchOption.TopDirectoryOnly))
            {
                var attributes = File.GetAttributes(path);
                entries.Add(new ClientFileSystemEntry(Path.GetFileName(path),
                    (attributes & FileAttributes.Directory) != 0));
            }
            return entries;
        }
        catch (DirectoryNotFoundException) { return null; }
        catch (FileNotFoundException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (IOException) { return null; }
        catch (ArgumentException) { return null; }
        catch (NotSupportedException) { return null; }
    }
}

/// <summary>Semantics needed from SysUtils.FastPosNoCase and CompareText.</summary>
public interface IFilesConfigTextSemantics
{
    int IndexOfIgnoreCase(string source, string value);
    bool EqualsIgnoreCase(string left, string right);
}

public sealed class CurrentCultureFilesConfigTextSemantics : IFilesConfigTextSemantics
{
    private readonly CompareInfo _compareInfo;

    public CurrentCultureFilesConfigTextSemantics(CultureInfo? culture = null) =>
        _compareInfo = (culture ?? CultureInfo.CurrentCulture).CompareInfo;

    public int IndexOfIgnoreCase(string source, string value) =>
        _compareInfo.IndexOf(source, value, CompareOptions.IgnoreCase);

    public bool EqualsIgnoreCase(string left, string right) =>
        _compareInfo.Compare(left, right, CompareOptions.IgnoreCase) == 0;
}

/// <summary>Dialog and memo operations belonging to TFrmFilesDlg.</summary>
public interface ITFrmFilesDlgLoadControls
{
    IntPtr OwnerWindowHandle { get; }
    bool SelectDirectory(string caption, string initialDirectory, int optionsFlags,
        IntPtr ownerWindowHandle, out string selectedDirectory);
    void ClearMemo(ClientFileMemo memo);
    void AddMemoLines(ClientFileMemo memo, IReadOnlyList<string> lines);
    void SaveExtraConfig();
}

/// <summary>Host adapter for the shared six client file lists and resource folder name.</summary>
public interface ITFrmFilesDlgLoadHost
{
    string ResourcesDirectoryName { get; }
    IClientFileSystem FileSystem { get; }
    IFilesConfigTextSemantics TextSemantics { get; }
    ITFrmFilesDlgLoadControls Controls { get; }
    IList<string> ClientFileList(int index);
}

/// <summary>
/// Port of FilesConfig.TFrmFilesDlg.ButtonLoadFileClick. It scans the eight
/// source directories in order, leaves the legacy double-directory .WIL/.WZL
/// pruning expressions intact, refreshes five memos, and calls SaveExtraConfig.
/// </summary>
public static class TFrmFilesDlg_ButtonLoadFileClick
{
    public const string DirectoryDialogCaption = "请选择传奇完整客户端目录";
    public const int BrowseDialogOptions = (int)(ClientDirectoryBrowseOptions.NewUi |
        ClientDirectoryBrowseOptions.ShowEdit | ClientDirectoryBrowseOptions.NewFolder); // 0x51

    private static readonly string[] ResourceExtensions = [".PAK", ".WIL", ".WZL", ".WIX", ".WZX", ".WIS"];

    public static void Execute(ITFrmFilesDlgLoadHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(host.FileSystem);
        ArgumentNullException.ThrowIfNull(host.TextSemantics);
        ArgumentNullException.ThrowIfNull(host.Controls);

        if (!host.Controls.SelectDirectory(DirectoryDialogCaption, string.Empty,
                BrowseDialogOptions, host.Controls.OwnerWindowHandle, out var selectedDirectory))
            return;

        var clientDirectory = IncludeTrailingPathDelimiter(selectedDirectory, host.FileSystem.DirectorySeparatorChar);
        for (var i = 0; i <= 5; i++) host.ClientFileList(i).Clear();

        // Keep the call order, recursion flags, and category numbers from the Delphi handler.
        CollectClientFiles(host, clientDirectory + "Data\\", recurse: false, kind: 1);
        CollectClientFiles(host, clientDirectory + host.ResourcesDirectoryName + "\\Graphics\\", recurse: true, kind: 1);
        CollectClientFiles(host, clientDirectory + host.ResourcesDirectoryName + "\\Graphics\\", recurse: true, kind: 2);
        CollectClientFiles(host, clientDirectory + "Data\\", recurse: false, kind: 2);
        CollectClientFiles(host, clientDirectory + host.ResourcesDirectoryName + "\\Data\\", recurse: false, kind: 2);
        CollectClientFiles(host, clientDirectory + host.ResourcesDirectoryName + "\\Data\\", recurse: true, kind: 3);
        CollectClientFiles(host, clientDirectory + host.ResourcesDirectoryName + "\\Map\\", recurse: true, kind: 4);
        CollectClientFiles(host, clientDirectory + host.ResourcesDirectoryName + "\\Wav\\", recurse: true, kind: 5);

        PruneWilWzlAgainstPakList(host, clientDirectory);

        RefreshMemo(host, ClientFileMemo.Wil, 0);
        RefreshMemo(host, ClientFileMemo.Wzl, 1);
        RefreshMemo(host, ClientFileMemo.ResourcesData, 3);
        RefreshMemo(host, ClientFileMemo.ResourcesMap, 4);
        RefreshMemo(host, ClientFileMemo.ResourcesWav, 5);
        host.Controls.SaveExtraConfig();
    }

    private static void CollectClientFiles(ITFrmFilesDlgLoadHost host, string path, bool recurse, int kind)
    {
        if (path.Length == 0) return;
        var basePath = IncludeTrailingPathDelimiter(path, host.FileSystem.DirectorySeparatorChar);
        var entries = host.FileSystem.EnumerateEntries(basePath);
        if (entries is null) return;

        foreach (var entry in entries)
        {
            if (entry.IsDirectory)
            {
                if (recurse && entry.Name is not "." and not "..")
                    CollectClientFiles(host, basePath + entry.Name, recurse, kind);
                continue;
            }

            if (entry.Name is "." or "..") continue;
            var fullPath = basePath + entry.Name;
            var extension = GetExtension(fullPath).ToUpperInvariant();
            switch (kind)
            {
                case 1:
                    if (extension == ".WIL") host.ClientFileList(0).Add(fullPath);
                    else if (extension == ".WZL") host.ClientFileList(1).Add(fullPath);
                    break;
                case 2:
                    if (extension == ".PAK") host.ClientFileList(2).Add(fullPath);
                    break;
                case 3:
                case 4:
                case 5:
                    if (!ResourceExtensions.Contains(extension, StringComparer.Ordinal))
                        host.ClientFileList(kind).Add(fullPath);
                    break;
            }
        }
    }

    private static void PruneWilWzlAgainstPakList(ITFrmFilesDlgLoadHost host, string clientDirectory)
    {
        var pakList = host.ClientFileList(2);
        for (var i = 0; i < pakList.Count; i++)
        {
            var line = pakList[i];
            var part1 = line;
            var part2 = string.Empty;
            var separator = line.IndexOf('|');
            if (separator >= 0)
            {
                part1 = line[..separator];
                part2 = line[(separator + 1)..];
            }
            _ = part2; // Delphi splits and retains this local but does not use it in this section.

            var resourcePattern = "\\" + host.ResourcesDirectoryName + "\\";
            var matchIndex = host.TextSemantics.IndexOfIgnoreCase(part1, resourcePattern);
            if (matchIndex < 0) continue;

            // Exact 1-based Copy arithmetic from the source, expressed with 0-based strings.
            var suffixStart = matchIndex + resourcePattern.Length;
            var suffix = suffixStart < part1.Length ? part1[suffixStart..] : string.Empty;
            var clientPakPath = clientDirectory + suffix;

            // Preserve the observed original expression: ExtractFilePath(X) + ChangeFileExt(X, ext).
            // ChangeFileExt already contains X's directory, so this duplicates the directory prefix.
            var targetWil = ExtractFilePath(clientPakPath) + ChangeFileExtension(clientPakPath, ".wil");
            var targetWzl = ExtractFilePath(clientPakPath) + ChangeFileExtension(clientPakPath, ".wzl");
            RemoveOneMatchingLineFromEnd(host.ClientFileList(0), targetWil, host.TextSemantics);
            RemoveOneMatchingLineFromEnd(host.ClientFileList(1), targetWzl, host.TextSemantics);
        }
    }

    private static void RemoveOneMatchingLineFromEnd(IList<string> lines, string target,
        IFilesConfigTextSemantics textSemantics)
    {
        for (var i = lines.Count - 1; i >= 0; i--)
        {
            if (!textSemantics.EqualsIgnoreCase(target, lines[i])) continue;
            lines.RemoveAt(i);
            break;
        }
    }

    private static void RefreshMemo(ITFrmFilesDlgLoadHost host, ClientFileMemo memo, int listIndex)
    {
        host.Controls.ClearMemo(memo);
        host.Controls.AddMemoLines(memo, host.ClientFileList(listIndex).ToArray());
    }

    private static string IncludeTrailingPathDelimiter(string path, char separator) =>
        path.Length == 0 || path[^1] == separator ? path : path + separator;

    private static string GetExtension(string path)
    {
        var separator = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
        var dot = path.LastIndexOf('.');
        return dot <= separator ? string.Empty : path[dot..];
    }

    private static string ExtractFilePath(string path)
    {
        var separator = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
        var colon = path.LastIndexOf(':');
        var delimiter = Math.Max(separator, colon);
        return delimiter < 0 ? string.Empty : path[..(delimiter + 1)];
    }

    private static string ChangeFileExtension(string path, string extension)
    {
        var delimiter = Math.Max(path.LastIndexOf('.'), Math.Max(path.LastIndexOf('\\'),
            Math.Max(path.LastIndexOf('/'), path.LastIndexOf(':'))));
        if (delimiter < 0 || path[delimiter] != '.') return path + extension;
        return path[..delimiter] + extension;
    }
}
