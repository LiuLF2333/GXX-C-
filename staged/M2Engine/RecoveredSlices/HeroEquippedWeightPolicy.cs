namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public interface IHeroEquippedItemWeightLookup
{
    int? GetStandardItemWeight(int itemIndex);
}

/// <summary>Ports THeroObject.GetUserItemWeitht's equipped, jewelry-box and god-bless accumulation.</summary>
public static class HeroEquippedWeightPolicy
{
    public static int GetUserItemWeight(
        int excludeSlot,
        IReadOnlyList<int> useItemIndices,
        IReadOnlyList<int> jewelryItemIndices,
        IReadOnlyList<int> godBlessItemIndices,
        int jewelryFirstSlot,
        int jewelryLastSlot,
        int godBlessFirstSlot,
        int godBlessLastSlot,
        IHeroEquippedItemWeightLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(useItemIndices);
        ArgumentNullException.ThrowIfNull(jewelryItemIndices);
        ArgumentNullException.ThrowIfNull(godBlessItemIndices);
        ArgumentNullException.ThrowIfNull(lookup);

        int total = 0;
        for (int i = 0; i < useItemIndices.Count; i++)
        {
            if (excludeSlot == -1 || (i != excludeSlot && i != 1 && i != 2))
            {
                int? weight = lookup.GetStandardItemWeight(useItemIndices[i]);
                if (weight.HasValue) total = unchecked(total + weight.Value);
            }
        }

        for (int i = 0; i < jewelryItemIndices.Count; i++)
        {
            if (excludeSlot == -1 || i < jewelryFirstSlot || i > jewelryLastSlot ||
                i != excludeSlot - jewelryFirstSlot)
            {
                int? weight = lookup.GetStandardItemWeight(jewelryItemIndices[i]);
                if (weight.HasValue) total = Math.Min(ushort.MaxValue, unchecked(total + weight.Value));
            }
        }

        for (int i = 0; i < godBlessItemIndices.Count; i++)
        {
            if (excludeSlot == -1 || i < godBlessFirstSlot || i > godBlessLastSlot ||
                i != excludeSlot - godBlessFirstSlot)
            {
                int? weight = lookup.GetStandardItemWeight(godBlessItemIndices[i]);
                if (weight.HasValue) total = Math.Min(ushort.MaxValue, unchecked(total + weight.Value));
            }
        }

        return total;
    }
}
