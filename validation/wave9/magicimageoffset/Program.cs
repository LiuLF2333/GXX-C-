using GameOfGeeM2.CSharp.ClientHge.Engine;
using GameOfGeeM2.CSharp.ClientHge.MagicImageOffsets;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

var libraries = new FakeLibraries();
var table = new TMagicImageOffsetTable();
table.MagicImageOffsetInit(libraries);

for (int effect = 0; effect < MagicImageOffsetConstants.MAXEFFECT; effect++)
{
    Check(Wave9_098_MagicEffectImageLibraryPolicy.UsesWMagic2Images(effect)
          == (ExpectedEffectLibrary(effect, libraries) == libraries.WMagic2Images),
        $"effect {effect} recovered WMagic2 classification matches production library");
    Check(ReferenceEquals(table.EffectBase[0, effect].GameImages, ExpectedEffectLibrary(effect, libraries)),
        $"effect {effect} base image library");

    for (int level = 1; level <= 9; level++)
        Check(ReferenceEquals(table.EffectBase[level, effect].GameImages,
                ExpectedEffectLibraryForLevel(level, effect, libraries)),
            $"effect {effect}, level {level} image library");
}

for (int effect = 0; effect < MagicImageOffsetConstants.MAXHITEFFECT; effect++)
{
    Check(ReferenceEquals(table.HitEffectBase[0, effect].GameImages, ExpectedHitLibrary(effect, libraries)),
        $"hit effect {effect} base image library");

    for (int level = 1; level <= 9; level++)
        Check(ReferenceEquals(table.HitEffectBase[level, effect].GameImages,
                ExpectedHitLibraryForLevel(level, effect, libraries)),
            $"hit effect {effect}, level {level} image library");
}

Check(table.EffectBase[1, 8].ImageOffset == 120 && table.EffectBase[9, 8].ImageOffset == 200,
    "lightning level offsets");
Check(table.EffectBase[1, 47].ImageOffset == 630 && table.EffectBase[9, 47].ImageOffset == 970,
    "vampire level offsets");
Check(table.HitEffectBase[2, 0] == table.HitEffectBase[1, 0]
      && table.HitEffectBase[8, 13].ImageOffset == 180,
    "hit offsets copy from each tier anchor");

Console.WriteLine("Wave9 MagicImageOffset image-library mapping checks passed.");

static TGameImages ExpectedEffectLibrary(int effect, FakeLibraries libraries) => effect switch
{
    8 or 27 or 31 or 33 or 34 or 35 or (>= 37 and <= 39) or (>= 41 and <= 48) or 66 or 51 or 70
        => libraries.WMagic2Images,
    36 => libraries.Monster22,
    >= 80 and <= 82 or 89 => libraries.DragonImages,
    >= 59 and <= 64 => libraries.WMagic4Images,
    50 or 67 or 68 or 201 => libraries.WMagic6Images,
    198 or 199 or 73 => libraries.WMagic5Images,
    >= 99 and <= 110 or 54 => libraries.CboEffect,
    >= 202 and <= 225 => libraries.WMagic10Images,
    115 or 116 => libraries.WMagic8Images,
    _ => libraries.WMagicImages
};

static TGameImages ExpectedEffectLibraryForLevel(int level, int effect, FakeLibraries libraries) => effect switch
{
    28 => libraries.WMagic6Images,
    66 => libraries.WMagicReImages,
    8 or 19 or 20 or 14 or 3 => libraries.WMagic7Images16,
    30 or 9 or 27 or 46 => libraries.WMagic8Images16,
    50 or 33 or 47 => libraries.WMagic9Images,
    _ => ExpectedEffectLibrary(effect, libraries)
};

static TGameImages ExpectedHitLibrary(int effect, FakeLibraries libraries) => effect switch
{
    >= 0 and <= 4 => libraries.WMagicImages,
    >= 5 and <= 7 => libraries.WMagic2Images,
    >= 8 and <= 10 => libraries.WMagic4Images,
    11 or 24 => libraries.WMagic5Images,
    12 or 13 => libraries.WMagic6Images,
    (>= 19 and <= 23) or 25 => libraries.CboEffect,
    26 => libraries.WMagic8Images,
    _ => libraries.WMagicImages
};

static TGameImages ExpectedHitLibraryForLevel(int level, int effect, FakeLibraries libraries) => effect switch
{
    0 or 1 or 2 => libraries.WMagic7Images16,
    3 => libraries.WMagic8Images16,
    13 => libraries.WMagic9Images,
    _ => ExpectedHitLibrary(effect, libraries)
};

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
    private static TGameImages New() => new(new FakeLibrary());

    public TGameImages WMagicImages { get; } = New();
    public TGameImages WMagic2Images { get; } = New();
    public TGameImages WMagic4Images { get; } = New();
    public TGameImages WMagic5Images { get; } = New();
    public TGameImages WMagic6Images { get; } = New();
    public TGameImages WMagic7Images16 { get; } = New();
    public TGameImages WMagic8Images { get; } = New();
    public TGameImages WMagic8Images16 { get; } = New();
    public TGameImages WMagic9Images { get; } = New();
    public TGameImages WMagic10Images { get; } = New();
    public TGameImages WMagicReImages { get; } = New();
    public TGameImages DragonImages { get; } = New();
    public TGameImages CboEffect { get; } = New();
    public TGameImages Monster22 { get; } = New();

    public TGameImages GetMonsterImage(int index) => index == 22
        ? Monster22
        : throw new ArgumentOutOfRangeException(nameof(index));
}
