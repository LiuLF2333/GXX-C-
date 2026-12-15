namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Delphi AsyncCalls thread-limit state transition from AsyncCalls.pas.</summary>
public sealed class AsyncCallThreadLimitPolicy
{
    public const int AllocatedThreadSlots = 256;
    private readonly int _allocatedCount;
    private int _maxThreads;

    public AsyncCallThreadLimitPolicy(int initialMaxThreads, int allocatedCount = AllocatedThreadSlots)
    {
        if (allocatedCount < 0) throw new ArgumentOutOfRangeException(nameof(allocatedCount));
        _allocatedCount = allocatedCount;
        _maxThreads = ClampForAssignment(initialMaxThreads);
    }

    public int MaxThreads => _maxThreads;
    public int AllocatedCount => _allocatedCount;

    /// <summary>
    /// Matches SetMaxAsyncCallThreads: values at/above the fixed thread-array
    /// length are reduced to its length; negative values leave state unchanged.
    /// </summary>
    public bool TrySetMaxThreads(int requested)
    {
        if (requested >= _allocatedCount)
            requested = _allocatedCount;
        if (requested < 0)
            return false;
        _maxThreads = requested;
        return true;
    }

    private int ClampForAssignment(int value) => value >= _allocatedCount ? _allocatedCount : Math.Max(value, 0);
}
