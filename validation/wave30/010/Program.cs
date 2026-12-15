using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var runtime = new FakeRuntime();
TActor.Runtime = runtime;

var disabledConfig = CreateAttackConfig(targetStartIndex: -1, targetStartIndex2: -1, targetPlayCount: 0);
var disabledActor = CreateCaster(disabledConfig);
runtime.MagicSelf = disabledActor;
runtime.Actors[22] = new TActor();
runtime.Actors[23] = new TActor();
disabledActor.Run();
Assert(runtime.Effects.Count == 0,
    "Saying actors must not receive effects when the Delphi target-config gate is false");

var enabledConfig = CreateAttackConfig(targetStartIndex: 7, targetStartIndex2: -1, targetPlayCount: 2);
var enabledActor = CreateCaster(enabledConfig);
enabledActor.Saying = "22, 23";
runtime.MagicSelf = enabledActor;
enabledActor.Run();
Assert(runtime.Effects.OfType<TCustomMonTargetEffect>().Count() == 2,
    "Saying actors receive effects when the Delphi target-config gate is true");
Assert(runtime.Effects.OfType<TCustomMonTargetEffect>().All(effect => effect.MagOwner is null),
    "Saying effects retain the source's nil MagOwner behavior");

TActor.Runtime = null;
MagicEffectRuntime.Current = null;
Console.WriteLine("CustomActor Saying gate checks passed.");

static TClientCustomMonsterConfig CreateAttackConfig(int targetStartIndex, int targetStartIndex2, int targetPlayCount)
{
    var config = new TClientCustomMonsterConfig();
    var attack = config.AttackConfigs[0];
    attack.Fly_StartIndex = -1;
    attack.Target_StartIndex = (short)targetStartIndex;
    attack.Target_StartIndex2 = (short)targetStartIndex2;
    attack.Target_PlayCount = (ushort)targetPlayCount;
    return config;
}

static CustomActor CreateCaster(TClientCustomMonsterConfig config) => new(config)
{
    Appearance = 0,
    UseMagic = true,
    CurEffectFrame = 0,
    SpellFrame = 1,
    CurMagic = new TUseMagicInfo { EffectNumber = -ClientActorConstants.Attack01 },
    TargetRecog = 999,
    Saying = "22, 23"
};

sealed class FakeRuntime : IClientActorRuntime, IMagicEffectRuntime,
    IActorImageGroups, IActorMap, IActorAudio, IActorScene
{
    private readonly TGameImages _image = new(new EmptyImages());

    public FakeRuntime()
    {
        var set = new TActorImageSet(new TGameImages?[] { _image });
        MonsterImages = set;
        NpcImages = set;
        DragonImages = _image;
        MagicEffectRuntime.Current = this;
    }

    public uint TickCount => 1000;
    public TActor? MagicSelf { get; set; }
    TActor? IMagicEffectRuntime.Self => MagicSelf;
    public IActorCanvas Canvas { get; } = new FakeCanvas();
    public IActorMap Map => this;
    public IActorScene Scene => this;
    public IActorAudio Audio => this;
    public IActorImageGroups ImageGroups => this;
    public TActorImageSet MonsterImages { get; }
    public TActorImageSet NpcImages { get; }
    public TGameImages DragonImages { get; }
    public TActorImageList EffectImages { get; } = new();
    public int CurrentUnitX => 48;
    public int CurrentUnitY => 32;
    public int m_nCurUnitX => 48;
    public int m_nCurUnitY => 32;
    public IReadOnlyList<object> EffectList => Effects;
    public List<object> Effects { get; } = new();
    public Dictionary<long, TActor> Actors { get; } = new();
    public TGameImages? MagicImages => _image;
    public TGameImages? Magic2Images => _image;

    public TMonsterActionFrame ResolveMonsterActions(int race, int appearance) => new();
    public TMonsterActionFrame? ResolveNpcActions(int appearance) => null;
    public int GetMonsterImageOffset(int appearance) => 0;
    public int GetNpcImageOffset(int appearance) => 0;
    public TTexture? LoadActorBody(TActor actor, int frame, TColorEffect effect, out int offsetX, out int offsetY)
    { offsetX = offsetY = 0; return null; }
    public void SetMagicSound(TActor actor, int magicId) { }
    public void SetActorSound(TActor actor) { }
    public bool ShouldHideGhost(TActor actor) => false;
    public void RunFrameAction(TActor actor, int frame) { }
    public void ActionChanged(TActor actor) { }
    public void ActionEnded(TActor actor) { }
    public void MarkCanWalk(int x, int y, bool canWalk) { }
    public void PlaySound(int soundId) { }
    public void PlaySound(int soundId, TActor owner) { }
    public void PlaySound(string? configuredSound) { }
    public void PlaySoundGlobal(int soundId) { }
    public void NewMagic(TActor owner, int magicType, int effectNumber, int sourceX, int sourceY,
        int targetX, int targetY, long targetRecog, TMagicType type, bool useDirection,
        int delay, ref bool flies) { }
    public void AddActorEffect(object effect) => Effects.Add(effect);
    public void SetActorDrawLevel(TActor actor, int level) { }
    public TActor? FindActor(long recogId) => Actors.GetValueOrDefault(recogId);
    public void ScreenXYFromMapXY(int x, int y, out int screenX, out int screenY)
    { screenX = x * ClientActorConstants.UnitX; screenY = y * ClientActorConstants.UnitY; }
    public TGameImages? ResolveImageLibrary(TMagicEffectType type, int serverMagicId) => _image;
    public TGameImages? GetMonsterImage(int index) => _image;
    public void ScreenXYFromMapCell(int mapX, int mapY, out int screenX, out int screenY) => ScreenXYFromMapXY(mapX, mapY, out screenX, out screenY);
    public void MapCellFromScreenXY(int screenX, int screenY, out int mapX, out int mapY)
    { mapX = screenX / ClientActorConstants.UnitX; mapY = screenY / ClientActorConstants.UnitY; }
    public void RequestSurfaceLoad(TMagicEff effect, Action<object?> callback) => callback(null);
    public int Random(int exclusiveMaximum) => 0;
}

sealed class EmptyImages : IActorImageLibrary
{
    public TTexture? GetCachedImage(int index, TColorEffect colorEffect, ref int offsetX, ref int offsetY) => null;
}

sealed class FakeCanvas : IActorCanvas
{
    public bool Active => true;
    public bool Initialized => true;
    public void Draw(int x, int y, TTexture texture) { }
    public void Draw(int x, int y, (int X, int Y, int Width, int Height) source, TTexture texture) { }
    public void DrawBlend(int x, int y, TTexture texture) { }
}
