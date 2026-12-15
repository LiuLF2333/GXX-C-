namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// SDK-owned display/map-surface defaults plus the screen-derived values assigned by
/// TfrmMain.FormCreate. This is state projection only; the window and renderer remain host-owned.
/// </summary>
public readonly record struct ClientSdkViewState(
    int ScreenWidth,
    int ScreenHeight,
    int WidthGridCount,
    int HeightGridCount,
    int MapSurfaceWidth,
    int MapSurfaceHeight,
    int ScreenCenterX,
    int ScreenCenterY,
    bool UiFallbackToGui)
{
    public const int UnitX = 48;
    public const int UnitY = 32;

    /// <summary>Initial values of SDK.pas globals before TfrmMain.FormCreate runs.</summary>
    public static ClientSdkViewState SdkDefaults => new(
        ScreenWidth: 1024,
        ScreenHeight: 768,
        WidthGridCount: 12,
        HeightGridCount: 12,
        MapSurfaceWidth: 1024,
        MapSurfaceHeight: 768,
        ScreenCenterX: 0,
        ScreenCenterY: 0,
        UiFallbackToGui: false);

    /// <summary>
    /// Applies the calculations performed by ClMain.pas FormCreate after it loads
    /// g_nScreenWidth/g_nScreenHeight. Delphi Round uses ties-to-even, as does Math.Round.
    /// </summary>
    public ClientSdkViewState ConfigureScreen(int screenWidth, int screenHeight)
    {
        int widthGrid = checked((int)Math.Round((screenWidth + 64d) / UnitX));
        if (widthGrid % 2 > 0)
            widthGrid++;
        widthGrid /= 2;

        int heightGrid = checked((int)Math.Round((double)screenHeight / UnitY / 2d));
        int centerX = (widthGrid - 1) * UnitX + 4;
        int centerY = (heightGrid - 2) * UnitY - UnitY / 2;

        return this with
        {
            ScreenWidth = screenWidth,
            ScreenHeight = screenHeight,
            WidthGridCount = widthGrid,
            HeightGridCount = heightGrid,
            MapSurfaceWidth = screenWidth,
            MapSurfaceHeight = screenHeight,
            ScreenCenterX = centerX,
            ScreenCenterY = centerY
        };
    }
}

/// <summary>Values present only when SDK.pas is compiled with TESTMODE=1.</summary>
public readonly record struct ClientSdkTestModeDefaults(
    bool StartRender,
    bool ShowOpenDoor,
    bool Show1024Ui,
    bool UseCustomUi,
    bool ShowPropertyGroupCaption,
    string UiPath,
    string GamePlanFile,
    string DefaultAccount,
    string DefaultAccountPassword)
{
    public static ClientSdkTestModeDefaults DebugBuild => new(
        StartRender: false,
        ShowOpenDoor: true,
        Show1024Ui: false,
        UseCustomUi: true,
        ShowPropertyGroupCaption: true,
        UiPath: @".\Gui\",
        GamePlanFile: "Newopui.pak",
        DefaultAccount: string.Empty,
        DefaultAccountPassword: string.Empty);
}
