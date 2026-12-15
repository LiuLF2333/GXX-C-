using GameOfGeeM2.CSharp.ClientHge;

var backend = new FakeBackend();
var window = new FakeWindow { Handle = (nint)0x1234, Width = 640, Height = 480 };
var player = new TMPEG(window, () => backend);

// Source quirk: Play returns False even after a successful graph start.
if (player.Play("music.mp3")) throw new Exception("Delphi return-value behavior changed.");
if (!player.IsInitialized || !player.IsPlaying) throw new Exception("Graph state was not advanced.");
if (backend.RenderedPath != "music.mp3") throw new Exception("RenderFile path mismatch.");
if (backend.Owner != window.Handle || backend.Style != TMPEG.ChildVideoWindowStyle ||
    backend.Position != (0, 0, 640, 480)) throw new Exception("Video child window setup mismatch.");
if (backend.Events.SequenceEqual(new[] { "initialize", "render", "owner", "style", "position", "run" }) is false)
    throw new Exception("Graph call order changed.");

player.Pause();
if (backend.Events[^1] != "pause") throw new Exception("Pause was not forwarded.");
player.Stop();
if (player.IsInitialized || backend.Events[^2] != "stop" || backend.Events[^1] != "close")
    throw new Exception("Stop/close lifecycle mismatch.");

var failedBackend = new FakeBackend { RenderResult = false };
using var failed = new TMPEG(null, () => failedBackend);
if (failed.Play("bad.mp3") || failed.IsPlaying || failedBackend.Events.Contains("run"))
    throw new Exception("Failed render must not start playback.");

using var disposed = new TMPEG(null, () => new FakeBackend());
disposed.Dispose();
try { disposed.Play("after-dispose.mp3"); throw new Exception("Disposed player accepted Play."); }
catch (ObjectDisposedException) { }

Console.WriteLine("Mpeg DirectShow coordination checks passed.");

sealed class FakeWindow : IMpegPlayWindow
{
    public nint Handle { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
}

sealed class FakeBackend : IMpegGraphBackend
{
    public List<string> Events { get; } = new();
    public bool RenderResult { get; init; } = true;
    public string? RenderedPath { get; private set; }
    public nint Owner { get; private set; }
    public uint Style { get; private set; }
    public (int X, int Y, int Width, int Height) Position { get; private set; }
    public bool Initialize() { Events.Add("initialize"); return true; }
    public bool RenderFile(string fileName) { Events.Add("render"); RenderedPath = fileName; return RenderResult; }
    public void SetVideoOwner(nint owner) { Events.Add("owner"); Owner = owner; }
    public void SetVideoWindowStyle(uint style) { Events.Add("style"); Style = style; }
    public void SetVideoWindowPosition(int x, int y, int width, int height)
    { Events.Add("position"); Position = (x, y, width, height); }
    public void Run() => Events.Add("run");
    public void Pause() => Events.Add("pause");
    public void Stop() => Events.Add("stop");
    public void Close() => Events.Add("close");
}
