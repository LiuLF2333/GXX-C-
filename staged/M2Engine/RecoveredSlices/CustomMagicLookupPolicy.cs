namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public interface ICustomMagicLookupHost<TMagic> where TMagic : class
{
    bool MultiThreadRun { get; }
    int Count { get; }
    void LockRead(int reason);
    TMagic? GetAt(int index);
    ushort GetMagicId(TMagic magic);
    void UnlockRead();
}

/// <summary>
/// Ports GetCustomMagicConfig from uCustomMagicUtils.pas. In particular, the
/// optional shared-list lock uses Delphi lock reason 6 and duplicate IDs return
/// the first object in list order.
/// </summary>
public static class CustomMagicLookupPolicy
{
    public static TMagic? Find<TMagic>(ushort magicId, ICustomMagicLookupHost<TMagic> host)
        where TMagic : class
    {
        ArgumentNullException.ThrowIfNull(host);

        if (host.MultiThreadRun)
            host.LockRead(6);

        try
        {
            // Delphi evaluates the for-loop upper bound once before iterating.
            int count = host.Count;
            for (int index = 0; index < count; index++)
            {
                TMagic? magic = host.GetAt(index);
                // A nil list entry in Delphi faults when MagicID is dereferenced;
                // preserve that failure rather than silently skipping it.
                if (host.GetMagicId(magic!) == magicId)
                    return magic;
            }

            return null;
        }
        finally
        {
            // The source rechecks g_MultiThreadRun here rather than remembering
            // whether LockR was called on entry.
            if (host.MultiThreadRun)
                host.UnlockRead();
        }
    }
}
