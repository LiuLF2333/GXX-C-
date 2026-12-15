namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Exact effect-index image-library classification from MagicImageOffsetInit.</summary>
public static class Wave9_098_MagicEffectImageLibraryPolicy
{
    public static bool UsesWMagic2Images(int effectIndex) => effectIndex is
        8 or 27 or 31 or 33 or 34 or 35 or
        (>= 37 and <= 39) or (>= 41 and <= 48) or 66 or 51 or 70;
}
