using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var images = new RecordingImages();
var imageLibrary = new TGameImages(images);
var runtime = new FakeRuntime(imageLibrary);
TActor.Runtime = runtime;

// ceGrayScale2 applies to the actor body only. The two configured overlays use their
// ordinary cached images, as in the Delphi body/effect/effect2 switch statements.
var renderConfig = new TClientCustomMonsterConfig();
renderConfig.Actions[(int)TMonsterClientActionType.matStand] = new TMonsterClientAction
{
    StartIndex = 4,
    PlayCount = 2,
    PlayTime = 100,
    EffectIndex = 20,
    EffectIndex2 = 30
};
var renderActor = new CustomActor(renderConfig) { Appearance = 0, CurrentAction = 0 };
runtime.MagicSelf = renderActor;
renderActor.CalcActorFrame();
renderActor.CurrentFrame = renderActor.StartFrame;
renderActor.ColorEffect = TColorEffect.ceGrayScale2;
renderActor.LoadSurface(null);
Assert(images.Requests.Count == 3, "body and both configured effects are loaded");
Assert(images.Requests[0].Effect == TColorEffect.ceGrayScale, "grayscale2 renders the body through the gray cache");
Assert(images.Requests[1].Effect == TColorEffect.ceNone && images.Requests[2].Effect == TColorEffect.ceNone,
    "grayscale2 does not tint either body effect");

// The Delphi target-config gate encloses Saying processing. With target effects disabled,
// recognizers in Saying do not receive effects.
var magicConfig = new TClientCustomMonsterConfig();
var attack = magicConfig.AttackConfigs[0];
attack.Fly_StartIndex = -1;
attack.Target_StartIndex = -1;
attack.Target_StartIndex2 = -1;
attack.Target_PlayCount = 0;
var magicActor = new CustomActor(magicConfig)
{
    Appearance = 0,
    UseMagic = true,
    CurEffectFrame = 0,
    SpellFrame = 1,
    CurMagic = new TUseMagicInfo { EffectNumber = -ClientActorConstants.Attack01 },
    TargetRecog = 999,
    Saying = "22, 23"
};
runtime.MagicSelf = magicActor;
runtime.SceneActors[22] = new TActor { CurrX = 2, CurrY = 3 };
runtime.SceneActors[23] = new TActor { CurrX = 4, CurrY = 5 };
magicActor.Run();

Assert(runtime.Effects.OfType<TCustomMonTargetEffect>().Count() == 0,
    "Saying effects are skipped when the Delphi target-config gate is disabled");

// With a valid target effect configuration, Saying IDs resolve and receive effects.
attack.Target_StartIndex = 7;
attack.Target_PlayCount = 2;
var configuredMagicActor = new CustomActor(magicConfig)
{
    Appearance = 0,
    UseMagic = true,
    CurEffectFrame = 0,
    SpellFrame = 1,
    CurMagic = new TUseMagicInfo { EffectNumber = -ClientActorConstants.Attack01 },
    TargetRecog = 999,
    Saying = "22, 23"
};
runtime.Effects.Clear();
runtime.MagicSelf = configuredMagicActor;
configuredMagicActor.Run();
Assert(runtime.Effects.OfType<TCustomMonTargetEffect>().Count() == 2,
    "Saying effects are created when the Delphi target-config gate is enabled");
Assert(runtime.Effects.OfType<TCustomMonTargetEffect>().All(effect => effect.MagOwner is null),
    "Saying effects preserve the Delphi nil MagOwner");

// Delphi StrToInt64Def accepts the native '$' hexadecimal form for Saying IDs.
var hexMagicActor = new CustomActor(magicConfig)
{
    Appearance = 0,
    UseMagic = true,
    CurEffectFrame = 0,
    SpellFrame = 1,
    CurMagic = new TUseMagicInfo { EffectNumber = -ClientActorConstants.Attack01 },
    TargetRecog = 999,
    Saying = "$16"
};
runtime.Effects.Clear();
runtime.SceneActors[22] = new TActor { CurrX = 2, CurrY = 3 };
runtime.MagicSelf = hexMagicActor;
hexMagicActor.Run();
Assert(runtime.Effects.OfType<TCustomMonTargetEffect>().Count() == 1,
    "Delphi StrToInt64Def hexadecimal Saying IDs resolve their actor");

// Delphi SysUtils.Trim removes only U+0000..U+0020. NBSP therefore remains and
// makes the padded identifier invalid, whereas .NET string.Trim would accept it.
var nonBreakingSpaceActor = new CustomActor(magicConfig)
{
    Appearance = 0,
    UseMagic = true,
    CurEffectFrame = 0,
    SpellFrame = 1,
    CurMagic = new TUseMagicInfo { EffectNumber = -ClientActorConstants.Attack01 },
    TargetRecog = 999,
    Saying = "\u00A022\u00A0"
};
runtime.Effects.Clear();
runtime.MagicSelf = nonBreakingSpaceActor;
nonBreakingSpaceActor.Run();
Assert(runtime.Effects.OfType<TCustomMonTargetEffect>().Count() == 0,
    "NBSP-padded Saying IDs remain invalid under Delphi SysUtils.Trim");

TActor.Runtime = null;
MagicEffectRuntime.Current = null;
Console.WriteLine("CustomActor strict behavior checks passed.");

sealed class RecordingImages : IActorImageLibrary
{
    public List<(int Index, TColorEffect Effect)> Requests { get; } = new();

    public TTexture? GetCachedImage(int index, TColorEffect colorEffect, ref int offsetX, ref int offsetY)
    {
        Requests.Add((index, colorEffect));
        offsetX = 1;
        offsetY = 2;
        return new TTexture(16, 16);
    }
}

sealed class FakeRuntime : IClientActorRuntime, IMagicEffectRuntime,
    IActorImageGroups, IActorMap, IActorAudio, IActorScene
{
    private readonly TGameImages _image;

    public FakeRuntime(TGameImages image)
    {
        _image = image;
        var set = new TActorImageSet(new TGameImages?[] { image });
        MonsterImages = set;
        NpcImages = set;
        DragonImages = image;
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
    public Dictionary<long, TActor> SceneActors { get; } = new();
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
    public TActor? FindActor(long recogId) => SceneActors.GetValueOrDefault(recogId);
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

sealed class FakeCanvas : IActorCanvas
{
    public bool Active => true;
    public bool Initialized => true;
    public void Draw(int x, int y, TTexture texture) { }
    public void Draw(int x, int y, (int X, int Y, int Width, int Height) source, TTexture texture) { }
    public void DrawBlend(int x, int y, TTexture texture) { }
}
