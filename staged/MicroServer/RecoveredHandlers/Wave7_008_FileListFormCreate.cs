namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

public enum FileListPage { Wzl, Pak }
public enum FileListTree { Wzl, Pak, Map, Wav, Other }

public readonly record struct SharedFileNameEntry(string Name, nint ObjectValue);

/// <summary>
/// Required adapter for the VCL controls, shared string list, password dictionary,
/// password crypto/check routines, and VirtualTree operations used by FormCreate.
/// Each method is an actual Delphi host operation; none has a behavior-free default.
/// </summary>
public interface IFileListFormCreateHost
{
    void SetActivePage(FileListPage page);
    FileListPage GetActivePage();
    void SetSaveVisible(bool visible);
    void SetLoadPasswordVisible(bool visible);
    void SetSaveEnabled(bool enabled);
    void SetPakNodeDataSize(int size);

    int SharedFileNameCount { get; }
    SharedFileNameEntry GetSharedFileName(int index);
    void AddFileTreeChild(FileListTree tree, nint userData);

    IEnumerable<string> EnumeratePakPasswordKeys();
    object AddPakPasswordChild();
    void SetPakPasswordFileName(object node, string fileName);
    void SetPakPasswordPlainText(object node, string plainText);
    string GetPakPasswordCipher(string fileName);
    void SetPakPasswordCipher(object node, string cipherText);
    string DecryptPassword(string cipherText, string key);
    bool CheckPakPassword(string fileName, string plainTextPassword);
    void SetPakPasswordCheckFlag(object node, byte flag);

    void SetPakSortColumn(int column);
    void SetPakSortAscending(bool ascending);
    void SortPakTree(int column, bool ascending, bool checkParents);
    int GetRootNodeCount(FileListTree tree);
    void SetCountCaption(FileListTree tree, string caption);
}

/// <summary>Source-ordered port of TFrmFileList.FormCreate.</summary>
public static class FileListFormCreateHandler
{
    public const string PasswordCipherKey = "CHINA";
    public const string EmptyPasswordDefault = "GEEM2";
    private const string FileCountPrefix = "文件数量: ";

    public static void Execute(IFileListFormCreateHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetActivePage(FileListPage.Wzl);
        host.SetSaveVisible(host.GetActivePage() == FileListPage.Pak);
        host.SetLoadPasswordVisible(host.GetActivePage() == FileListPage.Pak);
        host.SetSaveEnabled(false);
        host.SetPakNodeDataSize(32);

        int fileNameCount = host.SharedFileNameCount;
        for (int index = 0; index < fileNameCount; index++)
        {
            SharedFileNameEntry entry = host.GetSharedFileName(index);
            byte kind = unchecked((byte)entry.ObjectValue);
            FileListTree? tree = kind switch
            {
                0 => null,
                1 => FileListTree.Wzl,
                2 => FileListTree.Wav,
                3 => FileListTree.Map,
                _ => FileListTree.Other
            };
            if (tree.HasValue)
                host.AddFileTreeChild(tree.Value, (nint)index);
        }

        foreach (string name in host.EnumeratePakPasswordKeys())
        {
            object node = host.AddPakPasswordChild();
            host.SetPakPasswordFileName(node, name);
            host.SetPakPasswordPlainText(node, string.Empty);
            string cipherText = host.GetPakPasswordCipher(name);
            host.SetPakPasswordCipher(node, cipherText);

            byte checkFlag;
            if (cipherText.Length > 0)
            {
                try
                {
                    string plainText = host.DecryptPassword(cipherText, PasswordCipherKey);
                    checkFlag = host.CheckPakPassword(name, plainText) ? (byte)1 : (byte)0;
                }
                catch
                {
                    // The Delphi except block clears the row's checked flag and keeps building.
                    checkFlag = 0;
                }
            }
            else
            {
                // This fallback call sits outside the Delphi try/except and propagates failures.
                checkFlag = host.CheckPakPassword(name, EmptyPasswordDefault) ? (byte)1 : (byte)0;
            }
            host.SetPakPasswordCheckFlag(node, checkFlag);
        }

        host.SetPakSortColumn(1);
        host.SetPakSortAscending(true);
        host.SortPakTree(1, true, checkParents: false);

        SetCount(host, FileListTree.Wzl);
        SetCount(host, FileListTree.Pak);
        SetCount(host, FileListTree.Map);
        SetCount(host, FileListTree.Wav);
        SetCount(host, FileListTree.Other);
    }

    private static void SetCount(IFileListFormCreateHost host, FileListTree tree) =>
        host.SetCountCaption(tree, FileCountPrefix + host.GetRootNodeCount(tree).ToString(System.Globalization.CultureInfo.InvariantCulture));
}
