using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GameOfGeeM2.CSharp.M2Engine;

public delegate T ShopRecordReader<T>(ReadOnlySpan<byte> bytes);
public delegate void ShopRecordWriter(Span<byte> bytes);

/// <summary>
/// Managed port of the legacy UserShopDB unit. The original file stores Delphi packed
/// records containing short strings, TDateTime, a large TUserItem, and a native pointer.
/// The exact Grobal2 record layout is compiler/version dependent, so a host must supply
/// IUserShopBinaryCodec to translate those records without guessing their byte layout.
/// This keeps the database operations and index semantics portable while making the
/// binary compatibility boundary explicit.
/// </summary>
public interface IUserShopBinaryCodec
{
    /// <summary>Size of TUserShop minus its trailing runtime nOffset field.</summary>
    int ShopRecordSize { get; }

    /// <summary>Size of TUserShopItem minus nOffset and the trailing runtime pointer.</summary>
    int ShopItemRecordSize { get; }

    LegacyUserShopRecord ReadShop(ReadOnlySpan<byte> data);
    void WriteShop(LegacyUserShopRecord record, Span<byte> destination);
    LegacyUserShopItemRecord ReadShopItem(ReadOnlySpan<byte> data);
    void WriteShopItem(LegacyUserShopItemRecord record, Span<byte> destination);
}

/// <summary>Host bridge for the original g_UserShopDB.GetShop lookup.</summary>
public interface IUserShopLookup
{
    LegacyUserShopRecord? GetShop(string masterName);
}

public sealed class LegacyUserShopRecord
{
    public bool Deleted { get; set; }
    public bool Business { get; set; }
    public string Account { get; set; } = string.Empty;
    public string ShopName { get; set; } = string.Empty;
    public string MasterName { get; set; } = string.Empty;
    public DateTime CreateDate { get; set; }
    public int MaxShopItemCount { get; set; }
    public int MaxStorageItemCount { get; set; }
    public int SellItemCount { get; set; }
    public int CareValue { get; set; }
    public DateTime LastDate { get; set; }
    public int[] Parameters { get; set; } = new int[7];
    public long Offset { get; internal set; }
}

/// <summary>
/// User-item value passed between the shop subsystem and the host's Grobal2 adapter.
/// MakeIndex is the field used for shop-item indexing; Payload carries all other packed
/// TUserItem fields so this unit does not invent a different item representation.
/// </summary>
public sealed class ShopUserItem
{
    public int MakeIndex { get; set; }
    public byte[] Payload { get; set; } = Array.Empty<byte>();

    public ShopUserItem Clone() => new() { MakeIndex = MakeIndex, Payload = (byte[])Payload.Clone() };
}

public sealed class LegacyUserShopItemRecord
{
    public bool Deleted { get; set; }
    public bool AllowSell { get; set; }
    public bool MoneyCollected { get; set; }
    public byte ItemType { get; set; }
    public byte MoneyType { get; set; }
    public int Price { get; set; }
    public DateTime CreateDate { get; set; }
    public ShopUserItem UserItem { get; set; } = new();
    public string Account { get; set; } = string.Empty;
    public string ShopName { get; set; } = string.Empty;
    public string MasterName { get; set; } = string.Empty;
    public string BuyerName { get; set; } = string.Empty;
    public long Offset { get; internal set; }
    public LegacyUserShopRecord? Shop { get; set; }
}

/// <summary>Case-sensitive, locale-sorted name buckets corresponding to TQuickNameList.</summary>
public sealed class QuickNameList<T>
{
    private readonly List<KeyValuePair<string, List<T>>> _entries = new();

    public int Count => _entries.Count;
    public IReadOnlyList<KeyValuePair<string, List<T>>> Entries => _entries;
    public void Clear() => _entries.Clear();

    public int GetIndex(string name)
    {
        var low = 0;
        var high = _entries.Count - 1;
        while (low <= high)
        {
            var mid = low + ((high - low) >> 1);
            var comparison = CompareStr(name, _entries[mid].Key);
            if (comparison == 0) return mid;
            if (comparison < 0) high = mid - 1;
            else low = mid + 1;
        }
        return -1;
    }

    public List<T>? Get(string name)
    {
        var index = GetIndex(name);
        return index < 0 ? null : _entries[index].Value;
    }

    public int AddRecord(string name, T value)
    {
        var low = 0;
        var high = _entries.Count;
        while (low < high)
        {
            var mid = low + ((high - low) >> 1);
            if (CompareStr(_entries[mid].Key, name) < 0) low = mid + 1;
            else high = mid;
        }
        if (low < _entries.Count && CompareStr(_entries[low].Key, name) == 0)
        {
            _entries[low].Value.Add(value);
            return low;
        }
        _entries.Insert(low, new KeyValuePair<string, List<T>>(name, new List<T> { value }));
        return low;
    }

    public bool RemoveValue(string name, T value)
    {
        var index = GetIndex(name);
        if (index < 0 || !_entries[index].Value.Remove(value)) return false;
        if (_entries[index].Value.Count == 0) _entries.RemoveAt(index);
        return true;
    }

    public bool RemoveKey(string name)
    {
        var index = GetIndex(name);
        if (index < 0) return false;
        _entries.RemoveAt(index);
        return true;
    }

    public int CountFor(string name) => Get(name)?.Count ?? 0;

    private static int CompareStr(string left, string right) =>
        string.Compare(left, right, StringComparison.Ordinal);
}

/// <summary>
/// Shop header file operations. File records use a little-endian Int32 count followed by
/// codec-sized packed records; record offsets are byte offsets from the start of file.
/// </summary>
public sealed class UserShopFile : IDisposable, IUserShopLookup
{
    private readonly IUserShopBinaryCodec _codec;
    private readonly FileOffsetStore _store;
    private readonly List<LegacyUserShopRecord> _shops = new();
    private QuickNameList<LegacyUserShopRecord> _byMaster = new();
    private QuickNameList<LegacyUserShopRecord> _byShop = new();
    private bool _loaded;

    public UserShopFile(IUserShopBinaryCodec codec)
    {
        _codec = codec ?? throw new ArgumentNullException(nameof(codec));
        _store = new FileOffsetStore(codec.ShopRecordSize);
    }

    public int Count => _shops.Count;
    public int RecordCount => _store.RecordCount;
    public IReadOnlyList<LegacyUserShopRecord> Items => _shops;

    public void LoadShopList(string fileName)
    {
        _shops.Clear();
        _byMaster =ResetIndex(_byMaster);
        _byShop =ResetIndex(_byShop);
        _store.Open(fileName);
        foreach (var record in _store.ReadAll(_codec.ReadShop))
        {
            if (record.Deleted || string.IsNullOrEmpty(record.ShopName))
            {
                _store.MarkReusable(record.Offset);
                continue;
            }
            if (record.LastDate == default) record.LastDate = DateTime.Now;
            _shops.Add(record);
            _byMaster.AddRecord(record.MasterName, record);
            _byShop.AddRecord(record.ShopName, record);
        }
        _loaded = true;
    }

    public bool QueryCharName(string masterName) => GetShop(masterName) is not null;
    public bool QueryShopName(string shopName) => GetShopByName(shopName) is not null;

    public LegacyUserShopRecord? GetShop(string masterName)
    {
        var bucket = _byMaster.Get(masterName);
        return bucket?.FirstOrDefault(shop => !shop.Deleted);
    }

    public LegacyUserShopRecord? GetShopByName(string shopName)
    {
        var bucket = _byShop.Get(shopName);
        return bucket?.FirstOrDefault(shop => !shop.Deleted);
    }

    public bool Add(string shopName, string account, string masterName)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(shopName) || string.IsNullOrEmpty(masterName) ||
            _byMaster.GetIndex(masterName) >= 0 || _byShop.GetIndex(shopName) >= 0) return false;

        var shop = new LegacyUserShopRecord
        {
            Account = account,
            ShopName = shopName,
            MasterName = masterName,
            Business = true,
            CreateDate = DateTime.Now,
            LastDate = DateTime.Now,
            MaxShopItemCount = 10,
            MaxStorageItemCount = 10
        };
        shop.Offset = _store.AllocateOffset();
        _store.Write(shop.Offset, data => _codec.WriteShop(shop, data));
        _shops.Add(shop);
        _byMaster.AddRecord(masterName, shop);
        _byShop.AddRecord(shopName, shop);
        return true;
    }

    public bool DeleteShop(string shopName)
    {
        EnsureLoaded();
        var shop = GetShopByName(shopName);
        if (shop is null) return false;
        shop.Deleted = true;
        _store.MarkReusable(shop.Offset);
        _store.WriteDeletedFlag(shop.Offset, true);
        _byMaster.RemoveValue(shop.MasterName, shop);
        _byShop.RemoveValue(shop.ShopName, shop);
        _shops.Remove(shop);
        return true;
    }

    /// <returns>0 success; 1 empty old name; 2 empty new name; 3 existing new name; 4 old name missing.</returns>
    public int ResetUserShopName(string oldShopName, string newShopName)
    {
        EnsureLoaded();
        if (string.IsNullOrEmpty(oldShopName)) return 1;
        if (string.IsNullOrEmpty(newShopName)) return 2;
        var shop = GetShopByName(oldShopName);
        if (shop is null) return 4;
        // The Delphi method sets result 3 if the new name already exists, but does not
        // exit and can overwrite it with 0 after changing the old record. Preserve flow.
        _byShop.RemoveValue(oldShopName, shop);
        shop.ShopName = newShopName;
        _byShop.AddRecord(newShopName, shop);
        // The Delphi implementation writes only SizeOf(Boolean) bytes in this path.
        // Preserve that on-disk behavior; a host may choose to correct it in its codec layer.
        _store.WriteDeletedFlag(shop.Offset, shop.Deleted);
        return 0;
    }

    public bool Update(LegacyUserShopRecord shop) => Update(shop, int.MaxValue);

    public bool Update(LegacyUserShopRecord shop, int size)
    {
        EnsureLoaded();
        ArgumentNullException.ThrowIfNull(shop);
        shop.LastDate = DateTime.Now;
        var bytes = _codec.ShopRecordSize;
        _store.Write(shop.Offset, data => _codec.WriteShop(shop, data), Math.Clamp(size, 0, bytes));
        return true;
    }

    private void EnsureLoaded()
    {
        if (!_loaded) throw new InvalidOperationException("LoadShopList must be called before modifying the shop file.");
    }

    private static QuickNameList<LegacyUserShopRecord> ResetIndex(QuickNameList<LegacyUserShopRecord> _) => new();
    public void Dispose() => _store.Dispose();
}

/// <summary>Shop item file and the owner/name/sale/storage indexes from TUserShopItemFile.</summary>
public sealed class UserShopItemFile : IDisposable
{
    private readonly IUserShopBinaryCodec _codec;
    private readonly IUserShopLookup _shops;
    private readonly FileOffsetStore _store;
    private readonly List<LegacyUserShopItemRecord> _items = new();
    private readonly QuickNameList<LegacyUserShopItemRecord> _sell = new();
    private readonly QuickNameList<LegacyUserShopItemRecord> _sold = new();
    private readonly QuickNameList<LegacyUserShopItemRecord> _storage = new();
    private readonly QuickNameList<LegacyUserShopItemRecord> _byShop = new();
    private readonly QuickNameList<LegacyUserShopItemRecord> _byCharacter = new();
    private bool _loaded;

    public UserShopItemFile(IUserShopBinaryCodec codec, IUserShopLookup shops)
    {
        _codec = codec ?? throw new ArgumentNullException(nameof(codec));
        _shops = shops ?? throw new ArgumentNullException(nameof(shops));
        _store = new FileOffsetStore(codec.ShopItemRecordSize);
    }

    public int Count => _items.Count;
    public int RecordCount => _store.RecordCount;
    public IReadOnlyList<LegacyUserShopItemRecord> Items => _items;

    public void LoadShopItemList(string fileName)
    {
        ClearIndexes();
        _items.Clear();
        _store.Open(fileName);
        foreach (var item in _store.ReadAll(_codec.ReadShopItem))
        {
            if (item.Deleted)
            {
                _store.MarkReusable(item.Offset);
                continue;
            }
            item.Shop = _shops.GetShop(item.MasterName);
            if (!string.IsNullOrEmpty(item.BuyerName))
            {
                _sold.AddRecord(item.MasterName, item);
                continue;
            }
            _items.Add(item);
            if (item.AllowSell) _sell.AddRecord(item.MasterName, item);
            else _storage.AddRecord(item.MasterName, item);
            _byShop.AddRecord(item.ShopName, item);
            _byCharacter.AddRecord(item.MasterName, item);
        }
        SortItemsByDelphiKey();
        _loaded = true;
    }

    public bool Add(LegacyUserShopItemRecord item)
    {
        EnsureLoaded();
        ArgumentNullException.ThrowIfNull(item);
        var clone = Clone(item);
        clone.CreateDate = DateTime.Now;
        clone.Shop = _shops.GetShop(clone.MasterName);
        clone.Offset = _store.AllocateOffset();
        _store.Write(clone.Offset, data => _codec.WriteShopItem(clone, data));
        _items.Add(clone);
        _byCharacter.AddRecord(clone.MasterName, clone);
        _byShop.AddRecord(clone.ShopName, clone);
        if (clone.AllowSell) _sell.AddRecord(clone.MasterName, clone);
        else _storage.AddRecord(clone.MasterName, clone);
        SortItemsByDelphiKey();
        return true;
    }

    // TQuickList stores IntToStr(MakeIndex) as its key and SortString compares keys
    // with Delphi CompareText: ordinal, case-insensitive string ordering rather than
    // numeric ordering (for example, "10" precedes "2").
    private void SortItemsByDelphiKey() => _items.Sort((left, right) =>
        CompareDelphiItemKeys(
            left.UserItem.MakeIndex.ToString(CultureInfo.InvariantCulture),
            right.UserItem.MakeIndex.ToString(CultureInfo.InvariantCulture)));

    internal static int CompareDelphiItemKeys(string left, string right) =>
        StringComparer.OrdinalIgnoreCase.Compare(left, right);

    public bool AddSell(LegacyUserShopItemRecord item)
    {
        EnsureLoaded();
        ArgumentNullException.ThrowIfNull(item);
        var clone = Clone(item);
        clone.CreateDate = DateTime.Now;
        _store.Write(clone.Offset, data => _codec.WriteShopItem(clone, data));
        _sold.AddRecord(clone.MasterName, clone);
        return true;
    }

    public bool Update(LegacyUserShopItemRecord item) => Update(item, int.MaxValue);
    public bool Update(LegacyUserShopItemRecord item, int size)
    {
        EnsureLoaded();
        ArgumentNullException.ThrowIfNull(item);
        _store.Write(item.Offset, data => _codec.WriteShopItem(item, data), Math.Clamp(size, 0, _codec.ShopItemRecordSize));
        return true;
    }

    public int SellItemCount(string characterName) => _sell.CountFor(characterName);
    public int SellIedtemCount(string characterName) => _sold.CountFor(characterName);
    public int StorageItemCount(string characterName) => _storage.CountFor(characterName);

    public bool ShopToStorage(string characterName, int makeIndex) => MoveBetween(_sell, _storage, characterName, makeIndex, false);
    public bool StorageToShop(string characterName, int makeIndex) => MoveBetween(_storage, _sell, characterName, makeIndex, true);
    public bool DeleteShop(string characterName, int makeIndex, out ShopUserItem? returned) => DeleteFrom(_sell, characterName, makeIndex, out returned);
    public bool DeleteStorage(string characterName, int makeIndex, out ShopUserItem? returned) => DeleteFrom(_storage, characterName, makeIndex, out returned);

    private bool MoveBetween(QuickNameList<LegacyUserShopItemRecord> source, QuickNameList<LegacyUserShopItemRecord> target,
        string characterName, int makeIndex, bool allowSell)
    {
        EnsureLoaded();
        var bucket = source.Get(characterName);
        var item = bucket?.FirstOrDefault(entry => entry.UserItem.MakeIndex == makeIndex);
        if (item is null) return false;
        item.AllowSell = allowSell;
        _store.Write(item.Offset, data => _codec.WriteShopItem(item, data));
        source.RemoveValue(characterName, item);
        target.AddRecord(characterName, item);
        return true;
    }

    private bool DeleteFrom(QuickNameList<LegacyUserShopItemRecord> source, string characterName, int makeIndex, out ShopUserItem? returned)
    {
        EnsureLoaded();
        returned = null;
        var bucket = source.Get(characterName);
        var item = bucket?.FirstOrDefault(entry => entry.UserItem.MakeIndex == makeIndex);
        if (item is null) return false;
        item.Deleted = true;
        _store.MarkReusable(item.Offset);
        _store.WriteDeletedFlag(item.Offset, true);
        returned = item.UserItem.Clone();
        source.RemoveValue(characterName, item);
        return true;
    }

    private void EnsureLoaded()
    {
        if (!_loaded) throw new InvalidOperationException("LoadShopItemList must be called before modifying the item file.");
    }

    private void ClearIndexes()
    {
        // These lists intentionally have no shared ownership with records.
        _sell.Clear();
        _sold.Clear();
        _storage.Clear();
        _byShop.Clear();
        _byCharacter.Clear();
    }

    private static LegacyUserShopItemRecord Clone(LegacyUserShopItemRecord item) => new()
    {
        Deleted = item.Deleted,
        AllowSell = item.AllowSell,
        MoneyCollected = item.MoneyCollected,
        ItemType = item.ItemType,
        MoneyType = item.MoneyType,
        Price = item.Price,
        CreateDate = item.CreateDate,
        UserItem = item.UserItem.Clone(),
        Account = item.Account,
        ShopName = item.ShopName,
        MasterName = item.MasterName,
        BuyerName = item.BuyerName,
        Offset = item.Offset,
        Shop = item.Shop
    };

    public void Dispose() => _store.Dispose();
}

/// <summary>Append/reuse/partial-write semantics shared by both legacy flat files.</summary>
internal sealed class FileOffsetStore : IDisposable
{
    private readonly int _recordSize;
    private readonly List<long> _reusableOffsets = new();
    private FileStream? _stream;
    public int RecordCount { get; private set; }

    public FileOffsetStore(int recordSize)
    {
        if (recordSize <= 0) throw new ArgumentOutOfRangeException(nameof(recordSize));
        _recordSize = recordSize;
    }

    public void Open(string fileName)
    {
        _stream?.Dispose();
        _reusableOffsets.Clear();
        _stream = new FileStream(fileName, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
        if (_stream.Length == 0)
        {
            RecordCount = 0;
            WriteHeader();
            return;
        }
        if (_stream.Length < sizeof(int)) throw new InvalidDataException("Shop database header is truncated.");
        Span<byte> header = stackalloc byte[sizeof(int)];
        ReadExactlyAt(0, header);
        RecordCount = BinaryPrimitives.ReadInt32LittleEndian(header);
        var completeRecords = (int)Math.Min(int.MaxValue, (_stream.Length - sizeof(int)) / _recordSize);
        if (RecordCount < 0 || RecordCount > completeRecords)
            throw new InvalidDataException($"Shop database declares {RecordCount} records but contains only {completeRecords} complete records.");
    }

    public IEnumerable<T> ReadAll<T>(ShopRecordReader<T> readRecord)
    {
        EnsureOpen();
        var data = new byte[_recordSize];
        for (var index = 0; index < RecordCount; index++)
        {
            var offset = sizeof(int) + (long)index * _recordSize;
            ReadExactlyAt(offset, data);
            var record = readRecord(data);
            SetOffset(record!, offset);
            yield return record;
        }
    }

    public long AllocateOffset()
    {
        EnsureOpen();
        if (_reusableOffsets.Count > 0)
        {
            var offset = _reusableOffsets[0];
            _reusableOffsets.RemoveAt(0);
            return offset;
        }
        var position = _stream!.Length;
        RecordCount++;
        WriteHeader();
        return position;
    }

    public void MarkReusable(long offset)
    {
        if (!_reusableOffsets.Contains(offset)) _reusableOffsets.Add(offset);
    }

    public void Write(long offset, ShopRecordWriter serialize, int? length = null)
    {
        EnsureOpen();
        var data = new byte[_recordSize];
        serialize(data);
        var count = length ?? _recordSize;
        _stream!.Position = offset;
        _stream.Write(data, 0, count);
        _stream.Flush();
    }

    public void WriteDeletedFlag(long offset, bool deleted)
    {
        EnsureOpen();
        _stream!.Position = offset;
        _stream.WriteByte(deleted ? (byte)1 : (byte)0);
        _stream.Flush();
    }

    private void WriteHeader()
    {
        EnsureOpen();
        Span<byte> header = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(header, RecordCount);
        _stream!.Position = 0;
        _stream.Write(header);
        _stream.Flush();
    }

    private void ReadExactlyAt(long offset, Span<byte> destination)
    {
        EnsureOpen();
        _stream!.Position = offset;
        var read = 0;
        while (read < destination.Length)
        {
            var current = _stream.Read(destination[read..]);
            if (current == 0) throw new EndOfStreamException("Shop database record is truncated.");
            read += current;
        }
    }

    private static void SetOffset<T>(T record, long offset)
    {
        if (record is LegacyUserShopRecord shop) shop.Offset = offset;
        else if (record is LegacyUserShopItemRecord item) item.Offset = offset;
        else throw new InvalidOperationException("Unsupported shop record type.");
    }

    private void EnsureOpen()
    {
        if (_stream is null) throw new InvalidOperationException("The shop database file is not open.");
    }

    public void Dispose()
    {
        _stream?.Dispose();
        _stream = null;
    }
}
