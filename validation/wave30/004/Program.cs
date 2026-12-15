using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ValidateMonsterEffectFileSentinel();
ValidateMagicEffectFileSentinel();
ValidateSourceAnchors();
Console.WriteLine("Wave30 clEvent file-index parity checks passed.");

static void ValidateMonsterEffectFileSentinel()
{
    var runtime = new RecordingRuntime { TickCountValue = 100, EffectImageCount = 0 };
    runtime.CustomMonsterConfigs =
    [
        new CustomMonsterEffectConfig(9,
        [
            new CustomAttackAnimation(
                TargetDrawMode: 0, TargetDrawMode2: 1, TargetPlayTime: 20,
                FlyStartIndex: -1, FlyPlayCount: 0, ExplosionStartIndex: -1,
                ExplosionStartIndex2: -1, ExplosionPlayCount: 0, ExplosionKeepPlay: false,
                ExplosionKeepTime: 0, ExplosionFile: 0, ExplosionKeepLightRange: 0,
                TargetFile: -1, TargetStartIndex: 4, TargetStartIndex2: -1,
                TargetPlayCount: 3, TargetKeepLightRange: 0)
        ])
    ];
    TClEvent.Runtime = runtime;

    var effect = new TCustomEffectEvent(1, 2, 3, 0, 9, 0);
    runtime.TickCountValue = 121;
    effect.Run();

    Check(effect.m_dwCurfRame == 1, "custom monster effect with file index -1 advances even when the effect archive is empty");
    Check(effect.m_Dsurface is RecordingTexture { FileIndex: -1, Frame: 5 },
        "file index -1 loads the monster-appearance fallback image");
}

static void ValidateMagicEffectFileSentinel()
{
    var runtime = new RecordingRuntime { TickCountValue = 200, EffectImageCount = 0 };
    runtime.CustomMagicConfigs =
    [
        new CustomMagicEffectConfig(12,
        [
            new CustomMagicAnimation(
                TargetDrawMode: 0, TargetDrawMode2: 1, TargetPlayTime: 20,
                TargetFile: -1, TargetStartIndex: 8, TargetStartIndex2: -1,
                TargetPlayCount: 3, TargetKeepLightRange: 0),
            new CustomMagicAnimation(0, 0, 20, 0, 0, -1, 3, 0),
            new CustomMagicAnimation(0, 0, 20, 0, 0, -1, 3, 0),
            new CustomMagicAnimation(0, 0, 20, 0, 0, -1, 3, 0)
        ])
    ];
    TClEvent.Runtime = runtime;

    var effect = new TCustomMagicEffectEvent(2, 2, 3, 0, 12, 0);
    runtime.TickCountValue = 221;
    effect.Run();

    Check(effect.m_dwCurfRame == 1,
        "custom magic effect with file index -1 follows the Delphi frame-update condition when the archive is empty");
    Check(runtime.EffectImageRequests == 0,
        "magic file index -1 does not request an image from the effect archive");
}

static void ValidateSourceAnchors()
{
    string gameRoot = FindGameRoot();
    string delphi = File.ReadAllText(Path.Combine(gameRoot, "Client-HGE", "clEvent.pas"));
    string csharp = File.ReadAllText(Path.Combine(gameRoot, "CSharpPort", "staged", "Client-HGE", "clEvent.cs"));
    const string delphiRunGuard = "(FFileIndex >= -1) and (FFileIndex < g_EffectImageList.Count)";
    const string csharpRunGuard = "_fileIndex < -1 || (_fileIndex >= 0 && _fileIndex >= Runtime.EffectImageCount)";

    Check(CountOccurrences(delphi, delphiRunGuard) == 2,
        "both Delphi custom-effect Run methods use the -1 file-index sentinel guard");
    Check(CountOccurrences(csharp, csharpRunGuard) == 2,
        "both C# custom-effect Run methods preserve the -1 file-index sentinel guard");
}

static int CountOccurrences(string text, string value)
{
    int count = 0;
    for (int index = 0; (index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0; index += value.Length)
        count++;
    return count;
}

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Client-HGE", "clEvent.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

sealed class RecordingRuntime : IClEventRuntime
{
    public uint TickCountValue { get; set; }
    public uint TickCount => TickCountValue;
    public bool CanvasActive => true;
    public bool CanvasInitialized => true;
    public bool HasPlayer => true;
    public bool PlayerDead => false;
    public bool DimFireEffectEnabled => false;
    public int EffectImageCount { get; set; }
    public int FireworkSoundId => 1;
    public IReadOnlyList<CustomMonsterEffectConfig> CustomMonsterConfigs { get; set; } = [];
    public IReadOnlyList<CustomMagicEffectConfig> CustomMagicConfigs { get; set; } = [];
    public int EffectImageRequests { get; private set; }

    public IEventTexture? GetImage(EventImageSet set, int frame, ref int x, ref int y, bool gray = false, int collectionIndex = 0) =>
        throw new NotSupportedException("The focused check does not load base event images.");

    public IEventTexture? GetEffectImage(int fileIndex, int frame, ref int x, ref int y, bool gray = false)
    {
        EffectImageRequests++;
        return new RecordingTexture(fileIndex, frame);
    }

    public IEventTexture? GetMonsterAppearanceImage(ushort appearance, int frame, ref int x, ref int y, bool gray = false) =>
        new RecordingTexture(-1, frame);

    public void Draw(int x, int y, IEventTexture texture) { }
    public void DrawBlend(int x, int y, IEventTexture texture) { }
    public void DrawAlpha(int x, int y, IEventTexture texture, byte alpha) { }
    public void DrawColorAlpha(int x, int y, object? sourceRect, IEventTexture texture, uint color, byte alpha, int blendMode) { }
    public void PlaySound(int soundId) { }
    public void LoadSurface(TClEvent evn) => evn.LoadSurface();
    public void ScheduleDeferredFree(TClEvent evn) => evn.Dispose();
}

sealed record RecordingTexture(int FileIndex, int Frame) : IEventTexture
{
    public object? ClientRect => null;
}
