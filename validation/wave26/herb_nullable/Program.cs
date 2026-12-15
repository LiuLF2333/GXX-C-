using System.Reflection;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;

var library = new RecordingImageLibrary();
var imageGroup = new TGameImages(library);
TActor.Runtime = CreateRuntime(CreateImageSet(imageGroup));

var actor = new TCentipedeKingMon
{
    m_boUseEffect = true,
    m_ColorEffect = TColorEffect.ceGrayScale,
    m_nEffectFrame = 4,
    m_nEffectStart = 0
};
InvokeLoadEffect(actor);
if (library.LastIndex != 104 || library.LastEffect != TColorEffect.ceGrayScale)
    throw new InvalidOperationException("Centipede king effect must request the source frame and grayscale variant.");

FieldInfo surfaceField = typeof(TCentipedeKingMon).GetField("AttackEffectSurface", BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("The cached effect surface field is missing.");
if (surfaceField.GetValue(actor) is not TTexture)
    throw new InvalidOperationException("A present image group must populate the cached effect surface.");

TActor.Runtime = CreateRuntime(CreateImageSet(null));
var missingImageActor = new TCentipedeKingMon { m_boUseEffect = true };
try
{
    InvokeLoadEffect(missingImageActor);
    throw new InvalidOperationException("Missing required effect image group must fail explicitly.");
}
catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException inner &&
                                           inner.Message.Contains("image group 15 is required", StringComparison.Ordinal))
{
}

Console.WriteLine("HerbActor nullable effect-image checks passed.");

static void InvokeLoadEffect(TCentipedeKingMon actor)
{
    MethodInfo loadEffect = typeof(TCentipedeKingMon).GetMethod("LoadEffect", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("Centipede king effect loader is missing.");
    loadEffect.Invoke(actor, null);
}

static IClientActorRuntime CreateRuntime(TActorImageSet monsterImages)
{
    IClientActorRuntime runtime = DispatchProxy.Create<IClientActorRuntime, RuntimeProxy>();
    ((RuntimeProxy)(object)runtime).ImageGroups = new ActorImageGroups(monsterImages);
    return runtime;
}

static TActorImageSet CreateImageSet(TGameImages? effectImage)
{
    var images = new TGameImages?[16];
    images[15] = effectImage;
    return new TActorImageSet(images);
}

sealed class RecordingImageLibrary : IActorImageLibrary
{
    public int LastIndex { get; private set; } = -1;
    public TColorEffect LastEffect { get; private set; }

    public TTexture? GetCachedImage(int index, TColorEffect colorEffect, ref int offsetX, ref int offsetY)
    {
        LastIndex = index;
        LastEffect = colorEffect;
        offsetX = 12;
        offsetY = 23;
        return new TTexture(16, 16);
    }
}

sealed class ActorImageGroups(TActorImageSet monsterImages) : IActorImageGroups
{
    public TActorImageSet MonsterImages { get; } = monsterImages;
    public TActorImageSet NpcImages => MonsterImages;
    public TGameImages DragonImages => MonsterImages.Indexs[15]
        ?? throw new InvalidOperationException("Test DragonImages are not configured.");
    public TActorImageList EffectImages { get; } = new();
}

class RuntimeProxy : DispatchProxy
{
    public IActorImageGroups? ImageGroups { get; set; }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        => targetMethod?.Name switch
        {
            "get_TickCount" => 123u,
            "get_ImageGroups" => ImageGroups,
            _ => throw new NotSupportedException($"Unexpected client actor runtime call: {targetMethod?.Name}")
        };
}
