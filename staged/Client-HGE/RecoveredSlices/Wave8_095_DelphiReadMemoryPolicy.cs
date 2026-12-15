namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Models the legacy LoadDxControl.ReadMemory helper's partial-read contract.
/// A short read copies only the available bytes and leaves the destination tail untouched.
/// </summary>
public static class Wave8_095_DelphiReadMemoryPolicy
{
    public static int Read(ReadOnlySpan<byte> memory, int position, Span<byte> destination, int count)
    {
        if (position < 0 || count < 0 || position >= memory.Length || count == 0)
            return 0;

        if (count > destination.Length)
            throw new ArgumentException("The destination must be at least as large as the requested count.", nameof(destination));

        var available = memory.Length - position;
        var copied = Math.Min(available, count);
        memory.Slice(position, copied).CopyTo(destination);
        return copied;
    }
}
