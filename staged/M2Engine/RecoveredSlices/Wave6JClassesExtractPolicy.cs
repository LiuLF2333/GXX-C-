namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public enum JClassesListNotification
{
    Added,
    Extracted,
    Deleted
}

/// <summary>Exact pointer-identity extraction behavior of JClasses.CList.Extract.</summary>
public static class JClassesExtractPolicy
{
    /// <summary>
    /// Removes the first reference-identical item, suppresses the normal Deleted
    /// notification, then reports Extracted after list mutation. A null item can
    /// match a null slot; in that case Extracted is still notified with null.
    /// </summary>
    public static object? Extract(
        IList<object?> items,
        object? item,
        Action<object?, JClassesListNotification> notify)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(notify);

        int index = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (ReferenceEquals(items[i], item))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
            return null;

        object? extracted = item;
        items[index] = null;
        items.RemoveAt(index);
        notify(extracted, JClassesListNotification.Extracted);
        return extracted;
    }
}
