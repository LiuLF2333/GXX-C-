using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

string root = FindWorkspaceRoot();
string sdk = File.ReadAllText(Path.Combine(root, "Client-HGE", "SDK.pas"));
string main = File.ReadAllText(Path.Combine(root, "Client-HGE", "ClMain.pas"));
string share = File.ReadAllText(Path.Combine(root, "Client-HGE", "MShare.pas"));

Check(sdk.Contains("SCREENWIDTH:Integer = 1024", StringComparison.Ordinal) &&
      sdk.Contains("SCREENHEIGHT:Integer = 768", StringComparison.Ordinal) &&
      sdk.Contains("WIDTHGRIDCOUNT:Integer = 12", StringComparison.Ordinal) &&
      sdk.Contains("HEIGHTGRIDCOUNT:Integer = 12", StringComparison.Ordinal) &&
      sdk.Contains("MAPSURFACEWIDTH:Integer = 1024", StringComparison.Ordinal) &&
      sdk.Contains("MAPSURFACEHEIGHT:Integer = 768", StringComparison.Ordinal),
    "SDK global display defaults remain source-anchored");
Check(sdk.Contains("g_boUIFallbackToGUI:Boolean = False", StringComparison.Ordinal),
    "fallback-to-GUI starts disabled");
Check(share.Contains("UNITX = 48", StringComparison.Ordinal) &&
      share.Contains("UNITY = 32", StringComparison.Ordinal),
    "tile units match MShare.pas");
Check(main.Contains("WIDTHGRIDCOUNT := Round((SCREENWIDTH + 64) / UNITX)", StringComparison.Ordinal) &&
      main.Contains("HEIGHTGRIDCOUNT := Round(SCREENHEIGHT / UNITY / 2)", StringComparison.Ordinal) &&
      main.Contains("g_nScreenCenterX := (WIDTHGRIDCOUNT - 1) * UNITX + 4", StringComparison.Ordinal) &&
      main.Contains("g_nScreenCenterY := (HEIGHTGRIDCOUNT - 2) * UNITY - UNITY div 2", StringComparison.Ordinal) &&
      main.Contains("MAPSURFACEWIDTH := SCREENWIDTH", StringComparison.Ordinal) &&
      main.Contains("MAPSURFACEHEIGHT := SCREENHEIGHT + 0", StringComparison.Ordinal),
    "startup view layout remains source-anchored");

ClientSdkViewState initial = ClientSdkViewState.SdkDefaults;
Check(initial == new ClientSdkViewState(1024, 768, 12, 12, 1024, 768, 0, 0, false),
    "SDK pre-start global defaults");

ClientSdkViewState standard = initial.ConfigureScreen(1024, 768);
Check(standard.WidthGridCount == 12 && standard.HeightGridCount == 12 &&
      standard.ScreenCenterX == 532 && standard.ScreenCenterY == 304 &&
      standard.MapSurfaceWidth == 1024 && standard.MapSurfaceHeight == 768,
    "standard 1024x768 startup layout");

ClientSdkViewState custom = initial.ConfigureScreen(900, 600);
Check(custom.WidthGridCount == 10 && custom.HeightGridCount == 9 &&
      custom.ScreenCenterX == 436 && custom.ScreenCenterY == 208 &&
      custom.MapSurfaceWidth == 900 && custom.MapSurfaceHeight == 600,
    "custom 900x600 startup layout");

ClientSdkViewState tieEven = initial.ConfigureScreen(800, 608);
Check(tieEven.WidthGridCount == 9 && tieEven.HeightGridCount == 10,
    "Delphi Round midpoint behavior uses ties-to-even before grid adjustment");

ClientSdkTestModeDefaults testDefaults = ClientSdkTestModeDefaults.DebugBuild;
Check(testDefaults == new ClientSdkTestModeDefaults(false, true, false, true, true,
      @".\Gui\", "Newopui.pak", string.Empty, string.Empty),
    "SDK TESTMODE defaults match conditional globals");

Console.WriteLine("Client SDK view/default state checks passed.");

static string FindWorkspaceRoot()
{
    string? directory = AppContext.BaseDirectory;
    while (!string.IsNullOrEmpty(directory))
    {
        if (Directory.Exists(Path.Combine(directory, "Client-HGE")) &&
            File.Exists(Path.Combine(directory, "Client-HGE", "SDK.pas")))
            return directory;
        directory = Directory.GetParent(directory)?.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}
