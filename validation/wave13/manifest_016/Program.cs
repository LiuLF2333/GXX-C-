using System.Buffers.Binary;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

// Login.cs is directly compiled by this project. Its source-defined defaults remain
// available without invoking the native profile APIs in this focused regression check.
var zone = new GameZone();
Check(zone.GamePlanFile == "Newopui.pak" && zone.ResourceDir == "Resources"
      && zone.ServerPort == 7000 && zone.RunGatePassword == "GxxM2",
    "Login GameZone retains the source-backed launcher defaults");
Check(new ScreenMode(800, 600).ToString() == "800*600",
    "Login screen mode display format remains width*height");

// MapUnit.pas declares packed record widths and header offsets used by MapFileCodec.
Check(MapFileCodec.RecordSize(MapFormat.Standard) == 12
      && MapFileCodec.RecordSize(MapFormat.New) == 14
      && MapFileCodec.RecordSize(MapFormat.Return) == 36
      && MapFileCodec.RecordSize(MapFormat.Korean) == 15,
    "MapUnit packed map record widths");
byte[] mapHeader = new byte[54];
BinaryPrimitives.WriteUInt16LittleEndian(mapHeader, 320);
BinaryPrimitives.WriteUInt16LittleEndian(mapHeader.AsSpan(2), 240);
MapHeaderInfo decoded = MapFileCodec.ReadHeader(new MemoryStream(mapHeader));
Check(decoded.Format == MapFormat.Standard && decoded.Width == 320 && decoded.Height == 240
      && decoded.DataOffset == 52,
    "MapUnit standard header dimensions and packed data offset");

// The Pascal constructor adjusts the spell origin once, after its case-specific setup.
var magicRuntime = new FakeMagicRuntime();
MagicEffectRuntime.Current = magicRuntime;
var id81 = new TMagicEff(81, 5, 200, 300, 400, 500, TMagicEffectType.mtFly, false, 0);
var id82 = new TMagicEff(82, 6, 200, 300, 400, 500, TMagicEffectType.mtFly, false, 0);
var id83 = new TMagicEff(83, 7, 200, 300, 400, 500, TMagicEffectType.mtFly, false, 0);
Check((id81.fireX, id81.fireY) == (116, 310), "magic 81 source origin shifts once");
Check((id82.fireX, id82.fireY) == (200, 300), "magic 82 leaves the source origin unchanged");
Check((id83.fireX, id83.fireY) == (140, 230), "magic 83 source origin shifts once");
Check(id81.bt81 == 1 && id82.bt81 == 2 && id83.bt81 == 3
      && id81.MagExplosionBase == 190 && id83.MagExplosionBase == 190,
    "special magic IDs retain their constructor branch state");
Check(magicRuntime.Sounds.SequenceEqual([8208, 8208, 8208]),
    "magic IDs 81 through 83 play the source sound once each");
MagicEffectRuntime.Current = null;

// Mpeg.pas returns False even when RenderFile and Run succeed, and sets a child video window.
var backend = new FakeMpegBackend();
var window = new FakeMpegWindow { Handle = (nint)0x1234, Width = 640, Height = 480 };
using (var player = new TMPEG(window, () => backend))
{
    Check(!player.Play("movie.mpg") && player.IsInitialized && player.IsPlaying,
        "Mpeg preserves the source return value and playback flags");
    Check(backend.RenderedFile == "movie.mpg" && backend.Owner == window.Handle
          && backend.Style == TMPEG.ChildVideoWindowStyle
          && backend.Position == (0, 0, 640, 480),
        "Mpeg renders and attaches the video child to the full host window");
    Check(backend.Events.SequenceEqual(["initialize", "render", "owner", "style", "position", "run"]),
        "Mpeg DirectShow calls retain source order");
    player.Pause();
    player.Stop();
    Check(backend.Events.TakeLast(4).SequenceEqual(["pause", "stop", "stop", "close"]),
        "Mpeg pause and Stop/Close lifecycle");
}

Console.WriteLine("Wave13 manifest 016 strict Release checks passed.");

sealed class FakeMagicRuntime : IMagicEffectRuntime
{
    public uint TickCount => 1000;
    public TActor? Self { get; } = new() { m_nCurrX = 90, m_nCurrY = 60, m_nRx = 10, m_nRy = 20 };
    public TGameImages? MagicImages { get; } = new(new EmptyImageLibrary());
    public TGameImages? ResolveImageLibrary(TMagicEffectType type, int serverMagicId) => MagicImages;
    public TGameImages? Magic2Images { get; } = new(new EmptyImageLibrary());
    public TGameImages? GetMonsterImage(int index) => null;
    public IActorCanvas Canvas { get; } = new EmptyCanvas();
    public List<int> Sounds { get; } = new();
    public void ScreenXYFromMapCell(int mapX, int mapY, out int screenX, out int screenY)
    { screenX = mapX * ClientActorConstants.UnitX; screenY = mapY * ClientActorConstants.UnitY; }
    public void MapCellFromScreenXY(int screenX, int screenY, out int mapX, out int mapY)
    { mapX = screenX / ClientActorConstants.UnitX; mapY = screenY / ClientActorConstants.UnitY; }
    public void RequestSurfaceLoad(TMagicEff effect, Action<object?> callback) => callback(null);
    public void PlaySound(int soundId) => Sounds.Add(soundId);
    public void PlaySound(int soundId, TActor owner) => Sounds.Add(soundId);
    public int Random(int exclusiveMaximum) => 0;
}

sealed class EmptyCanvas : IActorCanvas
{
    public bool Active => true;
    public bool Initialized => true;
    public void Draw(int x, int y, TTexture texture) { }
    public void Draw(int x, int y, (int X, int Y, int Width, int Height) source, TTexture texture) { }
    public void DrawBlend(int x, int y, TTexture texture) { }
}

sealed class EmptyImageLibrary : IActorImageLibrary
{
    public TTexture? GetCachedImage(int index, TColorEffect colorEffect, ref int offsetX, ref int offsetY) => null;
}

sealed class FakeMpegWindow : IMpegPlayWindow
{
    public nint Handle { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
}

sealed class FakeMpegBackend : IMpegGraphBackend
{
    public List<string> Events { get; } = new();
    public string? RenderedFile { get; private set; }
    public nint Owner { get; private set; }
    public uint Style { get; private set; }
    public (int X, int Y, int Width, int Height) Position { get; private set; }
    public bool Initialize() { Events.Add("initialize"); return true; }
    public bool RenderFile(string fileName) { Events.Add("render"); RenderedFile = fileName; return true; }
    public void SetVideoOwner(nint owner) { Events.Add("owner"); Owner = owner; }
    public void SetVideoWindowStyle(uint style) { Events.Add("style"); Style = style; }
    public void SetVideoWindowPosition(int x, int y, int width, int height)
    { Events.Add("position"); Position = (x, y, width, height); }
    public void Run() => Events.Add("run");
    public void Pause() => Events.Add("pause");
    public void Stop() => Events.Add("stop");
    public void Close() => Events.Add("close");
}
