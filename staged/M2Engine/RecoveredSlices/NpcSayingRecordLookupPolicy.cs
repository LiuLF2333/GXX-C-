namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Minimal record projection used by TNormNpc's sorted saying lookup.</summary>
public sealed class NpcSayingRecord
{
    public NpcSayingRecord(string label, object? payload = null)
    {
        Label = label ?? throw new ArgumentNullException(nameof(label));
        Payload = payload;
    }

    public string Label { get; }
    public object? Payload { get; }
}

/// <summary>
/// Ports TNormNpc.GetSayingRecordFromRecordList. The source assumes its input list is
/// already sorted and returns the first equality reached by its binary-search walk,
/// which may be any matching duplicate. Delphi CompareText is supplied by the host.
/// </summary>
public static class NpcSayingRecordLookupPolicy
{
    public static NpcSayingRecord? Find(
        IReadOnlyList<NpcSayingRecord?>? records,
        string? label,
        Comparison<string> compareText)
    {
        ArgumentNullException.ThrowIfNull(compareText);

        if (records is null || string.IsNullOrEmpty(label))
            return null;

        int low = 0;
        int high = records.Count - 1;
        while (low <= high)
        {
            int index = unchecked((low + high) >> 1);
            NpcSayingRecord record = records[index]!;
            int comparison = compareText(record.Label, label);
            if (comparison < 0)
            {
                low = index + 1;
            }
            else
            {
                high = index - 1;
                if (comparison == 0)
                    return record;
            }
        }

        return null;
    }
}
