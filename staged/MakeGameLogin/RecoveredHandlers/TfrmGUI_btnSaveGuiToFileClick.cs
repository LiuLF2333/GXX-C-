namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>A single entry of the six in-memory NewUI document streams.</summary>
public interface IGuiDocumentSaveStream
{
    long Size { get; }
    long Position { set; }
    void SaveToFile(string fileName);
}

/// <summary>
/// Host-owned VCL globals and filesystem operations used by the original
/// btnSaveGuiToFileClick -> SaveUiFile -> SaveUiStream call chain.
/// </summary>
public interface ITfrmGuiSaveUiFilesHost
{
    string ApplicationExecutablePath { get; }
    IGuiDocumentSaveStream? GetUiStream(int streamSlot);
    bool DirectoryExists(string directoryPath);
    void CreateDirectories(string directoryPath);
}

/// <summary>
/// Translation of TfrmGUI.btnSaveGuiToFileClick. Saves versions in source order:
/// (0,0), (1,0), (2,0), (0,1), (1,1), (2,1). Host exceptions propagate unchanged.
/// </summary>
public static class TfrmGUI_btnSaveGuiToFileClick
{
    public static void Execute(ITfrmGuiSaveUiFilesHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        for (int version = 0; version <= 1; version++)
        {
            for (int index = 0; index <= 2; index++)
                SaveUiFile(host, index, version);
        }
    }

    /// <summary>Pure equivalent of sub_5FFD80.</summary>
    public static string UiName(int index, int version) => (index, version != 0) switch
    {
        (0, false) => "Mir",
        (1, false) => "MirConfigDlg",
        (2, false) => "StateWin",
        (0, true) => "Mir205",
        (1, true) => "MirConfigDlg205",
        (2, true) => "StateWin205",
        _ => string.Empty
    };

    private static void SaveUiFile(ITfrmGuiSaveUiFilesHost host, int index, int version)
    {
        string name = UiName(index, version);
        if (name.Length == 0)
            return;

        string executableDirectory = ExtractWindowsDirectory(host.ApplicationExecutablePath);
        string fileName = executableDirectory + $@"NewUI\{name}.ui";
        int streamSlot = index + 3 * (version != 0 ? 1 : 0);
        SaveUiStream(host, host.GetUiStream(streamSlot), fileName);
    }

    /// <summary>
    /// Equivalent to the recovered SaveUiStream helper. Empty or absent streams
    /// are skipped. For nonempty streams: ensure parent directory, seek to zero,
    /// then save. Failures are not caught, preserving partial-save behavior.
    /// </summary>
    private static void SaveUiStream(ITfrmGuiSaveUiFilesHost host, IGuiDocumentSaveStream? stream, string fileName)
    {
        if (stream is null || stream.Size <= 0)
            return;

        string directory = ExtractWindowsDirectory(fileName);
        if (!host.DirectoryExists(directory))
            host.CreateDirectories(directory);

        stream.Position = 0;
        stream.SaveToFile(fileName);
    }

    private static string ExtractWindowsDirectory(string path)
    {
        int separator = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
        return separator < 0 ? string.Empty : path[..(separator + 1)];
    }
}
