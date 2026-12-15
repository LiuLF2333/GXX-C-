namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Configuration and storage counts read by TPlayObject capacity checks.</summary>
public readonly record struct StorageCapacitySnapshot(
    bool InfinityStorageEnabled,
    int ConfiguredInfinityStorageCount,
    int ExtensionCount);

/// <summary>
/// Ports TPlayObject.CanSaveToStorage and CanSaveToBigStorage. The caller supplies the
/// indexed storage count because Delphi's list indexing and list implementation belong to
/// the engine host; no missing-list fallback is invented here.
/// </summary>
public static class StorageCapacityPolicy
{
    public const int MaxStoreItem = 49;

    public static bool CanSaveToStorage(int indexedStorageCount) =>
        indexedStorageCount < MaxStoreItem;

    public static bool CanSaveToBigStorage(
        StorageCapacitySnapshot configuration,
        int bigStorageCount) =>
        (configuration.InfinityStorageEnabled || configuration.ExtensionCount > 0) &&
        bigStorageCount < configuration.ConfiguredInfinityStorageCount + configuration.ExtensionCount;
}
