using GameOfGeeM2.CSharp.ClientHge.Engine;
using GameOfGeeM2.CSharp.ClientHge.MagicImageOffsets;

var libs = new FakeLibraries();
var offsets = new TMagicImageOffsetTable();
offsets.MagicImageOffsetInit(libs);
if (!ReferenceEquals(offsets.EffectBase[0, 39].GameImages, libs.WMagic2Images))
    throw new Exception("effect 39 uses WMagic2Images");
if (!ReferenceEquals(offsets.EffectBase[0, 40].GameImages, libs.WMagicImages))
    throw new Exception("effect 40 keeps the default WMagicImages library");
if (!ReferenceEquals(offsets.EffectBase[0, 41].GameImages, libs.WMagic2Images))
    throw new Exception("effect 41 resumes WMagic2Images");
if (offsets.EffectBase[0, 0].ImageOffset != 0 || offsets.EffectBase[0, 50].ImageOffset != 630) throw new Exception("base offset mismatch");
if (offsets.EffectBase[0, 202].ImageOffset != 0 || offsets.EffectBase[0, 210].ImageOffset != 0) throw new Exception("unassigned offsets must remain zero");
if (offsets.EffectBase[1, 8].ImageOffset != 120 || offsets.EffectBase[9, 8].ImageOffset != 200) throw new Exception("level lightning offset mismatch");
if (offsets.EffectBase[1, 47].ImageOffset != 630 || offsets.EffectBase[9, 47].ImageOffset != 970) throw new Exception("level vampire offset mismatch");
if (offsets.HitEffectBase[2, 0] != offsets.HitEffectBase[1, 0] || offsets.HitEffectBase[8, 13].ImageOffset != 180) throw new Exception("hit level copy mismatch");
if (!ReferenceEquals(offsets.EffectBase[8, 50].GameImages, libs.WMagic9Images)) throw new Exception("effect image library mismatch");
offsets.MagicImageOffsetInitLevel();
Console.WriteLine("MagicImageOffset smoke passed");

sealed class FakeLibrary : IActorImageLibrary
{
    public TTexture? GetCachedImage(int index, TColorEffect colorEffect, ref int offsetX, ref int offsetY) => null;
}

sealed class FakeLibraries : IMagicImageOffsetImages
{
    private TGameImages New() => new(new FakeLibrary());
    public TGameImages WMagicImages { get; } = new(new FakeLibrary());
    public TGameImages WMagic2Images { get; } = new(new FakeLibrary());
    public TGameImages WMagic4Images { get; } = new(new FakeLibrary());
    public TGameImages WMagic5Images { get; } = new(new FakeLibrary());
    public TGameImages WMagic6Images { get; } = new(new FakeLibrary());
    public TGameImages WMagic7Images16 { get; } = new(new FakeLibrary());
    public TGameImages WMagic8Images { get; } = new(new FakeLibrary());
    public TGameImages WMagic8Images16 { get; } = new(new FakeLibrary());
    public TGameImages WMagic9Images { get; } = new(new FakeLibrary());
    public TGameImages WMagic10Images { get; } = new(new FakeLibrary());
    public TGameImages WMagicReImages { get; } = new(new FakeLibrary());
    public TGameImages DragonImages { get; } = new(new FakeLibrary());
    public TGameImages CboEffect { get; } = new(new FakeLibrary());
    public TGameImages GetMonsterImage(int index) => index == 22 ? WMagicImages : throw new ArgumentOutOfRangeException(nameof(index));
}
