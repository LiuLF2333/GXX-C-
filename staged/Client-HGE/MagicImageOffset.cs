using System;
using System.Linq;
using GameOfGeeM2.CSharp.ClientHge.Engine;

namespace GameOfGeeM2.CSharp.ClientHge.MagicImageOffsets;

public static class MagicImageOffsetConstants
{
    public const int MAXEFFECT = 255;
    public const int MAXHITEFFECT = 27;
}

/// <summary>Equivalent to the Delphi TImageOffset pair.</summary>
public readonly record struct TImageOffset(TGameImages? GameImages, int ImageOffset);

/// <summary>
/// Provides the image collections formerly read from MShare globals. Monster image index 22 is
/// exposed separately because the original uses g_WMonImages.Indexs[22].
/// </summary>
public interface IMagicImageOffsetImages
{
    TGameImages WMagicImages { get; }
    TGameImages WMagic2Images { get; }
    TGameImages WMagic4Images { get; }
    TGameImages WMagic5Images { get; }
    TGameImages WMagic6Images { get; }
    TGameImages WMagic7Images16 { get; }
    TGameImages WMagic8Images { get; }
    TGameImages WMagic8Images16 { get; }
    TGameImages WMagic9Images { get; }
    TGameImages WMagic10Images { get; }
    TGameImages WMagicReImages { get; }
    TGameImages DragonImages { get; }
    TGameImages CboEffect { get; }
    TGameImages GetMonsterImage(int index);
}

/// <summary>
/// Managed port of MagicImageOffset.pas. It builds the exact effect/hit image-offset tables,
/// then applies the source's nine-level overrides. All indices are zero-based, as in Delphi.
/// </summary>
public sealed class TMagicImageOffsetTable
{
    private IMagicImageOffsetImages? _images;

    public TImageOffset[,] EffectBase { get; } = new TImageOffset[10, MagicImageOffsetConstants.MAXEFFECT];
    public TImageOffset[,] HitEffectBase { get; } = new TImageOffset[10, MagicImageOffsetConstants.MAXHITEFFECT];

    public TImageOffset GetEffect(int level, int effect) => EffectBase[level, effect];
    public TImageOffset GetHitEffect(int level, int effect) => HitEffectBase[level, effect];

    /// <summary>Equivalent to MagicImageOffsetInit; resets all entries, sets row zero and clones all levels.</summary>
    public void MagicImageOffsetInit(IMagicImageOffsetImages images)
    {
        _images = images ?? throw new ArgumentNullException(nameof(images));
        Array.Clear(EffectBase);
        Array.Clear(HitEffectBase);

        for (int effect = 0; effect < MagicImageOffsetConstants.MAXEFFECT; effect++)
            EffectBase[0, effect] = new TImageOffset(images.WMagicImages, 0);
        for (int effect = 0; effect < MagicImageOffsetConstants.MAXHITEFFECT; effect++)
            HitEffectBase[0, effect] = new TImageOffset(images.WMagicImages, 0);

        EffectBase[0, 0] = EffectBase[0, 0] with { ImageOffset = 0 };
        EffectBase[0, 1] = EffectBase[0, 1] with { ImageOffset = 200 };
        EffectBase[0, 2] = EffectBase[0, 2] with { ImageOffset = 400 };
        EffectBase[0, 3] = EffectBase[0, 3] with { ImageOffset = 600 };
        EffectBase[0, 4] = EffectBase[0, 4] with { ImageOffset = 0 };
        EffectBase[0, 5] = EffectBase[0, 5] with { ImageOffset = 900 };
        EffectBase[0, 6] = EffectBase[0, 6] with { ImageOffset = 920 };
        EffectBase[0, 7] = EffectBase[0, 7] with { ImageOffset = 940 };
        EffectBase[0, 8] = EffectBase[0, 8] with { ImageOffset = 20 };
        EffectBase[0, 9] = EffectBase[0, 9] with { ImageOffset = 940 };
        EffectBase[0, 10] = EffectBase[0, 10] with { ImageOffset = 940 };
        EffectBase[0, 11] = EffectBase[0, 11] with { ImageOffset = 940 };
        EffectBase[0, 12] = EffectBase[0, 12] with { ImageOffset = 0 };
        EffectBase[0, 13] = EffectBase[0, 13] with { ImageOffset = 1380 };
        EffectBase[0, 14] = EffectBase[0, 14] with { ImageOffset = 1500 };
        EffectBase[0, 15] = EffectBase[0, 15] with { ImageOffset = 1520 };
        EffectBase[0, 16] = EffectBase[0, 16] with { ImageOffset = 940 };
        EffectBase[0, 17] = EffectBase[0, 17] with { ImageOffset = 1560 };
        EffectBase[0, 18] = EffectBase[0, 18] with { ImageOffset = 1590 };
        EffectBase[0, 19] = EffectBase[0, 19] with { ImageOffset = 1620 };
        EffectBase[0, 20] = EffectBase[0, 20] with { ImageOffset = 1650 };
        EffectBase[0, 21] = EffectBase[0, 21] with { ImageOffset = 1680 };
        EffectBase[0, 22] = EffectBase[0, 22] with { ImageOffset = 0 };
        EffectBase[0, 23] = EffectBase[0, 23] with { ImageOffset = 0 };
        EffectBase[0, 24] = EffectBase[0, 24] with { ImageOffset = 0 };
        EffectBase[0, 25] = EffectBase[0, 25] with { ImageOffset = 3960 };
        EffectBase[0, 26] = EffectBase[0, 26] with { ImageOffset = 1790 };
        EffectBase[0, 27] = EffectBase[0, 27] with { ImageOffset = 0 };
        EffectBase[0, 28] = EffectBase[0, 28] with { ImageOffset = 3880 };
        EffectBase[0, 29] = EffectBase[0, 29] with { ImageOffset = 3920 };
        EffectBase[0, 30] = EffectBase[0, 30] with { ImageOffset = 3840 };
        EffectBase[0, 31] = EffectBase[0, 31] with { ImageOffset = 600 };
        EffectBase[0, 32] = EffectBase[0, 32] with { ImageOffset = 600 };
        EffectBase[0, 33] = EffectBase[0, 33] with { ImageOffset = 130 };
        EffectBase[0, 34] = EffectBase[0, 34] with { ImageOffset = 160 };
        EffectBase[0, 35] = EffectBase[0, 35] with { ImageOffset = 190 };
        EffectBase[0, 36] = EffectBase[0, 36] with { ImageOffset = 0 };
        EffectBase[0, 37] = EffectBase[0, 37] with { ImageOffset = 210 };
        EffectBase[0, 38] = EffectBase[0, 38] with { ImageOffset = 400 };
        EffectBase[0, 39] = EffectBase[0, 39] with { ImageOffset = 600 };
        EffectBase[0, 40] = EffectBase[0, 40] with { ImageOffset = 1500 };
        EffectBase[0, 41] = EffectBase[0, 41] with { ImageOffset = 650 };
        EffectBase[0, 42] = EffectBase[0, 42] with { ImageOffset = -1 };
        EffectBase[0, 43] = EffectBase[0, 43] with { ImageOffset = 740 };
        EffectBase[0, 44] = EffectBase[0, 44] with { ImageOffset = 910 };
        EffectBase[0, 45] = EffectBase[0, 45] with { ImageOffset = 940 };
        EffectBase[0, 46] = EffectBase[0, 46] with { ImageOffset = 0 };
        EffectBase[0, 47] = EffectBase[0, 47] with { ImageOffset = 1040 };
        EffectBase[0, 48] = EffectBase[0, 48] with { ImageOffset = 1110 };
        EffectBase[0, 49] = EffectBase[0, 49] with { ImageOffset = 0 };
        EffectBase[0, 50] = EffectBase[0, 50] with { ImageOffset = 630 };
        EffectBase[0, 51] = EffectBase[0, 51] with { ImageOffset = 990 };
        EffectBase[0, 52] = EffectBase[0, 52] with { ImageOffset = 0 };
        EffectBase[0, 53] = EffectBase[0, 53] with { ImageOffset = 0 };
        EffectBase[0, 54] = EffectBase[0, 54] with { ImageOffset = 400 };
        EffectBase[0, 55] = EffectBase[0, 55] with { ImageOffset = 0 };
        EffectBase[0, 56] = EffectBase[0, 56] with { ImageOffset = 0 };
        EffectBase[0, 57] = EffectBase[0, 57] with { ImageOffset = 0 };
        EffectBase[0, 58] = EffectBase[0, 58] with { ImageOffset = 0 };
        EffectBase[0, 59] = EffectBase[0, 59] with { ImageOffset = 0 };
        EffectBase[0, 60] = EffectBase[0, 60] with { ImageOffset = 460 };
        EffectBase[0, 61] = EffectBase[0, 61] with { ImageOffset = 290 };
        EffectBase[0, 62] = EffectBase[0, 62] with { ImageOffset = 610 };
        EffectBase[0, 63] = EffectBase[0, 63] with { ImageOffset = 190 };
        EffectBase[0, 64] = EffectBase[0, 64] with { ImageOffset = 540 };
        EffectBase[0, 65] = EffectBase[0, 65] with { ImageOffset = 0 };
        EffectBase[0, 66] = EffectBase[0, 66] with { ImageOffset = 940 };
        EffectBase[0, 67] = EffectBase[0, 67] with { ImageOffset = 490 };
        EffectBase[0, 68] = EffectBase[0, 68] with { ImageOffset = 710 };
        EffectBase[0, 69] = EffectBase[0, 69] with { ImageOffset = 1560 };
        EffectBase[0, 70] = EffectBase[0, 70] with { ImageOffset = 1010 };
        EffectBase[0, 71] = EffectBase[0, 71] with { ImageOffset = 0 };
        EffectBase[0, 72] = EffectBase[0, 72] with { ImageOffset = 0 };
        EffectBase[0, 73] = EffectBase[0, 73] with { ImageOffset = 0 };
        EffectBase[0, 74] = EffectBase[0, 74] with { ImageOffset = 0 };
        EffectBase[0, 75] = EffectBase[0, 75] with { ImageOffset = 0 };
        EffectBase[0, 76] = EffectBase[0, 76] with { ImageOffset = 0 };
        EffectBase[0, 77] = EffectBase[0, 77] with { ImageOffset = 0 };
        EffectBase[0, 78] = EffectBase[0, 78] with { ImageOffset = 0 };
        EffectBase[0, 79] = EffectBase[0, 79] with { ImageOffset = 0 };
        EffectBase[0, 80] = EffectBase[0, 80] with { ImageOffset = 0 };
        EffectBase[0, 81] = EffectBase[0, 81] with { ImageOffset = 0 };
        EffectBase[0, 82] = EffectBase[0, 82] with { ImageOffset = 0 };
        EffectBase[0, 83] = EffectBase[0, 83] with { ImageOffset = 0 };
        EffectBase[0, 84] = EffectBase[0, 84] with { ImageOffset = 0 };
        EffectBase[0, 85] = EffectBase[0, 85] with { ImageOffset = 0 };
        EffectBase[0, 86] = EffectBase[0, 86] with { ImageOffset = 0 };
        EffectBase[0, 87] = EffectBase[0, 87] with { ImageOffset = 0 };
        EffectBase[0, 88] = EffectBase[0, 88] with { ImageOffset = 0 };
        EffectBase[0, 89] = EffectBase[0, 89] with { ImageOffset = 0 };
        EffectBase[0, 90] = EffectBase[0, 90] with { ImageOffset = 0 };
        EffectBase[0, 91] = EffectBase[0, 91] with { ImageOffset = 0 };
        EffectBase[0, 92] = EffectBase[0, 92] with { ImageOffset = 0 };
        EffectBase[0, 93] = EffectBase[0, 93] with { ImageOffset = 0 };
        EffectBase[0, 94] = EffectBase[0, 94] with { ImageOffset = 0 };
        EffectBase[0, 95] = EffectBase[0, 95] with { ImageOffset = 0 };
        EffectBase[0, 96] = EffectBase[0, 96] with { ImageOffset = 0 };
        EffectBase[0, 97] = EffectBase[0, 97] with { ImageOffset = 0 };
        EffectBase[0, 98] = EffectBase[0, 98] with { ImageOffset = 100 };
        EffectBase[0, 99] = EffectBase[0, 99] with { ImageOffset = 0 };
        EffectBase[0, 100] = EffectBase[0, 100] with { ImageOffset = 0 };
        EffectBase[0, 101] = EffectBase[0, 101] with { ImageOffset = 0 };
        EffectBase[0, 102] = EffectBase[0, 102] with { ImageOffset = 0 };
        EffectBase[0, 103] = EffectBase[0, 103] with { ImageOffset = 640 };
        EffectBase[0, 104] = EffectBase[0, 104] with { ImageOffset = 4210 };
        EffectBase[0, 105] = EffectBase[0, 105] with { ImageOffset = 800 };
        EffectBase[0, 106] = EffectBase[0, 106] with { ImageOffset = 1040 };
        EffectBase[0, 107] = EffectBase[0, 107] with { ImageOffset = 1200 };
        EffectBase[0, 108] = EffectBase[0, 108] with { ImageOffset = 1440 };
        EffectBase[0, 109] = EffectBase[0, 109] with { ImageOffset = 1600 };
        EffectBase[0, 110] = EffectBase[0, 110] with { ImageOffset = 1760 };
        EffectBase[0, 111] = EffectBase[0, 111] with { ImageOffset = -1 };
        EffectBase[0, 112] = EffectBase[0, 112] with { ImageOffset = -1 };
        EffectBase[0, 113] = EffectBase[0, 113] with { ImageOffset = -1 };
        EffectBase[0, 114] = EffectBase[0, 114] with { ImageOffset = -1 };
        EffectBase[0, 115] = EffectBase[0, 115] with { ImageOffset = 2040 };
        EffectBase[0, 116] = EffectBase[0, 116] with { ImageOffset = 2180 };
        EffectBase[0, 117] = EffectBase[0, 117] with { ImageOffset = -1 };
        EffectBase[0, 118] = EffectBase[0, 118] with { ImageOffset = -1 };
        EffectBase[0, 119] = EffectBase[0, 119] with { ImageOffset = -1 };
        EffectBase[0, 120] = EffectBase[0, 120] with { ImageOffset = -1 };
        EffectBase[0, 121] = EffectBase[0, 121] with { ImageOffset = -1 };
        EffectBase[0, 122] = EffectBase[0, 122] with { ImageOffset = -1 };
        EffectBase[0, 123] = EffectBase[0, 123] with { ImageOffset = -1 };
        EffectBase[0, 124] = EffectBase[0, 124] with { ImageOffset = -1 };
        EffectBase[0, 125] = EffectBase[0, 125] with { ImageOffset = -1 };
        EffectBase[0, 126] = EffectBase[0, 126] with { ImageOffset = -1 };
        EffectBase[0, 127] = EffectBase[0, 127] with { ImageOffset = -1 };
        EffectBase[0, 128] = EffectBase[0, 128] with { ImageOffset = -1 };
        EffectBase[0, 129] = EffectBase[0, 129] with { ImageOffset = -1 };
        EffectBase[0, 130] = EffectBase[0, 130] with { ImageOffset = -1 };
        EffectBase[0, 131] = EffectBase[0, 131] with { ImageOffset = -1 };
        EffectBase[0, 132] = EffectBase[0, 132] with { ImageOffset = -1 };
        EffectBase[0, 133] = EffectBase[0, 133] with { ImageOffset = -1 };
        EffectBase[0, 134] = EffectBase[0, 134] with { ImageOffset = -1 };
        EffectBase[0, 135] = EffectBase[0, 135] with { ImageOffset = -1 };
        EffectBase[0, 136] = EffectBase[0, 136] with { ImageOffset = -1 };
        EffectBase[0, 137] = EffectBase[0, 137] with { ImageOffset = -1 };
        EffectBase[0, 138] = EffectBase[0, 138] with { ImageOffset = -1 };
        EffectBase[0, 139] = EffectBase[0, 139] with { ImageOffset = -1 };
        EffectBase[0, 140] = EffectBase[0, 140] with { ImageOffset = -1 };
        EffectBase[0, 141] = EffectBase[0, 141] with { ImageOffset = -1 };
        EffectBase[0, 142] = EffectBase[0, 142] with { ImageOffset = -1 };
        EffectBase[0, 143] = EffectBase[0, 143] with { ImageOffset = -1 };
        EffectBase[0, 144] = EffectBase[0, 144] with { ImageOffset = -1 };
        EffectBase[0, 145] = EffectBase[0, 145] with { ImageOffset = -1 };
        EffectBase[0, 146] = EffectBase[0, 146] with { ImageOffset = -1 };
        EffectBase[0, 147] = EffectBase[0, 147] with { ImageOffset = -1 };
        EffectBase[0, 148] = EffectBase[0, 148] with { ImageOffset = -1 };
        EffectBase[0, 149] = EffectBase[0, 149] with { ImageOffset = -1 };
        EffectBase[0, 150] = EffectBase[0, 150] with { ImageOffset = -1 };
        EffectBase[0, 151] = EffectBase[0, 151] with { ImageOffset = -1 };
        EffectBase[0, 152] = EffectBase[0, 152] with { ImageOffset = -1 };
        EffectBase[0, 153] = EffectBase[0, 153] with { ImageOffset = -1 };
        EffectBase[0, 154] = EffectBase[0, 154] with { ImageOffset = -1 };
        EffectBase[0, 155] = EffectBase[0, 155] with { ImageOffset = -1 };
        EffectBase[0, 156] = EffectBase[0, 156] with { ImageOffset = -1 };
        EffectBase[0, 157] = EffectBase[0, 157] with { ImageOffset = -1 };
        EffectBase[0, 158] = EffectBase[0, 158] with { ImageOffset = -1 };
        EffectBase[0, 159] = EffectBase[0, 159] with { ImageOffset = -1 };
        EffectBase[0, 160] = EffectBase[0, 160] with { ImageOffset = -1 };
        EffectBase[0, 161] = EffectBase[0, 161] with { ImageOffset = -1 };
        EffectBase[0, 162] = EffectBase[0, 162] with { ImageOffset = -1 };
        EffectBase[0, 163] = EffectBase[0, 163] with { ImageOffset = -1 };
        EffectBase[0, 164] = EffectBase[0, 164] with { ImageOffset = -1 };
        EffectBase[0, 165] = EffectBase[0, 165] with { ImageOffset = -1 };
        EffectBase[0, 166] = EffectBase[0, 166] with { ImageOffset = -1 };
        EffectBase[0, 167] = EffectBase[0, 167] with { ImageOffset = -1 };
        EffectBase[0, 168] = EffectBase[0, 168] with { ImageOffset = -1 };
        EffectBase[0, 169] = EffectBase[0, 169] with { ImageOffset = -1 };
        EffectBase[0, 170] = EffectBase[0, 170] with { ImageOffset = -1 };
        EffectBase[0, 171] = EffectBase[0, 171] with { ImageOffset = -1 };
        EffectBase[0, 172] = EffectBase[0, 172] with { ImageOffset = -1 };
        EffectBase[0, 173] = EffectBase[0, 173] with { ImageOffset = -1 };
        EffectBase[0, 174] = EffectBase[0, 174] with { ImageOffset = -1 };
        EffectBase[0, 175] = EffectBase[0, 175] with { ImageOffset = -1 };
        EffectBase[0, 176] = EffectBase[0, 176] with { ImageOffset = -1 };
        EffectBase[0, 177] = EffectBase[0, 177] with { ImageOffset = -1 };
        EffectBase[0, 178] = EffectBase[0, 178] with { ImageOffset = -1 };
        EffectBase[0, 179] = EffectBase[0, 179] with { ImageOffset = -1 };
        EffectBase[0, 180] = EffectBase[0, 180] with { ImageOffset = -1 };
        EffectBase[0, 181] = EffectBase[0, 181] with { ImageOffset = -1 };
        EffectBase[0, 182] = EffectBase[0, 182] with { ImageOffset = -1 };
        EffectBase[0, 183] = EffectBase[0, 183] with { ImageOffset = -1 };
        EffectBase[0, 184] = EffectBase[0, 184] with { ImageOffset = -1 };
        EffectBase[0, 185] = EffectBase[0, 185] with { ImageOffset = -1 };
        EffectBase[0, 186] = EffectBase[0, 186] with { ImageOffset = -1 };
        EffectBase[0, 187] = EffectBase[0, 187] with { ImageOffset = -1 };
        EffectBase[0, 188] = EffectBase[0, 188] with { ImageOffset = -1 };
        EffectBase[0, 189] = EffectBase[0, 189] with { ImageOffset = -1 };
        EffectBase[0, 190] = EffectBase[0, 190] with { ImageOffset = -1 };
        EffectBase[0, 191] = EffectBase[0, 191] with { ImageOffset = -1 };
        EffectBase[0, 192] = EffectBase[0, 192] with { ImageOffset = -1 };
        EffectBase[0, 193] = EffectBase[0, 193] with { ImageOffset = -1 };
        EffectBase[0, 194] = EffectBase[0, 194] with { ImageOffset = -1 };
        EffectBase[0, 195] = EffectBase[0, 195] with { ImageOffset = -1 };
        EffectBase[0, 196] = EffectBase[0, 196] with { ImageOffset = -1 };
        EffectBase[0, 197] = EffectBase[0, 197] with { ImageOffset = -1 };
        EffectBase[0, 198] = EffectBase[0, 198] with { ImageOffset = 100 };
        EffectBase[0, 199] = EffectBase[0, 199] with { ImageOffset = 280 };
        EffectBase[0, 200] = EffectBase[0, 200] with { ImageOffset = 160 };
        EffectBase[0, 201] = EffectBase[0, 201] with { ImageOffset = 120 };
        EffectBase[0, 202] = EffectBase[0, 202] with { ImageOffset = 0 };
        EffectBase[0, 203] = EffectBase[0, 203] with { ImageOffset = 200 };
        EffectBase[0, 204] = EffectBase[0, 204] with { ImageOffset = 360 };
        EffectBase[0, 205] = EffectBase[0, 205] with { ImageOffset = 60 };
        EffectBase[0, 206] = EffectBase[0, 206] with { ImageOffset = -1 };
        EffectBase[0, 207] = EffectBase[0, 207] with { ImageOffset = 1620 };
        EffectBase[0, 208] = EffectBase[0, 208] with { ImageOffset = 1630 };
        EffectBase[0, 209] = EffectBase[0, 209] with { ImageOffset = 1660 };
        InitializeEffectImages(images);

        HitEffectBase[0, 0] = HitEffectBase[0, 0] with { ImageOffset = 800 };
        HitEffectBase[0, 1] = HitEffectBase[0, 1] with { ImageOffset = 1410 };
        HitEffectBase[0, 2] = HitEffectBase[0, 2] with { ImageOffset = 1700 };
        HitEffectBase[0, 3] = HitEffectBase[0, 3] with { ImageOffset = 3480 };
        HitEffectBase[0, 4] = HitEffectBase[0, 4] with { ImageOffset = 3390 };
        HitEffectBase[0, 5] = HitEffectBase[0, 5] with { ImageOffset = 40 };
        HitEffectBase[0, 6] = HitEffectBase[0, 6] with { ImageOffset = 220 };
        HitEffectBase[0, 7] = HitEffectBase[0, 7] with { ImageOffset = 740 };
        HitEffectBase[0, 8] = HitEffectBase[0, 8] with { ImageOffset = 10 };
        HitEffectBase[0, 9] = HitEffectBase[0, 9] with { ImageOffset = 495 };
        HitEffectBase[0, 10] = HitEffectBase[0, 10] with { ImageOffset = 310 };
        HitEffectBase[0, 11] = HitEffectBase[0, 11] with { ImageOffset = 470 };
        HitEffectBase[0, 12] = HitEffectBase[0, 12] with { ImageOffset = 1 };
        HitEffectBase[0, 13] = HitEffectBase[0, 13] with { ImageOffset = 512 };
        HitEffectBase[0, 14] = HitEffectBase[0, 14] with { ImageOffset = 0 };
        HitEffectBase[0, 15] = HitEffectBase[0, 15] with { ImageOffset = 0 };
        HitEffectBase[0, 16] = HitEffectBase[0, 16] with { ImageOffset = 0 };
        HitEffectBase[0, 17] = HitEffectBase[0, 17] with { ImageOffset = 0 };
        HitEffectBase[0, 18] = HitEffectBase[0, 18] with { ImageOffset = 0 };
        HitEffectBase[0, 19] = HitEffectBase[0, 19] with { ImageOffset = 160 };
        HitEffectBase[0, 20] = HitEffectBase[0, 20] with { ImageOffset = 320 };
        HitEffectBase[0, 21] = HitEffectBase[0, 21] with { ImageOffset = 560 };
        HitEffectBase[0, 22] = HitEffectBase[0, 22] with { ImageOffset = 80 };
        HitEffectBase[0, 23] = HitEffectBase[0, 23] with { ImageOffset = 0 };
        HitEffectBase[0, 24] = HitEffectBase[0, 24] with { ImageOffset = 630 };
        HitEffectBase[0, 25] = HitEffectBase[0, 25] with { ImageOffset = 400 };
        HitEffectBase[0, 26] = HitEffectBase[0, 26] with { ImageOffset = 2380 };
        InitializeHitImages(images);

        for (int level = 1; level <= 9; level++)
            for (int effect = 0; effect < MagicImageOffsetConstants.MAXEFFECT; effect++)
                EffectBase[level, effect] = EffectBase[0, effect];
        for (int level = 1; level <= 9; level++)
            for (int effect = 0; effect < MagicImageOffsetConstants.MAXHITEFFECT; effect++)
                HitEffectBase[level, effect] = HitEffectBase[0, effect];

        MagicImageOffsetInitLevel();
    }

    /// <summary>Equivalent to MagicImageOffsetInitLevel; safe to call after the base init.</summary>
    public void MagicImageOffsetInitLevel()
    {
        var images = _images ?? throw new InvalidOperationException("Call MagicImageOffsetInit first.");
        for (int level = 1; level <= 9; level++)
        {
            SetEffect(level, 28, 690, images.WMagic6Images);
            SetEffect(level, 66, 900, images.WMagicReImages);
            SetEffect(level, 8, 120 + ((level - 1) * 10), images.WMagic7Images16);
            SetEffect(level, 19, (level - 1) * 10, images.WMagic7Images16);
            SetEffect(level, 30, (level - 1) * 10, images.WMagic8Images16);
            SetEffect(level, 9, 500 + ((level - 1) * 10), images.WMagic8Images16);
            SetEffect(level, 20, 260 + ((level - 1) * 10), images.WMagic7Images16);
            SetEffect(level, 50, 430 + ((level - 1) * 10), images.WMagic9Images);
            SetEffect(level, 33, 280 + ((level - 1) * 10), images.WMagic9Images);
            SetEffect(level, 3, 440 + ((level - 1) * 20), images.WMagic7Images16);
            int vampireOffset = level <= 3 ? 630 + ((level - 1) * 20)
                : level <= 6 ? 780 + ((level - 4) * 20)
                : 930 + ((level - 7) * 20);
            SetEffect(level, 47, vampireOffset, images.WMagic9Images);
            int summonOffset = level <= 3 ? 160 : level <= 6 ? 180 : 200;
            SetEffect(level, 27, summonOffset, images.WMagic8Images16);
            SetEffect(level, 46, summonOffset, images.WMagic8Images16);
            SetEffect(level, 14, 1020, images.WMagic7Images16);
        }

        int[] hitRows = { 1, 4, 7 };
        int[] hitBases = { 1600, 1690, 1780 };
        int[] stabBases = { 2140, 2230, 2320 };
        int[] fireBases = { 1660, 1750, 1840 };
        int[] moonBases = { 1870, 1960, 2050 };
        int[] sunBases = { 0, 90, 180 };
        for (int group = 0; group < 3; group++)
        {
            int level = hitRows[group];
            SetHit(level, 0, hitBases[group], images.WMagic7Images16);
            SetHit(level, 1, stabBases[group], images.WMagic7Images16);
            SetHit(level, 3, fireBases[group], images.WMagic8Images16);
            SetHit(level, 2, moonBases[group], images.WMagic7Images16);
            SetHit(level, 13, sunBases[group], images.WMagic9Images);

            // Source copies the three anchor skill records into the two intervening levels
            // within each skill-level tier (1-3, 4-6, 7-9).
            TImageOffset[] anchor = Enumerable.Range(0, 5)
                .Select(i => HitEffectBase[level, new[] { 0, 1, 3, 2, 13 }[i]]).ToArray();
            int[] indices = { 0, 1, 3, 2, 13 };
            for (int copyLevel = level + 1; copyLevel <= Math.Min(level + 2, 9); copyLevel++)
                for (int i = 0; i < indices.Length; i++)
                    HitEffectBase[copyLevel, indices[i]] = anchor[i];
        }
    }

    private void InitializeEffectImages(IMagicImageOffsetImages images)
    {
        for (int i = 0; i < MagicImageOffsetConstants.MAXEFFECT; i++)
        {
            TGameImages? library = i switch
            {
                8 or 27 or 31 or 33 or 34 or 35 or (>= 37 and <= 39) or (>= 41 and <= 48) or 66 => images.WMagic2Images,
                36 => images.GetMonsterImage(22),
                >= 80 and <= 82 => images.DragonImages,
                89 => images.DragonImages,
                >= 59 and <= 64 => images.WMagic4Images,
                50 or 67 or 68 => images.WMagic6Images,
                51 or 70 => images.WMagic2Images,
                198 or 199 or 73 => images.WMagic5Images,
                >= 99 and <= 110 or 54 => images.CboEffect,
                201 => images.WMagic6Images,
                >= 202 and <= 225 => images.WMagic10Images,
                115 or 116 => images.WMagic8Images,
                _ => images.WMagicImages
            };
            EffectBase[0, i] = EffectBase[0, i] with { GameImages = library };
        }
    }

    private void InitializeHitImages(IMagicImageOffsetImages images)
    {
        for (int i = 0; i < MagicImageOffsetConstants.MAXHITEFFECT; i++)
        {
            TGameImages? library = i switch
            {
                >= 0 and <= 4 => images.WMagicImages,
                >= 5 and <= 7 => images.WMagic2Images,
                >= 8 and <= 10 => images.WMagic4Images,
                11 => images.WMagic5Images,
                12 or 13 => images.WMagic6Images,
                (>= 19 and <= 23) or 25 => images.CboEffect,
                24 => images.WMagic5Images,
                26 => images.WMagic8Images,
                _ => images.WMagicImages
            };
            HitEffectBase[0, i] = HitEffectBase[0, i] with { GameImages = library };
        }
    }

    private void SetEffect(int level, int index, int offset, TGameImages images) =>
        EffectBase[level, index] = new TImageOffset(images, offset);

    private void SetHit(int level, int index, int offset, TGameImages images) =>
        HitEffectBase[level, index] = new TImageOffset(images, offset);
}
