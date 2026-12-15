using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(StorageCapacityPolicy.CanSaveToStorage(0), "empty storage accepts an item");
Check(StorageCapacityPolicy.CanSaveToStorage(48), "count below the fixed capacity accepts");
Check(!StorageCapacityPolicy.CanSaveToStorage(49), "exact fixed capacity rejects");
Check(StorageCapacityPolicy.CanSaveToStorage(-1), "negative host count follows direct Delphi comparison");

var disabled = new StorageCapacitySnapshot(false, 100, 0);
Check(!StorageCapacityPolicy.CanSaveToBigStorage(disabled, 0), "disabled infinity storage rejects even with room");
var configured = new StorageCapacitySnapshot(true, 100, 0);
Check(configured.ConfiguredInfinityStorageCount == 100 &&
      StorageCapacityPolicy.CanSaveToBigStorage(configured, 99), "enabled storage accepts below configured count");
Check(!StorageCapacityPolicy.CanSaveToBigStorage(configured, 100), "configured count is exclusive");

var extension = new StorageCapacitySnapshot(false, 100, 5);
Check(StorageCapacityPolicy.CanSaveToBigStorage(extension, 104), "extension enables storage and adds capacity");
Check(!StorageCapacityPolicy.CanSaveToBigStorage(extension, 105), "extended capacity is exclusive");
var noRoom = new StorageCapacitySnapshot(true, 0, 0);
Check(!StorageCapacityPolicy.CanSaveToBigStorage(noRoom, 0), "zero configured capacity rejects at equality");

Console.WriteLine("StorageCapacityPolicy checks passed.");
