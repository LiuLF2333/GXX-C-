// C# port of Client-HGE/DxComponent/DXConsts.pas.
// The Delphi unit contains only resource strings and formatted string constants;
// it declares no enums, records, or component dependencies.
namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>Legacy DirectX component labels and error-message templates.</summary>
/// <remarks>
/// Delphi <c>resourcestring</c> values are exposed as compile-time literals here so
/// callers keep the original identifiers and format placeholders. Applications that
/// localize the old resource strings can supply translated values at their UI boundary.
/// </remarks>
public static class DXConsts
{
    public const string SNone = "(None)";
    public const string SUnknownError = "Unknown Error (%d)";

    public const string SDirectDraw = "DirectDraw";
    public const string SDirect3DRM = "Direct3D RetainedMode";
    public const string SDirectSound = "DirectSound";
    public const string SDirectSoundCapture = "DirectSoundCapture";
    public const string SDirectDrawClipper = "Clipper";
    public const string SDirectDrawPalette = "Palette";
    public const string SDirectDrawSurface = "Surface";
    public const string SDirectDrawPrimarySurface = "Primary Surface";
    public const string SDirectSoundBuffer = "Sound Buffer";
    public const string SDirectSoundPrimaryBuffer = "Primary Buffer";
    public const string SDirectSoundCaptureBuffer = "Sound Capture Buffer";
    public const string STexture = "Texture";
    public const string SDirectPlay = "DirectPlay";
    public const string SSession = "Session";

    public const string SNotMade = "%s not made";
    public const string SStreamNotOpend = "Stream not opend";
    public const string SWaveStreamNotSet = "WaveStream not set";
    public const string SCannotMade = "%s cannot be made";
    public const string SCannotInitialized = "%s cannot be initialized";
    public const string SCannotChanged = "%s cannot be changed";
    public const string SCannotLock = "%s cannot be locked";
    public const string SCannotOpened = "%s cannot be opened";
    public const string SDLLNotLoaded = "%s not loaded";
    public const string SImageNotFound = "Image '%s' not found";
    public const string SWaveNotFound = "Wave '%s' not found";
    public const string SEffectNotFound = "Effect '%s' not found";
    public const string SListIndexError = "Index of the list exceeds the range. (%d)";
    public const string SScanline = "Index of the scanning line exceeded the range. (%d)";
    public const string SNoForm = "Form not found";
    public const string SSinceDirectX5 = "Necessary since DirectX 5";
    public const string SSinceDirectX6 = "Necessary since DirectX 6";
    public const string SSinceDirectX7 = "Necessary since DirectX 7";
    public const string S3DDeviceNotFound = "3D device not found";
    public const string SDisplayModeChange = "Display mode cannot be changed (%dx%d %dbit)";
    public const string SDisplayModeCannotAcquired = "A present display mode cannot be acquired";
    public const string SInvalidDIB = "DIB is invalid";
    public const string SInvalidDIBBitCount = "Bitcount in invalid (%d)";
    public const string SInvalidDIBPixelFormat = "PixelFormat in invalid";
    public const string SInvalidWave = "Wave is invalid";
    public const string SInvalidDisplayBitCount = "It should be either of 8 or 16 or 24 or 32";
    public const string SInvalidWaveFormat = "Format is invalid";
    public const string SNotSupported = "%s not supported";
    public const string SStreamOpend = "Stream has already been opened";
    public const string SNecessaryDirectInputUseMouse = "DirectInput is necessary to use the mouse";

    // DirectPlay
    public const string SDXPlayNotConnectedNow = "TDXPlay component is not connected now.";
    public const string SDXPlayProviderNotFound = "Provider '%s' not found";
    public const string SDXPlayProviderSpecifiedGUIDNotFound = "Provider of specified GUID is not found";
    public const string SDXPlayModemListCannotBeAcquired = "Modem list cannot be acquired";
    public const string SDXPlaySessionListCannotBeAcquired = "Session list cannot be acquired";
    public const string SDXPlaySessionNotFound = "Session '%s' not found";
    public const string SDXPlaySessionCannotOpened = "Session %s cannot be opened";
    public const string SDXPlayPlayerNotFound = "The player of specified ID is not found";
    public const string SDXPlayMessageIllegal = "The message form is illegal";
    public const string SDXPlayPlayerNameIsNotSpecified = "Player name is not specified";
    public const string SDXPlaySessionNameIsNotSpecified = "Session name is not specified";

    public const string DXPlayFormNext = "Next >";
    public const string DXPlayFormComplete = "Complete";
    public const string SNotSupportGraphicFile = "This format graphic not suported";
    public const string SInvalidDXTFile = "This DXT file is invalid";
    public const string SCannotLoadGraphic = "Can't Load this Graphic";
    public const string SOverlay = "Not posible Overlay Surface";

    public const string SDIBSize = "(%dx%d)";
    public const string SDIBColor = "%d color";
    public const string SDIBBitSize = "%d bytes";
    public const string SDIBBitSize_K = "%d Kbytes";

    public const string SWaveLength = "%.4g sec";
    public const string SWaveFrequency = "%dHz";
    public const string SWaveBitCount = "%dbit";
    public const string SWaveMono = "Mono";
    public const string SWaveStereo = "Stereo";
    public const string SWaveSize = "%d bytes";

    public const string SKeyLeft = "Left";
    public const string SKeyUp = "Up";
    public const string SKeyRight = "Right";
    public const string SKeyDown = "Down";

    public const string SFFBEffectEditor = "%s Effect Editor";
}
