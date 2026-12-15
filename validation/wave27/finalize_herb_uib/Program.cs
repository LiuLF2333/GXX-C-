using System.Reflection;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;
using GameOfGeeM2.CSharp.ClientHge.ReadResources;

string herbPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HerbActor.pas"));
string uibPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Uib.pas"));
Check(herbPas.Contains("procedure TCastleDoor.Finalize;", StringComparison.Ordinal) &&
      herbPas.Contains("procedure TWallStructure.Finalize;", StringComparison.Ordinal) &&
      herbPas.Contains("procedure TNewWallStructure.Finalize;", StringComparison.Ordinal),
    "Delphi HerbActor cache cleanup methods are present");
Check(uibPas.Contains("procedure TUibImages.Finalize;", StringComparison.Ordinal) &&
      uibPas.Contains("m_ImgArr[I].Surface", StringComparison.Ordinal) &&
      uibPas.Contains("m_ImgArr[I].Gray", StringComparison.Ordinal) &&
      uibPas.Contains("m_ImgArr[I].Bright", StringComparison.Ordinal),
    "Delphi UIB finalization releases all cached variants");

var centipede = new TCentipedeKingMon();
var castleDoor = new TCastleDoor();
var wall = new TWallStructure();
var newWall = new TNewWallStructure();
var centipedeSurface = new TTexture(8, 8);
var doorSurface = new TTexture(8, 8);
var wallSurface = new TTexture(8, 8);
var newWallSurface = new TTexture(8, 8);
SetField(typeof(TCentipedeKingMon), centipede, "AttackEffectSurface", centipedeSurface);
SetField(typeof(TCastleDoor), castleDoor, "EffectSurface", doorSurface);
SetField(typeof(TWallStructure), wall, "EffectSurface", wallSurface);
SetField(typeof(TWallStructure), wall, "BrokenSurface", new TTexture(8, 8));
SetField(typeof(TWallStructure), newWall, "EffectSurface", newWallSurface);
SetField(typeof(TWallStructure), newWall, "BrokenSurface", new TTexture(8, 8));

centipede.FinalizeActor();
castleDoor.FinalizeActor();
wall.FinalizeActor();
newWall.FinalizeActor();
Check(GetField(typeof(TCentipedeKingMon), centipede, "AttackEffectSurface") is null &&
      GetField(typeof(TCastleDoor), castleDoor, "EffectSurface") is null &&
      GetField(typeof(TWallStructure), wall, "EffectSurface") is null &&
      GetField(typeof(TWallStructure), wall, "BrokenSurface") is null &&
      GetField(typeof(TWallStructure), newWall, "EffectSurface") is null &&
      GetField(typeof(TWallStructure), newWall, "BrokenSurface") is null,
    "reusable FinalizeActor releases each derived cache reference through the virtual hook");

// FinalizeActor is the reusable graphics-reset path. Verify the object can receive
// another cache reference and later release it through deterministic IDisposable.
SetField(typeof(TCentipedeKingMon), centipede, "AttackEffectSurface", new TTexture(8, 8));
SetField(typeof(TCastleDoor), castleDoor, "EffectSurface", new TTexture(8, 8));
SetField(typeof(TWallStructure), wall, "EffectSurface", new TTexture(8, 8));
SetField(typeof(TWallStructure), wall, "BrokenSurface", new TTexture(8, 8));
IDisposable[] actors = [centipede, castleDoor, wall, newWall];
foreach (IDisposable actor in actors) actor.Dispose();
foreach (IDisposable actor in actors) actor.Dispose();
Check(GetField(typeof(TCentipedeKingMon), centipede, "AttackEffectSurface") is null &&
      GetField(typeof(TCastleDoor), castleDoor, "EffectSurface") is null &&
      GetField(typeof(TWallStructure), wall, "EffectSurface") is null &&
      GetField(typeof(TWallStructure), wall, "BrokenSurface") is null,
    "Dispose releases derived references and is safe to call repeatedly");

var decoder = new Decoder();
var renderer = new Renderer();
var images = new TUibImages(decoder, renderer, tickCount: () => 1000);
images.Initialize();
int imageIndex = images.GetIndexByName("standalone.dib");
Check(images.GetCachedImage(imageIndex, out _, out _) is not null &&
      images.GetCachedGrayImage(imageIndex, out _, out _) is not null &&
      images.GetCachedBrightImage(imageIndex, out _, out _) is not null,
    "UIB creates all three cached texture variants");
images.ReleaseGraphicsResources();
Check(!images.Initialized && renderer.Disposals == 3,
    "ReleaseGraphicsResources releases every variant and leaves UIB available for reinitialize");
images.Initialize();
Check(images.GetCachedImage(imageIndex, out _, out _) is not null,
    "UIB remains reusable after device-resource release");
images.Dispose();
int disposedAfterFirstCall = renderer.Disposals;
images.Dispose();
Check(images.Initialized == false && renderer.Disposals == disposedAfterFirstCall,
    "IDisposable releases remaining UIB cache resources exactly once");
Expect<ObjectDisposedException>(() => images.Initialize(), "disposed UIB rejects reuse");

Console.WriteLine("Wave27 actor and UIB deterministic cleanup checks passed.");

static object? GetField(Type declaringType, object target, string fieldName) =>
    declaringType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(target);

static void SetField(Type declaringType, object target, string fieldName, object? value) =>
    declaringType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)!
        .SetValue(target, value);

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}: {message}");
}

sealed class Decoder : IUibImageDecoder
{
    public GameImagePixels? Load(string fileName) =>
        new(3, 2, 0, 0, 32, new byte[3 * 2 * 4]);
}

sealed class Renderer : IGameImageRenderer
{
    public int Disposals { get; private set; }
    public object CreateTexture(GameImagePixels image, GameImageVariant variant,
        uint transparentColor, bool d3dFormat) => new object();
    public object CreateBitmap(GameImagePixels image) => new object();
    public void DrawZoom(object canvas, object bitmap, int x, int y, int width, int height) { }
    public void DrawZoomEx(object canvas, int x, int y, object bitmap, int width, int height, bool leftZero) { }
    public void DisposeResource(object resource) => Disposals++;
}
