using System.Globalization;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Source-backed globals and defaults from Client-HGE/SDK.pas.  The original
/// application fills the executable path and resource root in its composition
/// root; this type only models the SDK-owned defaults and version calculation.
/// </summary>
public sealed class ClientSdkGlobalState
{
    public const string NewOpUiImageFile = @"Resources\Data\NewopUI.pak";
    public const string MobileImageFile = @"Resources\Data\Mobile.pak";
    public const string ResourcesDirectory = "Resources";
    public const string DefaultTestModeUiPath = @".\Gui\";

    // SDK.pas variables (not the MShare runtime resolution, which starts at 800x600).
    public const int ScreenWidth = 1024;
    public const int ScreenHeight = 768;
    public const int MapSurfaceWidth = 1024;
    public const int MapSurfaceHeight = 768;
    public const int WidthGridCount = 12;
    public const int HeightGridCount = 12;

    public const int HalfSpeedIntervalsCount = 200;
    public const int SpeedIntervalsCount = HalfSpeedIntervalsCount * 2 + 1;
    public const int SelectFrame = 16;
    public const int FreezeFrame = 13;
    public const int EffectFrame = 14;
    public const int HintWinMin = 0;
    public const int HintWinMax = 2;
    public const int DefaultFontColor = 11064552;

    public const string UiImageFile = @"Data\UI.wil";
    public const string MainImageFile = @"Data\Prguse.wil";
    public const string CharacterSelectImageFile = @"Data\ChrSel.wil";
    public const string MinimapImageFile = @"Data\mmap.wil";
    public const string ItemImageFile = @"Data\Items.wil";
    public const string WeaponImageDirectory = @"Graphics\Weapon\%d.wil";
    public const string HumanImageDirectory = @"Graphics\Human\%d.wil";

    public const int FallbackClientVersion = 20230831;

    public string Version { get; private set; } = string.Empty;
    public int ClientVersion { get; private set; }

    /// <summary>
    /// Ports SDK.SetGlobalVersion. The executable build timestamp is supplied by
    /// the host because .NET does not expose Delphi's PE-header helper directly.
    /// The encryption callback is likewise host-owned (EncryptUnit_LF).
    /// </summary>
    /// <param name="buildTimestampUtc">PE timestamp interpreted by Delphi as UTC.</param>
    public void SetGlobalVersion(DateTimeOffset buildTimestampUtc, Func<string, string>? encryptVersion = null)
    {
        // ReadBuildTime adds exactly eight hours before FormatDateTime.
        DateTime buildTime = buildTimestampUtc.ToUniversalTime().AddHours(8).DateTime;
        string date = buildTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Version = (encryptVersion ?? (static value => value))("版本:" + date);
        string numericDate = buildTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        ClientVersion = int.TryParse(numericDate, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : FallbackClientVersion;
    }
}
