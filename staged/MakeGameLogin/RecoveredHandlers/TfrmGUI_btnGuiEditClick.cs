using System.IO;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>UI values read by SaveGuiConfig and the version selector read afterward.</summary>
public interface ITfrmGUIBtnGuiEditClickUi
{
    string ImageLibraryDirectory { get; }
    string ResourcesDirectory { get; }
    string GetUiPakFileName(int oneBasedIndex);
    string GetUiPakPassword(int oneBasedIndex);
    int ClientVersionItemIndex { get; }
    string ExecutableDirectory { get; }
}

/// <summary>
/// INI profile writer adapter. It must preserve the application's TIniFile
/// WriteString behavior for the supplied path, section, key, and value.
/// </summary>
public interface ITfrmGUIBtnGuiEditClickIni
{
    void WriteString(string fileName, string section, string key, string value);
}

/// <summary>Filesystem adapter for the on-disk NewUI document branch.</summary>
public interface ITfrmGUIBtnGuiEditClickFiles
{
    bool FileExists(string fileName);
    Stream OpenRead(string fileName);
}

/// <summary>
/// Resource adapter for the legacy RT_RCDATA / "GUI" fallback. A missing
/// resource returns null, matching the recovered helper's swallowed lookup error.
/// </summary>
public interface ITfrmGUIBtnGuiEditClickResources
{
    Stream? OpenUiResource(string resourceName, string resourceType);
}

/// <summary>Adapter for Main's six shared TMemoryStream UI document slots.</summary>
public interface ITfrmGUIBtnGuiEditClickStreams
{
    MemoryStream? GetStream(int zeroBasedIndex);
}

/// <summary>
/// Adapter for GuiEdit.dll's modal ShowDlg(IStream) entry point. The DLL may be
/// absent; in that case the adapter returns without changing the supplied stream.
/// </summary>
public interface ITfrmGUIBtnGuiEditClickDesigner
{
    void ShowDlg(Stream document);
}

/// <summary>All UI, INI, file, resource, stream, and external designer boundaries.</summary>
public interface ITfrmGUIBtnGuiEditClickHost
{
    ITfrmGUIBtnGuiEditClickUi Ui { get; }
    ITfrmGUIBtnGuiEditClickIni Ini { get; }
    ITfrmGUIBtnGuiEditClickFiles Files { get; }
    ITfrmGUIBtnGuiEditClickResources Resources { get; }
    ITfrmGUIBtnGuiEditClickStreams Streams { get; }
    ITfrmGUIBtnGuiEditClickDesigner Designer { get; }

    /// <summary>Original gAppDir prefix; it is concatenated verbatim with the filename.</summary>
    string ApplicationDirectoryPrefix { get; }
}

/// <summary>
/// Recovered translation of TfrmGUI.btnGuiEditClick (VA 0x00600200).
/// The observable order is significant: write GUI_Config.ini first, then read
/// cbbClientVersion.ItemIndex, choose the Mir/Mir205 stream, and show the editor.
/// </summary>
public static class TfrmGUI_btnGuiEditClick
{
    private const string IniFileName = "GUI_Config.ini";
    private const string ResourceType = "GUI";

    public static void Execute(ITfrmGUIBtnGuiEditClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        SaveGuiConfig(host);

        // The original evaluates this after SaveGuiConfig has completed.
        bool is205 = host.Ui.ClientVersionItemIndex == 1;
        OpenUiInDesigner(host, interfaceIndex: 0, is205);
    }

    private static void SaveGuiConfig(ITfrmGUIBtnGuiEditClickHost host)
    {
        // Delphi uses gAppDir + 'GUI_Config.ini', not a path-combining API.
        string fileName = host.ApplicationDirectoryPrefix + IniFileName;
        host.Ini.WriteString(fileName, "Setup", "ImageLibrary", host.Ui.ImageLibraryDirectory);
        host.Ini.WriteString(fileName, "Setup", "ResourcesDir", host.Ui.ResourcesDirectory);

        for (int i = 1; i <= 5; i++)
        {
            string section = $"NewUI{i}_PAK";
            host.Ini.WriteString(fileName, section, "FileName", host.Ui.GetUiPakFileName(i));
            host.Ini.WriteString(fileName, section, "Password", host.Ui.GetUiPakPassword(i));
        }
    }

    private static void OpenUiInDesigner(ITfrmGUIBtnGuiEditClickHost host, int interfaceIndex, bool is205)
    {
        // This button's recovered arguments are interface index 0 and the strict
        // predicate ItemIndex == 1. Other selector values use the legacy UI set.
        string name = is205 ? "Mir205" : "Mir";
        int streamIndex = interfaceIndex + (is205 ? 3 : 0);
        MemoryStream? destination = host.Streams.GetStream(streamIndex);
        if (destination is null) return;

        if (destination.Length == 0)
        {
            string path = Path.Combine(host.Ui.ExecutableDirectory, "NewUI", name + ".ui");
            Stream? source = null;
            if (host.Files.FileExists(path))
            {
                source = host.Files.OpenRead(path);
            }
            else
            {
                // Missing embedded resources are swallowed by the recovered helper;
                // the designer is still called with the empty document stream.
                source = host.Resources.OpenUiResource(name, ResourceType);
            }

            if (source is not null)
            {
                using (source)
                {
                    destination.SetLength(0);
                    destination.Position = 0;
                    source.CopyTo(destination);
                }
            }
        }

        destination.Position = 0;
        host.Designer.ShowDlg(destination);
    }
}
