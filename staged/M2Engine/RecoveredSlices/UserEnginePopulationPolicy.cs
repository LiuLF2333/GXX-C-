namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Merchant fields read by TUserEngine.MerchantExists.</summary>
public interface IUserEngineMerchant
{
    bool IsGhost { get; }
    object? EnvironmentIdentity { get; }
    int CurrentX { get; }
    int CurrentY { get; }
}

/// <summary>
/// Adapter over TUserEngine.m_MerchantList. Count and GetAt must read the live list while the
/// acquired read-lock lease is held. The reason value preserves the source LockR(4) diagnostic id.
/// </summary>
public interface IUserEngineMerchantRegistry
{
    IDisposable AcquireReadLock(int reason);
    int Count { get; }
    IUserEngineMerchant? GetAt(int index);
}

/// <summary>Population/query policies recovered from M2Engine/UsrEngn.pas.</summary>
public static class UserEnginePopulationPolicy
{
    public const int MerchantExistsReadLockReason = 4;

    /// <summary>
    /// Translation of TUserEngine.MerchantExists: under the merchant-list read lock, return true
    /// for the first non-null, non-ghost merchant whose environment object is the exact same
    /// instance and whose current coordinates match. The lock is released on match or exception.
    /// </summary>
    public static bool MerchantExists(
        IUserEngineMerchantRegistry registry,
        object? environmentIdentity,
        int x,
        int y)
    {
        ArgumentNullException.ThrowIfNull(registry);
        using (registry.AcquireReadLock(MerchantExistsReadLockReason))
        {
            int count = registry.Count;
            for (int i = 0; i < count; i++)
            {
                IUserEngineMerchant? merchant = registry.GetAt(i);
                if (merchant is not null &&
                    !merchant.IsGhost &&
                    ReferenceEquals(merchant.EnvironmentIdentity, environmentIdentity) &&
                    merchant.CurrentX == x &&
                    merchant.CurrentY == y)
                    return true;
            }
            return false;
        }
    }
}
