namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Preserves TClientPickItems.SetData's early odd-length exit before it
/// computes a count or resizes the backing array. This also applies to
/// negative odd lengths because Delphi's signed remainder is nonzero there.
/// </summary>
public static class NegativeOddBufferLengthPolicy
{
    public static bool SetData(ClientPickItemsCfg target, byte[]? buffer, int bufferLength)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (bufferLength % ClientPickItemsCfg.EntrySize != 0)
            return false;

        target.SetData(buffer, bufferLength);
        return true;
    }
}
