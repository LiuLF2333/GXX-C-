// First-party C# lifecycle slice for Client-HGE/ClMain.pas.
//
// The original TfrmMain unit is a ~44k-line VCL/HGE client hub. This file ports its
// application lifecycle, render/update scheduling, startup ordering, scene bootstrap,
// close/deferred-exit protocol, and safe resource teardown. The detailed game input
// commands, packet dispatch, actor targeting, inventory, anti-cheat, audio, UI widgets,
// and HGE/VCL drawing remain in the Delphi unit and are exposed here as host contracts.
// This keeps those behaviors explicit until their dependent C# models are integrated.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace GameOfGeeM2.CSharp.ClientHge;

public enum ClientSceneKind
{
    None,
    Welcome,
    Login,
    SelectCharacter,
    LoginNotice,
    Play
}

public enum ClientMainResource
{
    PluginManager,
    UserCenterManager,
    UpdateEngine,
    ConfigDialogPlugin,
    MerchantImageIndex,
    AutoPickupList,
    ItemDescriptions,
    ItemDescriptionTop,
    SkillDescriptions,
    SkillUpgradeDescriptions,
    SpecialItemDescriptions,
    TitleItemDescriptions,
    WebPanels,
    UnbindItemLists,
    CustomUnbindItemLists,
    SpecialCommandList,
    ProcessMessageList,
    HintWindows,
    DrawScreen,
    WelcomeScene,
    LoginScene,
    SelectCharacterScene,
    PlayScene,
    LoginNoticeScene,
    SavedItemLists,
    SellStorageItemLists,
    SellStorageExtendedItemLists,
    SellTitleItems,
    SellMagicLists,
    SellInnerMagicLists,
    SellContinuousMagicLists,
    SellPetLists,
    MenuItems,
    LegendMap,
    MapDescriptions,
    ImageEvents,
    TextureFonts,
    GameImageCache,
    StandardItemLists,
    ModuleLists,
    ProcessBlacklist,
    SocketBuffers,
    ClientBuffers,
    SynchronizationPrimitives
}

/// <summary>
/// Host boundary for the VCL, HGE, Delphi global state, and gameplay services used by
/// TfrmMain. Implementations should map each callback to the corresponding migrated
/// subsystem rather than supplying placeholder game behavior.
/// </summary>
public interface IClientMainHost
{
    bool IsTerminated { get; }
    bool ApplicationTerminated { get; }
    bool IsApplicationExitRequested { get; }
    bool IsDeviceInitialized { get; }
    bool IsCanvasReady { get; }
    bool IsCanvasActive { get; }
    bool IsMinimized { get; }
    bool IsPlaying { get; }
    bool IsMainTimerEnabled { get; }
    bool IsIocpRunGate { get; }
    bool IsMainSocketConnected { get; }
    bool IsMultiThreadRender { get; }
    bool IsUserCenterLoginMode { get; }
    bool IsUpdateGateConfigured { get; }
    int ScreenWidth { get; }
    int ScreenHeight { get; }
    int UpdateGatePort { get; }
    ClientSceneKind CurrentScene { get; }
    long TickCount64 { get; }

    // FormCreate: directories, global message tables, process lists, timers and hooks.
    void InitializeFormState();
    void CreateRequiredDirectories(IReadOnlyList<string> relativeDirectories);
    void InitializeServerMessageHandlers();
    void RegisterApplicationExceptionHandler(Action<Exception> handler);
    void RegisterApplicationMessageHandler(Func<uint, nuint, nint, bool> handler);
    void InitializeCursorAndWindowPolicy();
    void InitializeClientBuffersAndLists();
    void TryConnectUpdateGate(string address, int port);
    string UpdateGateAddress { get; }
    void SetUpdateGateRetryTick(long tick);
    void InitializeProcessModuleScan();
    void SetRandomSeed();
    void SetInitialApplicationState(int width, int height, int gridWidth, int gridHeight,
        int centerX, int centerY);
    void SetApplicationTitle(string title);
    string ApplicationTitle { get; }

    // DeviceInitialize: renderer, sound, networking and UI bootstrap.
    void ConfigureCanvasCallbacks(Action initialize, Action finalize);
    void Log(string message);
    void LoadPlugins();
    bool InitializeCanvas();
    void ShowCanvasInitializationError();
    void TerminateApplication();
    void InitializeUserCenter();
    void LoadSoundLists();
    string MainServerAddress { get; }
    int MainServerPort { get; }
    void ConnectMainServer(string address, int port);
    void SetUserCenterServer(string address, int port);
    void InitializeSceneObjects();
    void InitializeDeviceRenderTargetsAndScreenLayout();
    void InitializeImageEvents();
    bool LoadAndInitializeGameUi(out string loadedFile, out string failure);
    void AttachFormInputAndCloseHandlers();
    void ChangeScene(ClientSceneKind scene);
    void ShowVersionImage();
    void InitializeOptionalConfigurationDialog();
    void InitializePluginsForDevice();
    void InitializeBackgroundAndSound();
    void EnableSpeedHackTimer(int intervalMilliseconds);
    void EnableMainTimers();
    void StartRenderThread();
    void EnableRenderTimer();
    void RegisterIdleHandler(Action idleHandler);
    void SetDeviceInitialized(bool value);
    void DisableStartupTimers();

    // Main loop and callbacks.
    void ProcessKeyMessages();
    void UpdateGameUi();
    void UpdateDrawScreen();
    void RunGameplayThreadTick();
    void CloseEmbeddedBrowserPanels();
    void RenderPlaySceneTileMap(bool force);
    void RenderPlaySceneLighting();
    void RenderGuideOverlay();
    void RenderScene(ClientSceneKind scene, bool renderToTarget);
    void RenderControls(ClientSceneKind scene);
    void FreeOldMemory();
    void ProcessNetworkAndClientTimers();
    void ProcessInputKeyDown(int key, int modifiers);
    void ProcessInputKeyPress(int key);
    void ProcessInputKeyUp(int key, int modifiers);
    void OpenChatForFocusedActorIfEnabled();
    void ProcessInputMouseDown(int button, int modifiers, int x, int y);
    void ProcessInputMouseMove(int modifiers, int x, int y);
    void ProcessInputMouseUp(int button, int modifiers, int x, int y);
    void ProcessInputMouseWheel(int delta, int x, int y);

    // Shutdown / teardown.
    bool ConfirmQuitToDesktop();
    void SendIocpApplicationExit();
    void SaveBagAndCloseChildWindows();
    void StopRenderThread();
    void DisableRenderTimer();
    void CloseMainSocket();
    void FinalizeCanvas();
    void FinalizeDeviceResources();
    void RestoreCanvasDevice();
    void SetWaitForIocpExit(bool value);
    void SetApplicationExitRequested(bool value);
    void ClearAntiPlugCallback();
    void StopAndJoinBlacklistCheck();
    void RestoreScreenMode();
    void ClearAudioState();
    void StopClientTimers();
    void DisposeResource(ClientMainResource resource);
}

/// <summary>
/// Lifecycle and scheduling port for Delphi TfrmMain. The render/update loop is driven
/// by a host timer or render thread; VCL's Application.OnIdle is represented by
/// <see cref="OnIdle"/>. Instances are single-start and make teardown idempotent.
/// </summary>
public sealed class ClMain : IDisposable
{
    private static readonly string[] RequiredDirectories = ["debug", "Data", "Map", "Wav"];

    private static readonly ClientMainResource[] TeardownOrder =
    [
        ClientMainResource.PluginManager,
        ClientMainResource.UserCenterManager,
        ClientMainResource.UpdateEngine,
        ClientMainResource.ConfigDialogPlugin,
        ClientMainResource.MerchantImageIndex,
        ClientMainResource.AutoPickupList,
        ClientMainResource.ItemDescriptions,
        ClientMainResource.ItemDescriptionTop,
        ClientMainResource.SkillDescriptions,
        ClientMainResource.SkillUpgradeDescriptions,
        ClientMainResource.SpecialItemDescriptions,
        ClientMainResource.TitleItemDescriptions,
        ClientMainResource.WebPanels,
        ClientMainResource.UnbindItemLists,
        ClientMainResource.CustomUnbindItemLists,
        ClientMainResource.SpecialCommandList,
        ClientMainResource.ProcessMessageList,
        ClientMainResource.HintWindows,
        ClientMainResource.DrawScreen,
        ClientMainResource.WelcomeScene,
        ClientMainResource.LoginScene,
        ClientMainResource.SelectCharacterScene,
        ClientMainResource.PlayScene,
        ClientMainResource.LoginNoticeScene,
        ClientMainResource.SavedItemLists,
        ClientMainResource.SellStorageItemLists,
        ClientMainResource.SellStorageExtendedItemLists,
        ClientMainResource.SellTitleItems,
        ClientMainResource.SellMagicLists,
        ClientMainResource.SellInnerMagicLists,
        ClientMainResource.SellContinuousMagicLists,
        ClientMainResource.SellPetLists,
        ClientMainResource.MenuItems,
        ClientMainResource.LegendMap,
        ClientMainResource.MapDescriptions,
        ClientMainResource.ImageEvents,
        ClientMainResource.TextureFonts,
        ClientMainResource.GameImageCache,
        ClientMainResource.StandardItemLists,
        ClientMainResource.ModuleLists,
        ClientMainResource.ProcessBlacklist,
        ClientMainResource.SocketBuffers,
        ClientMainResource.ClientBuffers,
        ClientMainResource.SynchronizationPrimitives
    ];

    private readonly IClientMainHost _host;
    private readonly object _renderLock = new();
    private int _started;
    private int _disposed;
    private int _deviceReady;
    private int _closeQueryPrepared;
    private int _shutdownCompleted;
    private int _awaitingIocpExit;
    private long _lastRunTick;
    private long _receiveBufferTick;

    public ClMain(IClientMainHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public bool IsDeviceReady => Volatile.Read(ref _deviceReady) != 0;
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;
    public long LastRunTick => Interlocked.Read(ref _lastRunTick);
    public long ExitReceiveTick => Interlocked.Read(ref _receiveBufferTick);

    /// <summary>Equivalent of FormCreate's application/global state bootstrap.</summary>
    public void FormCreate()
    {
        ThrowIfDisposed();
        if (Interlocked.Exchange(ref _started, 1) != 0)
            throw new InvalidOperationException("ClMain has already been started.");

        _host.InitializeFormState();
        _host.InitializeCursorAndWindowPolicy();
        _host.CreateRequiredDirectories(RequiredDirectories);
        _host.InitializeServerMessageHandlers();
        _host.InitializeClientBuffersAndLists();
        _host.RegisterApplicationExceptionHandler(OnProgramException);
        _host.RegisterApplicationMessageHandler(AppMessage);

        // The Delphi unit logs but tolerates an unavailable optional update gateway.
        if (_host.IsUpdateGateConfigured && _host.UpdateGatePort > 0)
        {
            _host.SetUpdateGateRetryTick(_host.TickCount64);
            try
            {
                _host.TryConnectUpdateGate(_host.UpdateGateAddress, _host.UpdateGatePort);
            }
            catch (Exception exception)
            {
                OnProgramException(exception);
                _host.Log("连接微端出错");
            }
        }

        _host.SetRandomSeed();
        Interlocked.Exchange(ref _lastRunTick, _host.TickCount64);

        var width = _host.ScreenWidth;
        var height = _host.ScreenHeight;
        const int unitX = 48;
        const int unitY = 32;
        var widthGrid = (int)Math.Round((width + 64d) / unitX, MidpointRounding.ToEven);
        if (widthGrid % 2 > 0) widthGrid++;
        widthGrid /= 2;
        var heightGrid = (int)Math.Round(height / (double)unitY / 2d, MidpointRounding.ToEven);
        var centerX = (widthGrid - 1) * unitX + 4;
        var centerY = (heightGrid - 2) * unitY - unitY / 2;
        _host.SetInitialApplicationState(width, height, widthGrid, heightGrid, centerX, centerY);
        _host.SetApplicationTitle(_host.ApplicationTitle);

        // FormCreate owns the scene objects and canvas. Canvas.Initialize invokes the
        // attached DeviceInitialize callback, just as THGECanvas.OnInitialize does.
        _host.InitializeSceneObjects();
        _host.ConfigureCanvasCallbacks(() => { DeviceInitialize(); }, DeviceFinalize);
        _host.LoadPlugins();
        if (!_host.InitializeCanvas())
        {
            _host.ShowCanvasInitializationError();
            _host.TerminateApplication();
            return;
        }
        if (_host.IsApplicationExitRequested || _host.IsTerminated)
            return;
        if (!IsDeviceReady)
        {
            _host.SetApplicationExitRequested(true);
            _host.TerminateApplication();
            return;
        }

        if (_host.IsUserCenterLoginMode)
            _host.InitializeUserCenter();
        _host.LoadSoundLists();
        if (!_host.IsUserCenterLoginMode)
            _host.ConnectMainServer(_host.MainServerAddress, _host.MainServerPort);
        else
            _host.SetUserCenterServer(_host.MainServerAddress, _host.MainServerPort);

        _host.InitializeProcessModuleScan();
    }

    /// <summary>THGECanvas.OnInitialize: initialize render targets, scenes, GUI and timers.</summary>
    public bool DeviceInitialize()
    {
        ThrowIfDisposed();
        if (Volatile.Read(ref _started) == 0)
            throw new InvalidOperationException("Call FormCreate before DeviceInitialize.");
        if (IsDeviceReady) return true;

        _host.SetDeviceInitialized(false);
        _host.Log("DeviceInitialize: begin");
        try
        {
            _host.InitializeDeviceRenderTargetsAndScreenLayout();
            _host.InitializeImageEvents();

            if (!_host.LoadAndInitializeGameUi(out var loadedFile, out var failure))
            {
                _host.Log($"[UILoad] Game UI initialization failed. File: {loadedFile}; error: {failure}");
                _host.SetApplicationExitRequested(true);
                _host.DisableStartupTimers();
                _host.TerminateApplication();
                return false;
            }

            _host.AttachFormInputAndCloseHandlers();
            _host.ChangeScene(ClientSceneKind.Welcome);
            _host.ShowVersionImage();
            TryOptional(_host.InitializeOptionalConfigurationDialog, "ConfigDlgManage.Initialize");
            TryOptional(_host.InitializePluginsForDevice, "HookInitialize");
            _host.InitializeBackgroundAndSound();

            _host.EnableSpeedHackTimer(10_000);
            _host.EnableMainTimers();
            Volatile.Write(ref _deviceReady, 1);
            _host.SetDeviceInitialized(true);

            if (_host.IsMultiThreadRender)
                _host.StartRenderThread();
            else
            {
                _host.EnableRenderTimer();
                TimerRenderTick();
            }

            _host.RegisterIdleHandler(OnIdle);
            _host.Log("DeviceInitialize: ready");
            return true;
        }
        catch (Exception exception)
        {
            OnProgramException(exception);
            _host.SetApplicationExitRequested(true);
            _host.SetDeviceInitialized(false);
            Volatile.Write(ref _deviceReady, 0);
            _host.DisableStartupTimers();
            _host.TerminateApplication();
            return false;
        }
    }

    /// <summary>THGECanvas.OnFinalize cleanup for render-target and device-bound state.</summary>
    public void DeviceFinalize()
    {
        if (Interlocked.Exchange(ref _deviceReady, 0) == 0) return;
        _host.SetDeviceInitialized(false);
        Guard("DeviceFinalize", _host.FinalizeDeviceResources);
    }

    /// <summary>Source's Application.OnIdle callback: mark done, then process queued input.</summary>
    public void OnIdle()
    {
        if (_host.IsApplicationExitRequested || _host.IsTerminated) return;
        Guard("ProcessKeyMessages", _host.ProcessKeyMessages);
    }

    /// <summary>Scene/UI updates; each Delphi try/except boundary is preserved separately.</summary>
    public void ProcessEvent()
    {
        if (_host.IsApplicationExitRequested) return;

        if (!_host.IsMultiThreadRender)
            Guard("ProcessKeyMessages", _host.ProcessKeyMessages);
        Guard("FrmDlg.UpDate", _host.UpdateGameUi);
        Guard("DScreen.UpDate", _host.UpdateDrawScreen);
    }

    /// <summary>
    /// Host-supplied drawing callbacks mirror the source's scene, map, lighting,
    /// guide and control passes. Any render exception is logged without killing the loop.
    /// </summary>
    public void TimerEvent()
    {
        if (_host.IsApplicationExitRequested) return;
        var errorStage = 0;
        try
        {
            errorStage = 1;
            var scene = _host.CurrentScene;
            if (scene == ClientSceneKind.None || !_host.IsCanvasReady) return;

            errorStage = 2;
            if (!_host.IsCanvasActive || _host.IsMinimized) return;

            if (scene == ClientSceneKind.Play)
            {
                errorStage = 3;
                _host.RenderPlaySceneTileMap(force: false);
                errorStage = 4;
                _host.RenderPlaySceneLighting();
                errorStage = 5;
                _host.RenderGuideOverlay();
            }

            errorStage = 6;
            _host.RenderScene(scene, renderToTarget: true);
            errorStage = 7;
            _host.RenderControls(scene);
        }
        catch (Exception exception)
        {
            _host.Log($"TimerEvent render failed at stage {errorStage}: {exception.Message}");
        }
    }

    /// <summary>15ms non-threaded render timer and the common 10ms tick gate for render worker.</summary>
    public void TimerRenderTick()
    {
        if (_host.ApplicationTerminated || _host.IsApplicationExitRequested)
        {
            _host.DisableRenderTimer();
            return;
        }

        Guard("ProcessKeyMessages", _host.ProcessKeyMessages);
        var now = _host.TickCount64;
        var previous = Interlocked.Read(ref _lastRunTick);
        if (unchecked(now - previous) < 15) return;
        Interlocked.Exchange(ref _lastRunTick, now);

        if (_host.IsMultiThreadRender)
        {
            Guard("render callback lock", () =>
            {
                lock (_renderLock)
                {
                    ProcessEvent();
                    TimerEvent();
                    Guard("FreeMemorys", _host.FreeOldMemory);
                }
            });
        }
        else
        {
            ProcessEvent();
            TimerEvent();
            Guard("FreeMemorys", _host.FreeOldMemory);
        }
    }

    /// <summary>Network timer callback, including the source's five-second IOCP exit wait.</summary>
    public void Timer1Tick()
    {
        if (_host.IsApplicationExitRequested) return;
        if (Volatile.Read(ref _awaitingIocpExit) != 0 &&
            unchecked(_host.TickCount64 - Interlocked.Read(ref _receiveBufferTick)) >= 5_000)
        {
            CompleteShutdown(saveBagAndCloseWindows: true, closeSocketDuringQuery: true);
            _host.TerminateApplication();
            return;
        }

        Guard("Timer1Timer network/client work", _host.ProcessNetworkAndClientTimers);
    }

    /// <summary>JvThreadTimer callback: DoThreadRun advances actors/actions outside the render loop.</summary>
    public void GameplayThreadTick()
    {
        if (_host.IsApplicationExitRequested) return;
        Guard("DoThreadRun", _host.RunGameplayThreadTick);
    }

    /// <summary>
    /// VCL FormCloseQuery replacement. Returns true when close may proceed; false means
    /// the UI should cancel closing while waiting for the gate or after user cancellation.
    /// </summary>
    public bool FormCloseQuery()
    {
        ThrowIfDisposed();
        if (_host.IsPlaying && _host.IsMainTimerEnabled)
        {
            Guard("RzToolButtonBackGameClick", _host.CloseEmbeddedBrowserPanels);
            if (!_host.IsApplicationExitRequested && !_host.ConfirmQuitToDesktop()) return false;
            Interlocked.Exchange(ref _receiveBufferTick, _host.TickCount64);
            _host.SendIocpApplicationExit();
            if (_host.IsIocpRunGate && _host.IsMainSocketConnected)
            {
                Volatile.Write(ref _awaitingIocpExit, 1);
                _host.SetWaitForIocpExit(true);
                return false;
            }

            PrepareCloseQueryShutdown(saveBagAndCloseWindows: true, closeSocket: true);
            return true;
        }

        PrepareCloseQueryShutdown(saveBagAndCloseWindows: false, closeSocket: false);
        return true;
    }

    /// <summary>Final VCL FormClose path; safe when FormCloseQuery has already stopped resources.</summary>
    public void FormClose()
    {
        if (IsDisposed) return;
        CompleteShutdown();
        Dispose();
    }

    /// <summary>
    /// FormDestroy cleanup. Per-resource callbacks are ordered to match ownership in the
    /// Delphi unit and allow the host to release only resources it actually created.
    /// </summary>
    public void FormDestroy()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try
        {
            _host.StopAndJoinBlacklistCheck();
        }
        catch (Exception exception)
        {
            _host.Log($"Blacklist-check shutdown failed: {exception.Message}");
        }

        foreach (var resource in TeardownOrder)
        {
            try
            {
                _host.DisposeResource(resource);
            }
            catch (Exception exception)
            {
                _host.Log($"Dispose {resource} failed: {exception.Message}");
            }
        }
    }

    public void Dispose() => FormDestroy();

    public void KeyDown(int key, int modifiers) => Guard("FormKeyDown", () => _host.ProcessInputKeyDown(key, modifiers));
    public void KeyUp(int key, int modifiers) => Guard("FormKeyUp", () => _host.ProcessInputKeyUp(key, modifiers));
    public void MouseDown(int button, int modifiers, int x, int y) => Guard("FormMouseDown", () => _host.ProcessInputMouseDown(button, modifiers, x, y));
    public void MouseMove(int modifiers, int x, int y) => Guard("FormMouseMove", () => _host.ProcessInputMouseMove(modifiers, x, y));
    public void MouseUp(int button, int modifiers, int x, int y) => Guard("FormMouseUp", () => _host.ProcessInputMouseUp(button, modifiers, x, y));
    public void MouseWheel(int delta, int x, int y) => Guard("FormMouseWheel", () => _host.ProcessInputMouseWheel(delta, x, y));

    private bool AppMessage(uint message, nuint wParam, nint lParam)
    {
        // SC_RESTORE in the Delphi window procedure restores sound, display mode and device.
        const uint WmKeyDown = 0x0100;
        const uint WmKeyUp = 0x0101;
        const uint WmSysCommand = 0x0112;
        const nuint ScRestore = 0xF120;
        const nuint VkTab = 0x09;
        if (message == WmKeyDown && wParam == VkTab)
        {
            var key = (int)wParam;
            Guard("WM_KEYDOWN/VK_TAB", () =>
            {
                _host.ProcessInputKeyDown(key, 0);
                _host.ProcessInputKeyPress(key);
            });
        }
        else if (message == WmKeyUp)
        {
            if (wParam == VkTab)
                Guard("WM_KEYUP/VK_TAB", _host.OpenChatForFocusedActorIfEnabled);
        }

        if (message == WmSysCommand && (wParam & 0xFFF0u) == ScRestore)
        {
            Guard("restore display/device", () =>
            {
                _host.RestoreScreenMode();
                _host.RestoreCanvasDevice();
            });
        }
        return false;
    }

    private void OnProgramException(Exception exception) =>
        _host.Log($"[Client exception] {exception.GetType().Name}: {exception.Message}");

    private void Guard(string operation, Action action)
    {
        try { action(); }
        catch (Exception exception) { _host.Log($"{operation}: {exception.GetType().Name}: {exception.Message}"); }
    }

    private void TryOptional(Action action, string operation) => Guard(operation, action);

    private void CompleteShutdown(bool saveBagAndCloseWindows = false, bool closeSocketDuringQuery = false)
    {
        if (Interlocked.Exchange(ref _shutdownCompleted, 1) != 0) return;
        PrepareCloseQueryShutdown(saveBagAndCloseWindows, closeSocketDuringQuery);

        // Delphi's FormClose owns these final application-wide resources. Keeping this
        // phase separate leaves them available while a close query waits for IOCP.
        _host.ClearAntiPlugCallback();
        _host.SetApplicationExitRequested(true);
        _host.SetWaitForIocpExit(false);
        Volatile.Write(ref _awaitingIocpExit, 0);
        if (_host.IsMultiThreadRender)
            Guard("RenderThread.Terminate", _host.StopRenderThread);
        else
        {
            Guard("TimerRender.Enabled := False", _host.DisableRenderTimer);
        }

        Guard("CSocket.Close", _host.CloseMainSocket);
        Guard("Timer1/MouseTimer.Enabled := False", _host.StopClientTimers);
        Guard("g_BassSound.Clear", _host.ClearAudioState);
        Guard("RestoreScreenMode", _host.RestoreScreenMode);
        Guard("GameCanvas.Finalize", _host.FinalizeCanvas);
        Volatile.Write(ref _deviceReady, 0);
        _host.SetDeviceInitialized(false);
    }

    private void PrepareCloseQueryShutdown(bool saveBagAndCloseWindows, bool closeSocket)
    {
        if (Interlocked.Exchange(ref _closeQueryPrepared, 1) != 0) return;
        _host.ClearAntiPlugCallback();
        _host.SetApplicationExitRequested(true);
        _host.SetWaitForIocpExit(false);
        Volatile.Write(ref _awaitingIocpExit, 0);

        if (saveBagAndCloseWindows)
        {
            try { _host.SaveBagAndCloseChildWindows(); }
            catch (Exception exception) { _host.Log($"Save/close child windows: {exception.Message}"); }
        }

        if (_host.IsMultiThreadRender)
            Guard("RenderThread.Terminate", _host.StopRenderThread);
        else
            Guard("TimerRender.Enabled := False", _host.DisableRenderTimer);

        if (closeSocket)
            Guard("CSocket.Close", _host.CloseMainSocket);
        Guard("GameCanvas.Finalize", _host.FinalizeCanvas);
    }

    private void ThrowIfDisposed()
    {
        if (IsDisposed) throw new ObjectDisposedException(nameof(ClMain));
    }
}
