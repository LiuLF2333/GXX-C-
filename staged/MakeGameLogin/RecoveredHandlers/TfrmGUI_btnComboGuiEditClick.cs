using System.IO;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Five pairs displayed by the recovered GUI editor form.</summary>
public sealed record GuiEditPakValues(string FileName, string Password);

/// <summary>
/// UI adapter for the fields and shared document-stream array used by TfrmGUI.
/// The app-directory value is concatenated with GUI_Config.ini exactly as in Delphi;
/// the executable directory follows ExtractFilePath and therefore includes its separator.
/// </summary>
public interface IComboGuiEditUiAdapter
{
    string AppDirectory { get; }
    string ExecutableDirectory { get; }
    string ImageLibraryDirectory { get; }
    string ResourcesDirectory { get; }
    IReadOnlyList<GuiEditPakValues> UiPakValues { get; }
    int ReadClientVersionItemIndex();
    Stream? GetUiDocumentStream(int slot);
}

/// <summary>INI adapter used by SaveGuiConfig; callers own the returned writer.</summary>
public interface IComboGuiEditIniFile : IDisposable
{
    void WriteString(string section, string key, string value);
}

public interface IComboGuiEditIniService
{
    IComboGuiEditIniFile Create(string fileName);
}

/// <summary>File/resource adapter used to populate the selected NewUI document stream.</summary>
public interface IComboGuiEditDocumentFiles
{
    bool FileExists(string path);
    Stream OpenRead(string path);
    /// <summary>Opens a named application resource; the legacy call uses resource type "GUI".</summary>
    Stream OpenResource(string name, string resourceType);
}

/// <summary>Adapter for the external GuiEdit designer's modal stream operation.</summary>
public interface IComboGuiEditDesigner
{
    void ShowUiDocument(string documentName, int interfaceKind, Stream document);
}

/// <summary>
/// Behavior of the recovered TfrmGUI.btnComboGuiEditClick handler. It saves
/// GUI_Config.ini before reading the selected version, then opens interface 2.
/// </summary>
public static class TfrmGUI_btnComboGuiEditClick
{
    public const int InterfaceIndex = 2;
    public const string IniFileName = "GUI_Config.ini";
    public const string IniSectionSetup = "Setup";
    public const string IniKeyImageLibrary = "ImageLibrary";
    public const string IniKeyResources = "ResourcesDir";

    public static void Execute(
        IComboGuiEditUiAdapter ui,
        IComboGuiEditIniService iniService,
        IComboGuiEditDocumentFiles files,
        IComboGuiEditDesigner designer)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(iniService);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(designer);

        SaveGuiConfig(ui, iniService);

        // The version is read only after persistence, matching the original order.
        bool is205 = ui.ReadClientVersionItemIndex() == 1;
        OpenUiInDesigner(ui, files, designer, InterfaceIndex, is205);
    }

    private static void SaveGuiConfig(IComboGuiEditUiAdapter ui, IComboGuiEditIniService iniService)
    {
        var ini = iniService.Create(ui.AppDirectory + IniFileName);
        try
        {
            ini.WriteString(IniSectionSetup, IniKeyImageLibrary, ui.ImageLibraryDirectory);
            ini.WriteString(IniSectionSetup, IniKeyResources, ui.ResourcesDirectory);
            for (int i = 1; i <= 5; i++)
            {
                string section = $"NewUI{i}_PAK";
                var values = ui.UiPakValues[i - 1];
                ini.WriteString(section, "FileName", values.FileName);
                ini.WriteString(section, "Password", values.Password);
            }
        }
        finally
        {
            ini.Dispose();
        }
    }

    private static void OpenUiInDesigner(
        IComboGuiEditUiAdapter ui,
        IComboGuiEditDocumentFiles files,
        IComboGuiEditDesigner designer,
        int index,
        bool is205)
    {
        string name = UiName(index, is205);
        if (name.Length == 0) return;

        int streamSlot = index + (is205 ? 3 : 0);
        Stream? document = ui.GetUiDocumentStream(streamSlot);
        if (document is null) return;

        if (document.Length == 0)
        {
            string path = ui.ExecutableDirectory + "NewUI\\" + name + ".ui";
            Stream? source = null;
            if (files.FileExists(path))
            {
                // Delphi's file-stream branch propagates open/read failures.
                source = files.OpenRead(path);
            }
            else
            {
                // The original catches a missing/unavailable "GUI" resource and still
                // proceeds to the designer with the empty memory stream.
                try
                {
                    source = files.OpenResource(name, "GUI");
                }
                catch
                {
                    source = null;
                }
            }

            if (source is not null)
            {
                using (source)
                {
                    document.SetLength(0);
                    document.Position = 0;
                    source.CopyTo(document);
                }
            }
        }

        document.Position = 0;
        designer.ShowUiDocument(name, index + (is205 ? 3 : 0), document);
    }

    private static string UiName(int index, bool is205) => index switch
    {
        0 when is205 => "Mir205",
        1 when is205 => "MirConfigDlg205",
        2 when is205 => "StateWin205",
        0 => "Mir",
        1 => "MirConfigDlg",
        2 => "StateWin",
        _ => string.Empty
    };
}
