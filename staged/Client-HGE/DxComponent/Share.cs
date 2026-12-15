namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Port of Client-HGE/DxComponent/Share.pas unit state. References to the
/// concrete Delphi control engine and scroll boxes remain object references
/// until their host controls are integrated; the image collections use the
/// shared client image contract from DxCoreContracts.
/// </summary>
public static class DxShare
{
    public const int PROVERSION = 20100101;

    public static object? g_SelectComponent;

    public static IGameImages? g_WPrguseImages;
    public static IGameImages? g_WPrguse2Images;
    public static IGameImages? g_WPrguse3Images;

    public static IGameImages? g_WisPrguseImages;
    public static IGameImages? g_WisPrguse2Images;
    public static IGameImages? g_WisPrguse3Images;

    public static IGameImages? g_WChrSelImages;

    public static IGameImages? g_WPrguseImages_16;
    public static IGameImages? g_WPrguse2Images_16;
    public static IGameImages? g_WPrguse3Images_16;
    public static IGameImages? g_WChrSelImages_16;

    public static IGameImages? g_WUIImages;
    public static IGameImages? g_WUI1Images;
    public static IGameImages? g_WUI2Images;
    public static IGameImages? g_WUI3Images;
    public static IGameImages? g_WNewopUIImages;

    public static string g_sMirDataDirectory = @"D:\热血传奇\";
    public static GuiClientVersion g_ClientVersion = GuiClientVersion.CvSerial;

    public static string g_sGuiFileName = string.Empty;
    public static object? g_Background;
    public static int g_nBackground;
    public static bool g_boClose;
    public static bool g_boClearComponent;
    public static bool g_boCanClose;

    public static List<string>? g_SaveComponentList;

    public static int g_nMouseX;
    public static int g_nMouseY;
    public static int g_nComponentX;
    public static int g_nComponentY;

    public static object? g_MainBackground;
    public static object? g_FileNameMemo;
    public static object? g_BackgroundMemo;

    /// <summary>
    /// The Delphi unit creates this TStringList during unit initialization and
    /// frees it during finalization. Static initialization provides the same
    /// initially empty, shared list for the lifetime of this assembly.
    /// </summary>
    public static DxFileNameList g_FileNameList { get; } = new();

    /// <summary>Per-client-version data directories, initially empty like Delphi's global array.</summary>
    public static readonly string[] g_MirDataDirectoryList = CreateEmptyDirectories();

    public static string GetMirDataDirectory(GuiClientVersion version)
    {
        int index = (int)version;
        if ((uint)index >= (uint)g_MirDataDirectoryList.Length)
            throw new ArgumentOutOfRangeException(nameof(version));
        return g_MirDataDirectoryList[index];
    }

    public static void SetMirDataDirectory(GuiClientVersion version, string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        int index = (int)version;
        if ((uint)index >= (uint)g_MirDataDirectoryList.Length)
            throw new ArgumentOutOfRangeException(nameof(version));
        g_MirDataDirectoryList[index] = directory;
    }

    private static string[] CreateEmptyDirectories() =>
        Enumerable.Repeat(string.Empty, Enum.GetValues<GuiClientVersion>().Length).ToArray();
}

/// <summary>
/// Shared filename list with the case-insensitive IndexOf behavior of the
/// default Delphi TStringList used by DxComponent/Share.pas.
/// </summary>
public sealed class DxFileNameList : List<string>
{
    public new int IndexOf(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        for (int index = 0; index < Count; index++)
        {
            if (Wave9_083_GroupItemNameComparisonPolicy.NamesEqual(this[index], value))
                return index;
        }

        return -1;
    }
}
