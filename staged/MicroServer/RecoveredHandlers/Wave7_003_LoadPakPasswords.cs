namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VCL TOpenDialog operations used by TFrmFileList.btnLoadPasswordClick.</summary>
public interface IPakPasswordImportDialog : IDisposable
{
    string Title { set; }
    string Filter { set; }
    string FileName { get; }
    bool Execute(nint ownerHandle);
}

/// <summary>Required TStringList view; implementations must load using the host's Delphi-compatible text encoding.</summary>
public interface IPakPasswordImportLines : IDisposable
{
    int Count { get; }
    string GetLine(int index);
}

/// <summary>
/// Runtime operations that Delphi obtains from the VirtualStringTree, its node record,
/// TOpenDialog, TStringList, and ShareUtils. Every operation is required and explicit.
/// </summary>
public interface IPakPasswordImportHost
{
    int RootNodeCount { get; }
    nint OwnerHandle { get; }
    void EndEditNode();
    IPakPasswordImportDialog CreateOpenDialog();
    IPakPasswordImportLines LoadTextLines(string path);
    object? GetFirstNode(bool includeHidden);
    object? GetNextNode(object node, bool includeHidden);
    string GetArchivePath(object node);
    bool DelphiCompareTextEquals(string left, string right);
    bool VerifyPakPassword(string archivePath, string password);
    void SetNodePassword(object node, string password);
    void SetNodeValidationFlag(object node, byte value);
    void InvalidatePakTree();
    void EnableSaveButton();
}

/// <summary>Ports TFrmFileList.btnLoadPasswordClick from MircroServer/uFrmFileList.</summary>
public static class LoadPakPasswordsHandler
{
    public const string DialogTitle = "选择登录器配置器下的 【pak.txt】 文件";
    public const string DialogFilter = "文本文件(*.txt)|*.txt";
    public const string EmptyPasswordDefault = "GEEM2";

    /// <summary>
    /// Reads the selected pak.txt and applies only the first matching filename row to each
    /// tree node. A matching but invalid password still ends that node's inner scan.
    /// Returns true only when at least one password was validated and assigned.
    /// </summary>
    public static bool Execute(IPakPasswordImportHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.RootNodeCount == 0)
            return false;

        host.EndEditNode();
        bool changed = false;

        using (IPakPasswordImportDialog dialog = host.CreateOpenDialog())
        {
            dialog.Title = DialogTitle;
            dialog.Filter = DialogFilter;
            if (!dialog.Execute(host.OwnerHandle))
                return false;

            using (IPakPasswordImportLines lines = host.LoadTextLines(dialog.FileName))
            {
                object? node = host.GetFirstNode(includeHidden: false);
                while (node is not null)
                {
                    string archivePath = host.GetArchivePath(node);
                    string shortName = ExtractFileName(archivePath);
                    int lineCount = lines.Count; // Delphi evaluates the for-loop bound once per node.
                    for (int i = 0; i < lineCount; i++)
                    {
                        string line = lines.GetLine(i);
                        int separator = line.IndexOf('|');
                        if (separator <= 0)
                        {
                            // Delphi Pos accepts a delimiter at position 1, so separator==0
                            // here is equivalent to no delimiter only under zero-based indexing.
                            if (separator < 0)
                                continue;
                        }
                        if (separator < 0)
                            continue;

                        string lineFileName = ExtractFileName(line[..separator]);
                        if (!host.DelphiCompareTextEquals(lineFileName, shortName))
                            continue;

                        string passwordPart = line[(separator + 1)..];
                        if (passwordPart.Length == 0)
                            passwordPart = EmptyPasswordDefault;

                        if (host.VerifyPakPassword(archivePath, passwordPart))
                        {
                            host.SetNodePassword(node, passwordPart);
                            host.SetNodeValidationFlag(node, 1);
                            changed = true;
                        }

                        // The source breaks after the first matching filename, even if the
                        // candidate password is invalid; later duplicate rows are ignored.
                        break;
                    }

                    node = host.GetNextNode(node, includeHidden: false);
                }
            }
        }

        host.InvalidatePakTree();
        if (changed)
            host.EnableSaveButton();
        return changed;
    }

    /// <summary>Delphi SysUtils.ExtractFileName semantics for Windows and slash-separated paths.</summary>
    public static string ExtractFileName(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int separator = Math.Max(value.LastIndexOf('\\'), value.LastIndexOf('/'));
        return separator < 0 ? value : value[(separator + 1)..];
    }
}

