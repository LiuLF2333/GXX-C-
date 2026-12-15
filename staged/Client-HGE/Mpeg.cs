using System;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>The subset of a VCL playback control consumed by the legacy MPEG player.</summary>
public interface IMpegPlayWindow
{
    nint Handle { get; }
    int Width { get; }
    int Height { get; }
}

/// <summary>
/// Host boundary for the DirectShow COM graph used by TMPEG. A Windows host can implement
/// this with FilterGraph/IMediaControl/IVideoWindow; tests can provide an in-memory backend.
/// </summary>
public interface IMpegGraphBackend
{
    bool Initialize();
    bool RenderFile(string fileName);
    void SetVideoOwner(nint owner);
    void SetVideoWindowStyle(uint style);
    void SetVideoWindowPosition(int x, int y, int width, int height);
    void Run();
    void Pause();
    void Stop();
    void Close();
}

/// <summary>Managed behavior port of Client-HGE/Mpeg.pas TMPEG.</summary>
public sealed class TMPEG : IDisposable
{
    // WS_CHILD | WS_CLIPSIBLINGS, matching the source's VMR/DirectShow video child window.
    public const uint ChildVideoWindowStyle = 0x40000000u | 0x04000000u;

    private readonly Func<IMpegGraphBackend> _createBackend;
    private readonly IMpegPlayWindow? _movieWindow;
    private IMpegGraphBackend? _backend;
    private bool _boInit;
    private bool _boPlay;
    private bool _disposed;

    public TMPEG(IMpegPlayWindow? playWindow, Func<IMpegGraphBackend> createBackend)
    {
        _movieWindow = playWindow;
        _createBackend = createBackend ?? throw new ArgumentNullException(nameof(createBackend));
        // Delphi's constructor initialized the COM interfaces to nil and left boInit false.
    }

    public bool IsInitialized => _boInit;
    public bool IsPlaying => _boPlay;

    private bool Init()
    {
        _backend ??= _createBackend();
        return _backend.Initialize();
    }

    /// <summary>
    /// Starts the requested file. The legacy Pascal implementation initializes Result to
    /// False and never changes it, even after Run; that return-value quirk is retained.
    /// Inspect <see cref="IsPlaying"/> to observe whether the graph was started.
    /// </summary>
    public bool Play(string fileName)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(fileName);
        _boInit = Init();

        // The original passes an ACP-to-wide conversion to RenderFile. The backend receives
        // the managed path and is responsible for the platform's native path conversion.
        if (_backend is null || !_backend.RenderFile(fileName))
            return false;

        if (_movieWindow is not null)
        {
            _backend.SetVideoOwner(_movieWindow.Handle);
            _backend.SetVideoWindowStyle(ChildVideoWindowStyle);
            _backend.SetVideoWindowPosition(0, 0, _movieWindow.Width, _movieWindow.Height);
        }

        // Delphi ignored the HRESULT from Run and set boPlay regardless.
        _backend.Run();
        _boPlay = true;
        return false;
    }

    public void Pause()
    {
        ThrowIfDisposed();
        // As in the source, Pause assumes the media-control interface has been initialized.
        (_backend ?? throw new InvalidOperationException("The media graph has not been created.")).Pause();
    }

    public void Stop()
    {
        ThrowIfDisposed();
        if (!_boInit)
            return;

        _backend?.Stop();
        Close();
    }

    private void Close()
    {
        // TMPEG.Close always calls CoUninitialize, even if graph initialization failed. The
        // host backend owns matching COM release/uninitialize details and must tolerate this.
        // It also stops IMediaControl when that interface exists. Stop() consequently reaches
        // Stop twice in the original unit: once directly, once from Close().
        _backend?.Stop();
        _backend?.Close();
        _backend = null;
        _boInit = false;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(TMPEG));
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        Close();
        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
