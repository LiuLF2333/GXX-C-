namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Models the Delphi GetHintInfo pointer result as a zero-or-one-element span. Mutating the
/// returned element updates the original active record, as writes through PNearActorHintInfo do.
/// Resolve immediately before use; a subsequent list growth may replace the backing array.
/// </summary>
public static class NearActorHintInfoReferencePolicy
{
    public static Span<NearActorHintInfo> Resolve(NearActorHintInfo[] items, int infoCount, int index)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (infoCount <= 0) return Span<NearActorHintInfo>.Empty;
        if (index < 0) index = infoCount - 1;
        if (index >= infoCount) return Span<NearActorHintInfo>.Empty;
        return items.AsSpan(index, 1);
    }
}
