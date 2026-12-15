namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Captures the asymmetry in Delphi's final UserShop money-group flush: unlike an
/// intermediate flush, it does not require the master name to be non-empty.
/// </summary>
public static class UserShopFinalGroupPolicy
{
    public static bool ShouldAppendFinalGroup(ReadOnlySpan<long> amounts)
    {
        foreach (long amount in amounts)
        {
            if (amount != 0)
                return true;
        }

        return false;
    }

    public static bool ShouldAppendIntermediateGroup(string? masterName, ReadOnlySpan<long> amounts)
    {
        return !string.IsNullOrEmpty(masterName) && ShouldAppendFinalGroup(amounts);
    }
}
