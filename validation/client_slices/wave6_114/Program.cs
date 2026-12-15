using GameOfGeeM2.CSharp.ClientHge.Engine;
using GameOfGeeM2.CSharp.ClientHge.MagicImageOffsets;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

var libraries = new FakeLibraries();
var table = new TMagicImageOffsetTable();
table.MagicImageOffsetInit(libraries);

var effectBase = MagicEffectImageLookupPolicy.Resolve(8, 0, 1, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 0, 0);
Check(ReferenceEquals(effectBase.Images, libraries.WMagic7Images16) && effectBase.Offset == 120,
    "ordinary effect uses the selected level table entry and its image library");

var highLevel = MagicEffectImageLookupPolicy.Resolve(8, 0, 99, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 0, 0);
Check(highLevel.Offset == 200, "levels above nine clamp to level nine");
var negativeLevel = MagicEffectImageLookupPolicy.Resolve(8, 0, -8, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 0, 0);
Check(negativeLevel.Offset == 20, "negative levels clamp to row zero");

Check(MagicEffectImageLookupPolicy.Resolve(80, 0, 0, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 84, 0) is { Offset: 130, Images: var dragon80 }
    && ReferenceEquals(dragon80, libraries.DragonImages), "dragon effect 80 uses inclusive X boundary");
Check(MagicEffectImageLookupPolicy.Resolve(80, 0, 0, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 83, 500).Offset == 140, "dragon effect 80 lower X branch");
Check(MagicEffectImageLookupPolicy.Resolve(81, 0, 0, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 78, 48).Offset == 150, "dragon effect 81 requires both inclusive coordinates");
Check(MagicEffectImageLookupPolicy.Resolve(81, 0, 0, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 78, 47).Offset == 160, "dragon effect 81 lower Y branch");
Check(MagicEffectImageLookupPolicy.Resolve(82, 0, 0, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, -1, -1).Offset == 180, "dragon effect 82 fixed frame");
Check(MagicEffectImageLookupPolicy.Resolve(89, 0, 1, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 0, 0).Offset == 350, "dragon effect 89 fixed frame");
var monster = MagicEffectImageLookupPolicy.Resolve(98, 0, 1, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 0, 0);
Check(monster.Offset == 1010 && ReferenceEquals(monster.Images, libraries.Monster240),
    "special monster image bypasses the normal effect table");

var hit = MagicEffectImageLookupPolicy.Resolve(13, 1, 1, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 0, 0);
Check(hit.Offset == 0 && ReferenceEquals(hit.Images, libraries.WMagic9Images),
    "hit effect uses hit table rather than effect table");
var outOfRangeHit = MagicEffectImageLookupPolicy.Resolve(27, 1, 9, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 0, 0);
Check(outOfRangeHit.Offset == 0 && ReferenceEquals(outOfRangeHit.Images, libraries.WMagicImages),
    "hit effect at exclusive table bound retains default library and zero offset");
var outOfRangeEffect = MagicEffectImageLookupPolicy.Resolve(255, 0, 1, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 0, 0);
Check(outOfRangeEffect.Offset == 0 && ReferenceEquals(outOfRangeEffect.Images, libraries.WMagicImages),
    "effect index at exclusive table bound retains default values");
var otherType = MagicEffectImageLookupPolicy.Resolve(0, 2, 1, table, libraries.WMagicImages,
    libraries.DragonImages, libraries.Monster240, 0, 0);
Check(otherType.Offset == 0 && otherType.Images is null, "unsupported effect type leaves initialized outputs unchanged");

Console.WriteLine("MagicEffectImageLookupPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeLibrary : IActorImageLibrary
{
    public TTexture? GetCachedImage(int index, TColorEffect colorEffect, ref int offsetX, ref int offsetY) => null;
}

sealed class FakeLibraries : IMagicImageOffsetImages
{
    public TGameImages WMagicImages { get; } = NewImage();
    public TGameImages WMagic2Images { get; } = NewImage();
    public TGameImages WMagic4Images { get; } = NewImage();
    public TGameImages WMagic5Images { get; } = NewImage();
    public TGameImages WMagic6Images { get; } = NewImage();
    public TGameImages WMagic7Images16 { get; } = NewImage();
    public TGameImages WMagic8Images { get; } = NewImage();
    public TGameImages WMagic8Images16 { get; } = NewImage();
    public TGameImages WMagic9Images { get; } = NewImage();
    public TGameImages WMagic10Images { get; } = NewImage();
    public TGameImages WMagicReImages { get; } = NewImage();
    public TGameImages DragonImages { get; } = NewImage();
    public TGameImages CboEffect { get; } = NewImage();
    public TGameImages Monster240 { get; } = NewImage();
    public TGameImages GetMonsterImage(int index) => index switch
    {
        22 => WMagicImages,
        240 => Monster240,
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    private static TGameImages NewImage() => new(new FakeLibrary());
}
