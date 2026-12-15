namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Host access to the two TSpinEdit controls used by the recommendation click.</summary>
public interface IRecommendedPreAllocationHost
{
    /// <summary>Read seClientSendBlockSize.Value; the Delphi handler re-reads it on each loop iteration.</summary>
    int ReadClientSendBlockSizeKiB();

    /// <summary>Write the final result to sePreAllocatedCount.Value.</summary>
    void WritePreAllocatedCount(int value);
}

/// <summary>
/// Behavioral port of TFrmMain.lblRecommendPreAllocatedCountClick. It estimates the
/// per-connection allocation using the exact 32-bit Delphi Integer operations, loop cap,
/// and final signed integer division seen in the recovered handler.
/// </summary>
public static class RecommendedPreAllocationPolicy
{
    private const int TotalBudgetBytes = 314_572_800;
    private const int BlockStrideBytes = 128;
    private const int PerBlockOverheadBytes = 56;
    private const int MaximumIterations = 65;

    public static int Apply(IRecommendedPreAllocationHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        int iteration = 0;
        int sum = 0;
        while (true)
        {
            int blockBytes = unchecked(iteration * BlockStrideBytes);
            sum = unchecked(sum + blockBytes);
            sum = unchecked(sum + PerBlockOverheadBytes);

            // Keep this property read inside the loop: the original handler calls the
            // spin edit getter each iteration rather than caching the configured value.
            int thresholdBytes = unchecked(host.ReadClientSendBlockSizeKiB() * 1024);
            if (blockBytes >= thresholdBytes)
                break;

            iteration = unchecked(iteration + 1);
            if (iteration == MaximumIterations)
                break;
        }

        int recommendation = TotalBudgetBytes / sum;
        host.WritePreAllocatedCount(recommendation);
        return recommendation;
    }
}
