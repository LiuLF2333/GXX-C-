using GameOfGeeM2.CSharp.ClientHge;

// Delphi Init can fail on the final QueryInterface after obtaining the graph and media
// control. Play does not check boInit before RenderFile/Run, and Stop then returns early;
// destruction still closes the partially created interfaces.
var backend = new FakeBackend { InitializeResult = false };
var player = new TMPEG(null, () => backend);

if (player.Play("partial-init.mp3"))
    throw new Exception("The legacy Play result must remain false.");
if (player.IsInitialized || !player.IsPlaying)
    throw new Exception("Partial initialization must preserve the legacy split state.");
AssertEvents(backend, "initialize", "render", "run");

player.Stop();
AssertEvents(backend, "initialize", "render", "run");

player.Dispose();
AssertEvents(backend, "initialize", "render", "run", "stop", "close");

Console.WriteLine("Mpeg partial-initialization checks passed.");

static void AssertEvents(FakeBackend backend, params string[] expected)
{
    if (!backend.Events.SequenceEqual(expected))
        throw new Exception($"Expected [{string.Join(", ", expected)}], got [{string.Join(", ", backend.Events)}].");
}

sealed class FakeBackend : IMpegGraphBackend
{
    public bool InitializeResult { get; init; } = true;
    public List<string> Events { get; } = new();

    public bool Initialize() { Events.Add("initialize"); return InitializeResult; }
    public bool RenderFile(string fileName) { Events.Add("render"); return true; }
    public void SetVideoOwner(nint owner) => Events.Add("owner");
    public void SetVideoWindowStyle(uint style) => Events.Add("style");
    public void SetVideoWindowPosition(int x, int y, int width, int height) => Events.Add("position");
    public void Run() => Events.Add("run");
    public void Pause() => Events.Add("pause");
    public void Stop() => Events.Add("stop");
    public void Close() => Events.Add("close");
}
