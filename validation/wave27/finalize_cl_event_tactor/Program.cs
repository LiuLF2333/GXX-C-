using System.Reflection;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ValidateActorCacheResetAndDispose();
ValidateEventCacheResetAndDispose();
ValidateSourceSemantics();
Console.WriteLine("Wave27 Client-HGE cache release/disposal checks passed.");

static void ValidateActorCacheResetAndDispose()
{
    var actor = new TrackingActor();
    actor.m_BodySurface = new TTexture(10, 20);
    actor.m_HorseSurface = new TTexture(20, 30);
    actor.m_sNameText = "cached name";
    actor.m_MsgList.Add(new ActorMessage(1, 2, 3, 4, 5, "message", 6));
    var healthNumber = new HealthNumber();
    healthNumber.ImageIndexes.Add(7);
    actor.HealthNumbers.Add(healthNumber);

    actor.FinalizeActor();
    Check(actor.m_BodySurface is null && actor.m_HorseSurface is null, "reusable actor cache reset drops borrowed textures");
    Check(actor.m_sNameText.Length == 0 && healthNumber.ImageIndexes.Count == 0, "reusable actor cache reset clears presentation data");
    Check(actor.m_MsgList.Count == 1 && actor.HealthNumbers.Count == 1, "reusable actor cache reset preserves live actor collections");

    actor.m_BodySurface = new TTexture(4, 5);
    actor.Dispose();
    actor.Dispose();
    Check(actor.m_BodySurface is null, "terminal actor disposal clears renderer-owned texture references");
    Check(actor.m_MsgList.Count == 0 && actor.HealthNumbers.Count == 0, "terminal actor disposal releases owned managed collections");
    Check(actor.CacheReleaseCalls == 2, "actor disposal uses the virtual cleanup hook once after reusable reset");
}

static void ValidateEventCacheResetAndDispose()
{
    var runtime = new RecordingEventRuntime();
    TClEvent.Runtime = runtime;
    var animation = new CustomAttackAnimation(
        TargetDrawMode: 0, TargetDrawMode2: 0, TargetPlayTime: 20,
        FlyStartIndex: -1, FlyPlayCount: 0, ExplosionStartIndex: -1,
        ExplosionStartIndex2: -1, ExplosionPlayCount: 0, ExplosionKeepPlay: false,
        ExplosionKeepTime: 0, ExplosionFile: 0, ExplosionKeepLightRange: 0,
        TargetFile: 1, TargetStartIndex: 2, TargetStartIndex2: 3,
        TargetPlayCount: 2, TargetKeepLightRange: 0);
    runtime.CustomMonsterConfigs = [new CustomMonsterEffectConfig(9, [animation])];
    var eventItem = new TCustomEffectEvent(42, 1, 2, 0, 9, 0);
    eventItem.LoadSurface();
    Check(runtime.LoadedTextures.Count == 2 && eventItem.m_Dsurface is not null,
        "event runtime supplied both source-backed cached texture layers");
    Check(ReadSecondarySurface(eventItem) is not null, "custom event retained its secondary cached texture");

    var manager = new TClEventManager();
    manager.AddEvent(eventItem);
    manager.ReleaseCachedSurfaces();
    Check(manager.EventList.Count == 1 && eventItem.m_Dsurface is null && ReadSecondarySurface(eventItem) is null,
        "manager cache reset releases both event layers without disposing the event");

    eventItem.LoadSurface();
    Check(eventItem.m_Dsurface is not null && ReadSecondarySurface(eventItem) is not null,
        "event cache reset remains reusable and can reload both layers");
    manager.Dispose();
    manager.Dispose();
    Check(manager.EventList.Count == 0 && eventItem.m_Dsurface is null && ReadSecondarySurface(eventItem) is null,
        "terminal manager disposal disposes retained events and drops both layers");
    bool rejectedAdd = false;
    try { manager.AddEvent(new TClEvent(43, 0, 0, ClEventConstants.Fire)); }
    catch (ObjectDisposedException) { rejectedAdd = true; }
    Check(rejectedAdd, "disposed manager rejects new event ownership");
}

static IEventTexture? ReadSecondarySurface(TClEvent eventItem) =>
    (IEventTexture?)eventItem.GetType().GetField("_surface2", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(eventItem);

static void ValidateSourceSemantics()
{
    string gameRoot = FindGameRoot();
    string actorSource = File.ReadAllText(Path.Combine(gameRoot, "CSharpPort", "staged", "Client-HGE", "Engine", "TActor.cs"));
    string actorDelphi = File.ReadAllText(Path.Combine(gameRoot, "Client-HGE", "Actor.pas"));
    string eventSource = File.ReadAllText(Path.Combine(gameRoot, "CSharpPort", "staged", "Client-HGE", "clEvent.cs"));
    string eventDelphi = File.ReadAllText(Path.Combine(gameRoot, "Client-HGE", "clEvent.pas"));

    Check(actorDelphi.Contains("procedure TActor.Finalize;", StringComparison.Ordinal) &&
          actorDelphi.Contains("m_BodySurface := nil;", StringComparison.Ordinal),
        "actor cache-reset behavior is anchored to the Delphi source");
    Check(eventDelphi.Contains("procedure TClEvent.Finalize;", StringComparison.Ordinal) &&
          eventDelphi.Contains("m_Dsurface := nil;", StringComparison.Ordinal),
        "event cache-reset behavior is anchored to the Delphi source");
    Check(actorSource.Contains("public class TActor : IDisposable", StringComparison.Ordinal) &&
          actorSource.Contains("protected virtual void Dispose(bool disposing)", StringComparison.Ordinal) &&
          actorSource.Contains("protected virtual void FinalizeActorResources()", StringComparison.Ordinal) &&
          !actorSource.Contains("public virtual void Finalize(", StringComparison.Ordinal),
        "actor maps Delphi cache reset separately from IDisposable teardown and has no Finalize method");
    Check(eventSource.Contains("public class TClEvent : IDisposable", StringComparison.Ordinal) &&
          eventSource.Contains("public virtual void ReleaseCachedSurfaces()", StringComparison.Ordinal) &&
          eventSource.Contains("public void ReleaseCachedSurfaces()", StringComparison.Ordinal) &&
          !eventSource.Contains("void Finalize(", StringComparison.Ordinal),
        "event and manager expose reusable cache release separately from disposal and have no Finalize method");
}

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Client-HGE", "Actor.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

sealed class TrackingActor : TActor
{
    public int CacheReleaseCalls { get; private set; }

    protected override void FinalizeActorResources()
    {
        CacheReleaseCalls++;
        base.FinalizeActorResources();
    }
}

sealed class RecordingEventRuntime : IClEventRuntime
{
    public uint TickCount => 1234;
    public bool CanvasActive => true;
    public bool CanvasInitialized => true;
    public bool HasPlayer => true;
    public bool PlayerDead => false;
    public bool DimFireEffectEnabled => false;
    public int EffectImageCount => 8;
    public int FireworkSoundId => 0;
    public IReadOnlyList<CustomMonsterEffectConfig> CustomMonsterConfigs { get; set; } = [];
    public IReadOnlyList<CustomMagicEffectConfig> CustomMagicConfigs => [];
    public List<IEventTexture> LoadedTextures { get; } = [];

    public IEventTexture? GetImage(EventImageSet set, int frame, ref int x, ref int y, bool gray = false, int collectionIndex = 0) =>
        throw new NotSupportedException("This focused check only exercises effect-image loading.");

    public IEventTexture? GetEffectImage(int fileIndex, int frame, ref int x, ref int y, bool gray = false)
    {
        var texture = new RecordingTexture(fileIndex, frame);
        LoadedTextures.Add(texture);
        return texture;
    }

    public IEventTexture? GetMonsterAppearanceImage(ushort appearance, int frame, ref int x, ref int y, bool gray = false) =>
        throw new NotSupportedException("This focused check uses the configured effect archive.");

    public void Draw(int x, int y, IEventTexture texture) => throw new NotSupportedException();
    public void DrawBlend(int x, int y, IEventTexture texture) => throw new NotSupportedException();
    public void DrawAlpha(int x, int y, IEventTexture texture, byte alpha) => throw new NotSupportedException();
    public void DrawColorAlpha(int x, int y, object? sourceRect, IEventTexture texture, uint color, byte alpha, int blendMode) => throw new NotSupportedException();
    public void PlaySound(int soundId) => throw new NotSupportedException();
    public void LoadSurface(TClEvent evn) => evn.LoadSurface();
    public void ScheduleDeferredFree(TClEvent evn) => evn.Dispose();
}

sealed record RecordingTexture(int FileIndex, int Frame) : IEventTexture
{
    public object? ClientRect => (0, 0, 1, 1);
}
