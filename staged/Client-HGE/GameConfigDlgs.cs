// C# port of Client-HGE/GameConfig/GameConfigDlgs.pas.
// This unit is the configuration-dialog router/host lifecycle manager. It selects and
// registers the existing JSY/Mir dialog implementations; it does not implement their UI.
// Dialog construction, global client settings, the root UI control, and compressed UI
// resource loading are explicit host adapters below.

using System;
using System.Collections.Generic;
using System.IO;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;

namespace GameOfGeeM2.CSharp.ClientHge;

public enum ClientGameVersion
{
    Cv176,
    Cv185,
    CvHero,
    CvSerial,
    CvMirSequel,
    CvMirNewUi205,
    Other
}

public enum ConfigDialogType
{
    Default = 0,
    Jsy = 1
}

/// <summary>The two concrete config-dialog implementations instantiated by the Delphi unit.</summary>
public interface IGameConfigDialog : IDisposable
{
    ConfigDialogType DialogType { get; }
    bool GetConfigChecked(int enumIndex);
    void SetConfigChecked(int enumIndex, bool value);
    void Initialize(nint mainWindowHandle, byte screenMode, ClientGameVersion version, bool windowMode);
    void FinalizeDialog();
}

/// <summary>Factory corresponding to TJSYConfigDlg.Create and TMirConfigDlg.Create.</summary>
public interface IConfigDialogFactory
{
    IGameConfigDialog CreateJsyConfigDialog();
    IGameConfigDialog CreateMirConfigDialog();
}

/// <summary>Current values read from MShare/ClMain when the manager loads or initializes.</summary>
public interface IConfigDialogHost
{
    IConfigDialogFactory DialogFactory { get; }
    ClientGameVersion ClientVersion { get; }
    IReadOnlyList<bool> ClientConfigFlags { get; }
    ConfigDialogType SelectedDialogType { get; }
    bool TestMode { get; }
    nint MainWindowHandle { get; }
    int ScreenWidth { get; }
    int ScreenHeight { get; }
    bool WindowMode { get; }
}

/// <summary>
/// Supplies the default compressed UI resource and delegates control-stream parsing/patching
/// to the existing LoadDxControlEx implementation. The stream and background control remain
/// owned by the existing UI renderer.
/// </summary>
public interface IConfigDialogUiHost
{
    object DialogBackground { get; }
    Stream LoadCompressedUiData(string resourceName, string resourceType);
    int LoadControlFromStream(Stream uiStream, object background, object controlAddressList, string uiName);
    void PatchControlFromStream(Stream defaultUiStream, object background, object controlAddressList, string uiName);
}

/// <summary>
/// Owns the configuration dialog instances and routes requests by TConfigDlgType.
/// The JSY dialog is always registered first; the Mir dialog is registered for the six
/// client versions explicitly listed in the Delphi case statement.
/// </summary>
public sealed class ConfigDialogManager : IDisposable
{
    private const int SceneShakeClientConfigIndex = 51;
    private const int SceneShakeDialogConfigIndex = (int)TConfigChecked.ckSceneShake;
    private const string DefaultUiResourceName = "MIR_CONFIG_DLG_UI";
    private const string DefaultUiResourceType = "ZDAT";

    private readonly IConfigDialogHost _host;
    private readonly List<IGameConfigDialog> _dialogs = new();
    private bool _disposed;

    public ConfigDialogManager(IConfigDialogHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <summary>Returns an immutable snapshot in the same order as the Delphi TStringList.</summary>
    public IReadOnlyList<IGameConfigDialog> Dialogs => _dialogs.AsReadOnly();

    /// <summary>
    /// Mirrors LoadPlugIn. As in the original, calling this repeatedly appends another set;
    /// callers should pair normal startup/shutdown with UnLoadPlugIn.
    /// </summary>
    public void LoadPlugIn()
    {
        ThrowIfDisposed();
        var config = _host.DialogFactory.CreateJsyConfigDialog();
        _dialogs.Add(config);
        if (!_host.TestMode)
        {
            CopyClientConfigFlags(config, _host.ClientConfigFlags);
            if (_host.ClientConfigFlags.Count > SceneShakeClientConfigIndex)
                config.SetConfigChecked(SceneShakeDialogConfigIndex, _host.ClientConfigFlags[SceneShakeClientConfigIndex]);
        }

        if (SupportsMirDialog(_host.ClientVersion))
        {
            config = _host.DialogFactory.CreateMirConfigDialog();
            _dialogs.Add(config);
            if (!_host.TestMode)
                CopyClientConfigFlags(config, _host.ClientConfigFlags);
        }
    }

    /// <summary>Calls Dispose on each registered dialog and clears the registration list.</summary>
    public void UnLoadPlugIn()
    {
        ThrowIfDisposed();
        foreach (var dialog in _dialogs)
            dialog.Dispose();
        _dialogs.Clear();
    }

    /// <summary>
    /// Initializes every registered dialog. The Delphi call passes MakeLong(width,height)
    /// to a Byte parameter; with Delphi's ordinary range-check setting, only its low byte is
    /// observed. That means the effective byte is the low byte of ScreenWidth.
    /// </summary>
    public void Initialize()
    {
        ThrowIfDisposed();
        byte screenMode = unchecked((byte)MakeLong(_host.ScreenWidth, _host.ScreenHeight));
        foreach (var dialog in _dialogs)
            dialog.Initialize(_host.MainWindowHandle, screenMode, _host.ClientVersion, _host.WindowMode);
    }

    /// <summary>
    /// Mirrors the source's selected-dialog finalization rule: when the selected type is
    /// Default, finalize all non-JSY dialogs; otherwise finalize only the JSY dialog.
    /// </summary>
    public void FinalizeDialogs()
    {
        ThrowIfDisposed();
        foreach (var dialog in _dialogs)
        {
            bool isJsy = dialog.DialogType == ConfigDialogType.Jsy;
            if (_host.SelectedDialogType == ConfigDialogType.Default)
            {
                if (!isJsy) dialog.FinalizeDialog();
            }
            else if (isJsy)
            {
                dialog.FinalizeDialog();
            }
        }
    }

    /// <summary>
    /// Returns the first dialog with the requested type. If none matches, returns the first
    /// registered dialog, just like GetConfigDlg; returns null when the router is empty.
    /// </summary>
    public IGameConfigDialog? GetConfigDlg(ConfigDialogType requestedType)
    {
        ThrowIfDisposed();
        foreach (var dialog in _dialogs)
            if (dialog.DialogType == requestedType)
                return dialog;
        return _dialogs.Count > 0 ? _dialogs[0] : null;
    }

    /// <summary>
    /// Exact host boundary for LoadControlFromStream. It loads the required default UI
    /// resource first, then loads the requested stream and patches the default controls.
    /// The default resource is always disposed, including when either host operation throws.
    /// </summary>
    public static int LoadControlFromStream(
        IConfigDialogUiHost uiHost,
        object controlAddressList,
        Stream uiStream,
        string uiName = "")
    {
        ArgumentNullException.ThrowIfNull(uiHost);
        ArgumentNullException.ThrowIfNull(controlAddressList);
        ArgumentNullException.ThrowIfNull(uiStream);

        using Stream defaultUi = uiHost.LoadCompressedUiData(DefaultUiResourceName, DefaultUiResourceType);
        int loaded = uiHost.LoadControlFromStream(uiStream, uiHost.DialogBackground, controlAddressList, uiName);
        uiHost.PatchControlFromStream(defaultUi, uiHost.DialogBackground, controlAddressList, uiName);
        return loaded;
    }

    public void Dispose()
    {
        if (_disposed) return;
        foreach (var dialog in _dialogs)
            dialog.Dispose();
        _dialogs.Clear();
        _disposed = true;
    }

    private static bool SupportsMirDialog(ClientGameVersion version) => version is
        ClientGameVersion.Cv176 or
        ClientGameVersion.Cv185 or
        ClientGameVersion.CvHero or
        ClientGameVersion.CvSerial or
        ClientGameVersion.CvMirSequel or
        ClientGameVersion.CvMirNewUi205;

    private static void CopyClientConfigFlags(IGameConfigDialog dialog, IReadOnlyList<bool> flags)
    {
        for (int i = 0; i < flags.Count; i++)
            dialog.SetConfigChecked(i, flags[i]);
    }

    private static int MakeLong(int lowWord, int highWord) =>
        unchecked((int)(((uint)highWord << 16) | ((uint)lowWord & 0xffffU)));

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
