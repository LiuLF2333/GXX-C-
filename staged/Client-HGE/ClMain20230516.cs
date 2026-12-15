using System;
using System.Threading;

namespace GameOfGeeM2.CSharp.ClientLifecycle;

/// <summary>
/// Host boundary for the long-running TRender thread from ClMain.pas. The source unit
/// is much larger than this isolated lifecycle slice and still depends on the Delphi
/// client, DirectX, scenes, sockets, and global state.
/// </summary>
public interface IClientRenderHost
{
    bool ApplicationTerminated { get; }
    bool AppExit { get; }
    bool RenderThreadTerminated { get; }
    uint TickCount { get; }
    uint RunTick { get; set; }
    void ProcessEvent();
    void TimerEvent();
    void FreeMemory();
    IDisposable? EnterTimerCriticalSection();
    void Sleep(int milliseconds);
    void Log(string message);
}

/// <summary>
/// Behavioral port of Delphi TRender.Execute. Tick subtraction is unsigned so the
/// 10 ms cadence continues across the DWORD millisecond counter wrap.
/// </summary>
public sealed class ClientRenderLoop
{
    private readonly IClientRenderHost _host;

    public ClientRenderLoop(IClientRenderHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <returns>false when a stop condition was already active; true after a pump.</returns>
    public bool PumpOnce()
    {
        if (_host.ApplicationTerminated || _host.RenderThreadTerminated || _host.AppExit)
            return false;

        try
        {
            _host.ProcessEvent();
        }
        catch (Exception error)
        {
            _host.Log("[Exception] ProcessEvent");
            _host.Log(error.Message);
        }

        uint now = _host.TickCount;
        if (unchecked(now - _host.RunTick) >= 10)
        {
            _host.RunTick = now;
            // Delphi only entered this lock in multi-thread render builds. Returning a
            // disposable lease lets the production adapter select that build behavior.
            using (_host.EnterTimerCriticalSection())
                _host.TimerEvent();

            try
            {
                _host.FreeMemory();
            }
            catch (Exception error)
            {
                _host.Log("[Exception] FreeMemorys");
                _host.Log(error.Message);
            }
        }
        else
        {
            _host.Sleep(1);
        }

        return true;
    }

    public void Run(CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested && PumpOnce())
        {
        }
    }
}

public enum ClientCloseDecision
{
    AllowClose,
    CancelClose
}

/// <summary>Host operations used by TfrmMain.FormCloseQuery/FormClose.</summary>
public interface IClientExitHost
{
    bool HasPlayer { get; }
    bool IsPlaying { get; }
    bool MainTimerEnabled { get; }
    bool AppExit { get; set; }
    bool IoCpRunGate { get; }
    bool MainSocketActive { get; }
    bool WaitAppExit { get; set; }

    void ReturnToGame();
    bool ConfirmQuit();
    void RefreshReceiveTick();
    void SendAppExitMessage();
    void ClearAntiPlugCallback();
    void SaveBagItems();
    void CloseAllWindows();
    void StopRenderThread();
    void DisableRenderTimer();
    void CloseMainSocket();
    void FinalizeCanvas();
    void ClearSound();
    void DisableBackgroundAndEffectsSound();
    void DisableMainTimer();
    void RestoreScreenMode();
    void OpenExitUrlIfConfigured();
}

/// <summary>
/// Port of the close-query and final close ordering. The caller invokes OnClose only
/// after QueryClose returns AllowClose, matching VCL's close event sequence.
/// </summary>
public sealed class ClientExitCoordinator
{
    private readonly IClientExitHost _host;
    private readonly bool _multiThreadRender;
    private readonly bool _requireMainTimerEnabled;

    public ClientExitCoordinator(
        IClientExitHost host,
        bool multiThreadRender,
        bool requireMainTimerEnabled = true)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _multiThreadRender = multiThreadRender;
        _requireMainTimerEnabled = requireMainTimerEnabled;
    }

    public ClientCloseDecision QueryClose()
    {
        if (_host.HasPlayer && _host.IsPlaying &&
            (!_requireMainTimerEnabled || _host.MainTimerEnabled))
        {
            _host.ReturnToGame();
            if (!_host.AppExit && !_host.ConfirmQuit())
                return ClientCloseDecision.CancelClose;

            _host.RefreshReceiveTick();
            _host.SendAppExitMessage();
            if (!_host.IoCpRunGate || !_host.MainSocketActive)
            {
                _host.ClearAntiPlugCallback();
                _host.AppExit = true;
                _host.SaveBagItems();
                _host.CloseAllWindows();
                StopRenderer();
                _host.CloseMainSocket();
                _host.FinalizeCanvas();
                return ClientCloseDecision.AllowClose;
            }

            _host.WaitAppExit = true;
            return ClientCloseDecision.CancelClose;
        }

        _host.AppExit = true;
        _host.ClearAntiPlugCallback();
        StopRenderer();
        _host.FinalizeCanvas();
        return ClientCloseDecision.AllowClose;
    }

    public void OnClose(bool testModeOpensExitUrl = false)
    {
        _host.ClearAntiPlugCallback();
        _host.AppExit = true;
        _host.CloseAllWindows();
        StopRenderer();
        _host.CloseMainSocket();
        _host.ClearSound();
        _host.AppExit = true;
        _host.DisableBackgroundAndEffectsSound();
        _host.DisableMainTimer();
        _host.RestoreScreenMode();
        _host.FinalizeCanvas();
        if (testModeOpensExitUrl)
            _host.OpenExitUrlIfConfigured();
    }

    private void StopRenderer()
    {
        if (_multiThreadRender)
            _host.StopRenderThread();
        else
            _host.DisableRenderTimer();
    }
}
