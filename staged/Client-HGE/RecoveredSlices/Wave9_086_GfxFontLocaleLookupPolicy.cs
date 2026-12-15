using System.Globalization;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

public readonly record struct GfxFontLookupKey(string Name, int Size, int Style);

/// <summary>Models Delphi CompareText lookup order for cached texture fonts.</summary>
public static class Wave9_086_GfxFontLocaleLookupPolicy
{
    public static int Find(IReadOnlyList<GfxFontLookupKey> fonts, string name, int size, int style,
        CompareInfo comparer, bool emptyNameMatchesAnyName = false)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(comparer);

        for (int i = 0; i < fonts.Count; i++)
        {
            GfxFontLookupKey font = fonts[i];
            if (font.Size != size || font.Style != style)
                continue;

            if ((emptyNameMatchesAnyName && name.Length == 0) ||
                comparer.Compare(font.Name, name, CompareOptions.IgnoreCase) == 0)
                return i;
        }

        return -1;
    }
}
