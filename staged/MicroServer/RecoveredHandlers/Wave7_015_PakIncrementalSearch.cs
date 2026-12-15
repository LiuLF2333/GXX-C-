namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// Host access to the virtual-tree node payload and Delphi RTL LowerCase operation.
/// The payload in the source is a PString returned by Sender.GetNodeData(Node).
/// </summary>
public interface IWave7PakIncrementalSearchHost
{
    string ReadNodeFileName(object sender, object node);
    string LowerCase(string value);
}

/// <summary>Ports TFrmFileList.vstPakIncrementalSearch.</summary>
public static class Wave7_015_PakIncrementalSearch
{
    /// <summary>
    /// Sets the result to 1 before accessing the node, then searches the lowercased
    /// basename without its final extension for the original, unmodified SearchText.
    /// This preserves the Delphi behavior where an exception during node access leaves
    /// the caller's var Result set to 1, and uppercase search input does not match.
    /// </summary>
    public static void Apply(
        object sender,
        object node,
        string searchText,
        ref int result,
        IWave7PakIncrementalSearchHost host)
    {
        result = 1;

        string storedFileName = host.ReadNodeFileName(sender, node);
        string baseName = ExtractFileName(storedFileName);
        string nameWithoutExtension = ChangeFileExtensionToEmpty(baseName);
        string loweredName = host.LowerCase(nameWithoutExtension);

        if (loweredName.IndexOf(searchText, StringComparison.Ordinal) < 0)
            result = 0;
    }

    private static string ExtractFileName(string path)
    {
        int separator = path.LastIndexOfAny(['\\', '/', ':']);
        return separator < 0 ? path : path[(separator + 1)..];
    }

    private static string ChangeFileExtensionToEmpty(string fileName)
    {
        int dot = fileName.LastIndexOf('.');
        return dot < 0 ? fileName : fileName[..dot];
    }
}
