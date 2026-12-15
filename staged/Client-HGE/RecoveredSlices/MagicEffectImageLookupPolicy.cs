using System;
using GameOfGeeM2.CSharp.ClientHge.Engine;
using GameOfGeeM2.CSharp.ClientHge.MagicImageOffsets;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>The image-library/offset pair written by Delphi GetEffectBase.</summary>
public readonly record struct MagicEffectImageLookup(TGameImages? Images, int Offset);

/// <summary>
/// Ports the deterministic image lookup branch of magiceff.pas:GetEffectBase. The caller
/// supplies the shared image table and the already-resolved global image references.
/// </summary>
public static class MagicEffectImageLookupPolicy
{
    public static MagicEffectImageLookup Resolve(
        int magic,
        int effectType,
        int newLevel,
        TMagicImageOffsetTable table,
        TGameImages? defaultMagicImages,
        TGameImages? dragonImages,
        TGameImages? monsterImage240,
        int playerX,
        int playerY)
    {
        ArgumentNullException.ThrowIfNull(table);

        TGameImages? images = null;
        int offset = 0;
        int level = Math.Clamp(newLevel, 0, 9);

        switch (effectType)
        {
            case 0:
                if (magic is >= 80 and <= 82)
                {
                    images = dragonImages;
                    if (magic == 80)
                        offset = playerX >= 84 ? 130 : 140;
                    else if (magic == 81)
                        offset = playerX >= 78 && playerY >= 48 ? 150 : 160;
                    else
                        offset = 180;
                }
                else if (magic == 89)
                {
                    images = dragonImages;
                    offset = 350;
                }
                else if (magic == 98)
                {
                    images = monsterImage240;
                    offset = 1010;
                }
                else
                {
                    images = defaultMagicImages;
                    if (magic is >= 0 and < MagicImageOffsetConstants.MAXEFFECT)
                    {
                        TImageOffset entry = table.GetEffect(level, magic);
                        offset = entry.ImageOffset;
                        images = entry.GameImages;
                    }
                }
                break;

            case 1:
                images = defaultMagicImages;
                if (magic is >= 0 and < MagicImageOffsetConstants.MAXHITEFFECT)
                {
                    TImageOffset entry = table.GetHitEffect(level, magic);
                    offset = entry.ImageOffset;
                    images = entry.GameImages;
                }
                break;

            // Delphi initializes the out parameters first, then leaves them unchanged for
            // unsupported mtype values.
            default:
                break;
        }

        return new MagicEffectImageLookup(images, offset);
    }
}
