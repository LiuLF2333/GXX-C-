using System.Buffers.Binary;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Values from Grobal2.TGameGoldDealState.</summary>
public enum GameGoldDealState : byte { None, Normal, Cancel, Expired, Succeed }

/// <summary>Managed view of the packed Grobal2.TGameGoldDeal record.</summary>
public sealed record GameGoldDeal
{
    public GameGoldDealState DealState { get; set; }
    public string SellCharacterName { get; set; } = string.Empty;
    public string BuyCharacterName { get; set; } = string.Empty;
    public int GameGold { get; set; }
    public int GameDiamond { get; set; }
    public DateTime SellDateTime { get; set; } = DateTime.FromOADate(0);
    public byte ItemCount { get; set; }

    public GameGoldDeal Copy() => this with { };
}

/// <summary>
/// The nine TUserItem values are intentionally kept as their exact wire/file bytes.
/// Grobal2's packed TUserItem contains several nested compiler-dependent records and
/// ShortStrings, so the application supplies its established item serializer.
/// </summary>
public sealed record DealItemsPayload(byte[] Bytes)
{
    public DealItemsPayload Copy() => new((byte[])Bytes.Clone());
}

public sealed record GameGoldDealSnapshot(GameGoldDeal Deal, DealItemsPayload Items);

/// <summary>
/// Encodes the fixed TGameGoldDealData file record. The deal header is source-defined
/// (packed, 48 bytes, byte-sized enum); only the embedded array of nine Grobal2.TUserItem
/// records is delegated. This class persists to the legacy file format, not SQL tables.
/// </summary>
public interface IGameGoldDealCodec
{
    int ItemRecordSize { get; }
    Encoding LegacyEncoding { get; }
    GameGoldDeal DecodeDeal(ReadOnlySpan<byte> bytes);
    void EncodeDeal(GameGoldDeal deal, Span<byte> destination);
    DealItemsPayload DecodeItems(ReadOnlySpan<byte> bytes);
    void EncodeItems(DealItemsPayload items, Span<byte> destination);
}

/// <summary>Default codec for the packed 48-byte deal header and an injected TUserItem codec.</summary>
public sealed class PackedGameGoldDealCodec : IGameGoldDealCodec
{
    public const int DealRecordSize = 48;
    public const int CharacterShortStringCapacity = 14;

    public PackedGameGoldDealCodec(int itemRecordSize, Encoding legacyEncoding)
    {
        if (itemRecordSize <= 0) throw new ArgumentOutOfRangeException(nameof(itemRecordSize));
        ItemRecordSize = itemRecordSize;
        LegacyEncoding = legacyEncoding ?? throw new ArgumentNullException(nameof(legacyEncoding));
    }

    public int ItemRecordSize { get; }
    public Encoding LegacyEncoding { get; }
    public int ItemsPayloadSize => checked(ItemRecordSize * 9);
    public int DataRecordSize => checked(DealRecordSize * 2 + ItemsPayloadSize);

    public GameGoldDeal DecodeDeal(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < DealRecordSize) throw new ArgumentException("TGameGoldDeal source is truncated.", nameof(bytes));
        return new GameGoldDeal
        {
            DealState = (GameGoldDealState)bytes[0],
            SellCharacterName = ReadShortString(bytes.Slice(1, 15)),
            BuyCharacterName = ReadShortString(bytes.Slice(16, 15)),
            GameGold = BinaryPrimitives.ReadInt32LittleEndian(bytes[31..]),
            GameDiamond = BinaryPrimitives.ReadInt32LittleEndian(bytes[35..]),
            SellDateTime = DateTime.FromOADate(BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(bytes[39..]))),
            ItemCount = bytes[47]
        };
    }

    public void EncodeDeal(GameGoldDeal deal, Span<byte> destination)
    {
        ArgumentNullException.ThrowIfNull(deal);
        if (destination.Length < DealRecordSize) throw new ArgumentException("TGameGoldDeal destination is too small.", nameof(destination));
        destination = destination[..DealRecordSize];
        destination.Clear();
        destination[0] = (byte)deal.DealState;
        WriteShortString(deal.SellCharacterName, destination.Slice(1, 15));
        WriteShortString(deal.BuyCharacterName, destination.Slice(16, 15));
        BinaryPrimitives.WriteInt32LittleEndian(destination[31..], deal.GameGold);
        BinaryPrimitives.WriteInt32LittleEndian(destination[35..], deal.GameDiamond);
        BinaryPrimitives.WriteInt64LittleEndian(destination[39..], BitConverter.DoubleToInt64Bits(deal.SellDateTime.ToOADate()));
        destination[47] = deal.ItemCount;
    }

    public DealItemsPayload DecodeItems(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < ItemsPayloadSize) throw new ArgumentException("TDealItems source is truncated.", nameof(bytes));
        return new DealItemsPayload(bytes[..ItemsPayloadSize].ToArray());
    }

    public void EncodeItems(DealItemsPayload items, Span<byte> destination)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (destination.Length < ItemsPayloadSize) throw new ArgumentException("TDealItems destination is too small.", nameof(destination));
        if (items.Bytes.Length != ItemsPayloadSize)
            throw new InvalidDataException($"Expected {ItemsPayloadSize} item bytes, got {items.Bytes.Length}.");
        items.Bytes.AsSpan().CopyTo(destination);
    }

    private string ReadShortString(ReadOnlySpan<byte> bytes)
    {
        int count = Math.Min((int)bytes[0], CharacterShortStringCapacity);
        return LegacyEncoding.GetString(bytes.Slice(1, count));
    }

    private void WriteShortString(string? value, Span<byte> bytes)
    {
        bytes.Clear();
        byte[] encoded = LegacyEncoding.GetBytes(value ?? string.Empty);
        int count = Math.Min(encoded.Length, CharacterShortStringCapacity);
        bytes[0] = (byte)count;
        encoded.AsSpan(0, count).CopyTo(bytes[1..]);
    }
}

/// <summary>
/// Faithful port of GameGoldDealDB.pas. The source is a fixed-record TFileStream database
/// (4-byte item count followed by TGameGoldDealData records), protected by a critical section.
/// The injected item codec resolves only the nested TUserItem byte representation.
/// </summary>
public sealed class GameGoldDealDB : IDisposable
{
    private sealed class DealInfo
    {
        public long Offset;
        public GameGoldDeal Current = new();
        public GameGoldDeal Last = new();
        public DealItemsPayload Items = new(Array.Empty<byte>());
    }

    private sealed class LastDealInfo
    {
        public long Offset;
        public GameGoldDeal Last = new();
    }

    private sealed class QuickNameList<T>
    {
        private readonly List<(string Name, T Value)> _entries = new();
        public int Count => _entries.Count;
        public IEnumerable<(string Name, T Value)> Entries => _entries;
        public void Clear() => _entries.Clear();
        public int GetIndex(string name)
        {
            int lo = 0, hi = _entries.Count - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = StringComparer.CurrentCultureIgnoreCase.Compare(name, _entries[mid].Name);
                if (cmp == 0) return mid;
                if (cmp < 0) hi = mid - 1; else lo = mid + 1;
            }
            return -1;
        }
        public bool AddRecord(string name, T value)
        {
            int lo = 0, hi = _entries.Count;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = StringComparer.CurrentCultureIgnoreCase.Compare(name, _entries[mid].Name);
                if (cmp == 0) return false;
                if (cmp < 0) hi = mid; else lo = mid + 1;
            }
            _entries.Insert(lo, (name, value));
            return true;
        }
        public T this[int index] => _entries[index].Value;
        public void Delete(int index) => _entries.RemoveAt(index);
    }

    private readonly object _gate = new();
    private readonly IGameGoldDealCodec _codec;
    private readonly QuickNameList<DealInfo> _sellList = new();
    private readonly QuickNameList<DealInfo> _buyList = new();
    private readonly QuickNameList<LastDealInfo> _lastSellList = new();
    private readonly QuickNameList<LastDealInfo> _lastBuyList = new();
    private readonly List<long> _deleteOffsets = new();
    private FileStream? _file;
    private string? _fileName;
    private int _header;
    private int _disposed;

    public GameGoldDealDB(IGameGoldDealCodec codec) => _codec = codec ?? throw new ArgumentNullException(nameof(codec));

    public int Header { get { lock (_gate) return _header; } }
    public void Lock() => Monitor.Enter(_gate);
    public void UnLock() => Monitor.Exit(_gate);

    public void LoadFromFile(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        lock (_gate)
        {
            ThrowIfDisposed();
            if (_file is not null) throw new InvalidOperationException("A deal file is already open; dispose this database before opening another.");
            _fileName = Path.GetFullPath(fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(_fileName)!);
            _file = new FileStream(_fileName, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
            Span<byte> header = stackalloc byte[4];
            _header = 0;
            _file.Position = 0;
            int headerBytesRead = _file.Read(header);
            if (headerBytesRead == 4) _header = BinaryPrimitives.ReadInt32LittleEndian(header);
            if (headerBytesRead != 4 || _header == 0)
            {
                _header = 0;
                _file.Position = 0;
                BinaryPrimitives.WriteInt32LittleEndian(header, 0);
                _file.Write(header);
                _file.SetLength(4);
                _file.Flush();
            }
            LoadQuickList();
        }
    }

    // Keep the spelling used by the Delphi public API for existing call-site ports.
    public void LoadFormFile(string fileName) => LoadFromFile(fileName);

    /// <summary>Return codes: 1 accepted, -1 existing active listing, -2 name collision, -3 expired.</summary>
    public int Sell(GameGoldDeal dealing, DealItemsPayload dealItems)
    {
        ArgumentNullException.ThrowIfNull(dealing);
        ValidateItems(dealItems);
        lock (_gate)
        {
            EnsureLoaded();
            int index = _sellList.GetIndex(dealing.SellCharacterName);
            if (index >= 0)
            {
                DealInfo info = _sellList[index];
                if (info.Current.DealState == GameGoldDealState.None)
                {
                    if (_buyList.GetIndex(dealing.BuyCharacterName) < 0 && _buyList.GetIndex(dealing.SellCharacterName) < 0)
                    {
                        info.Current = dealing.Copy();
                        info.Items = dealItems.Copy();
                        WriteCurrentAndItems(info);
                        _buyList.AddRecord(info.Current.BuyCharacterName, info);
                        return 1;
                    }
                    return -2;
                }
                return info.Current.DealState == GameGoldDealState.Expired ? -3 : -1;
            }

            if (_buyList.GetIndex(dealing.BuyCharacterName) >= 0 || _buyList.GetIndex(dealing.SellCharacterName) >= 0) return -2;
            var created = new DealInfo { Current = dealing.Copy(), Items = dealItems.Copy() };
            if (_deleteOffsets.Count > 0)
            {
                created.Offset = _deleteOffsets[0];
                _deleteOffsets.RemoveAt(0);
            }
            else
            {
                _header++;
                WriteHeader();
                created.Offset = _file!.Length;
            }
            created.Last = new GameGoldDeal();
            WriteFullRecord(created);
            _sellList.AddRecord(created.Current.SellCharacterName, created);
            _buyList.AddRecord(created.Current.BuyCharacterName, created);
            return 1;
        }
    }

    /// <summary>Return codes: 1 bought, -1 listing missing/not active, -2 expired, -3 buyer mismatch, -4 insufficient gold.</summary>
    public int Buy(int gameGold, GameGoldDeal requested, out GameGoldDeal? deal, out DealItemsPayload? dealItems)
    {
        ArgumentNullException.ThrowIfNull(requested);
        lock (_gate)
        {
            EnsureLoaded(); deal = null; dealItems = null;
            int index = _sellList.GetIndex(requested.SellCharacterName);
            if (index < 0) return -1;
            DealInfo info = _sellList[index];
            ExpireIfOld(info);
            if (info.Current.DealState == GameGoldDealState.Normal)
            {
                int buyerIndex = _buyList.GetIndex(requested.BuyCharacterName);
                if (buyerIndex >= 0 && ReferenceEquals(info, _buyList[buyerIndex]))
                {
                    if (gameGold < info.Current.GameGold) return -4;
                    _buyList.Delete(buyerIndex);
                    deal = info.Current.Copy(); dealItems = info.Items.Copy();
                    info.Current.DealState = GameGoldDealState.None;
                    WriteState(info.Offset, info.Current.DealState); // source first writes just DealState byte
                    info.Last = info.Current.Copy(); info.Last.DealState = GameGoldDealState.Succeed;
                    WriteLastDealFromCurrent(info.Offset, info.Last.DealState);
                    SetLatest(_lastSellList, info.Last.SellCharacterName, info.Offset, info.Last, replaceExisting: true);
                    SetLatest(_lastBuyList, info.Last.BuyCharacterName, info.Offset, info.Last, replaceExisting: true);
                    info.Current.DealState = GameGoldDealState.None;
                    return 1;
                }
                return -3;
            }
            return info.Current.DealState == GameGoldDealState.Expired ? -2 : -1;
        }
    }

    public bool QueryDeal(string characterName, out GameGoldDeal? deal, out DealItemsPayload? items)
    {
        lock (_gate)
        {
            EnsureLoaded(); deal = null; items = null;
            int index = _buyList.GetIndex(characterName);
            if (index < 0) return false;
            DealInfo info = _buyList[index];
            ExpireIfOld(info);
            if (info.Current.DealState is not (GameGoldDealState.Normal or GameGoldDealState.Expired)) return false;
            deal = info.Current.Copy(); items = info.Items.Copy(); return true;
        }
    }

    public bool QuerySell(string characterName, out GameGoldDeal? deal, out DealItemsPayload? items)
    {
        lock (_gate)
        {
            EnsureLoaded(); deal = null; items = null;
            int index = _sellList.GetIndex(characterName);
            if (index < 0) return false;
            DealInfo info = _sellList[index];
            ExpireIfOld(info);
            if (info.Current.DealState is not (GameGoldDealState.Normal or GameGoldDealState.Cancel or GameGoldDealState.Expired)) return false;
            deal = info.Current.Copy(); items = info.Items.Copy(); return true;
        }
    }

    public bool QueryDealLog(string characterName, out GameGoldDeal? deal)
    {
        lock (_gate)
        {
            EnsureLoaded(); deal = null;
            int index = _lastBuyList.GetIndex(characterName);
            if (index < 0) index = _lastSellList.GetIndex(characterName);
            if (index < 0) return false;
            QuickNameList<LastDealInfo> list = _lastBuyList.GetIndex(characterName) >= 0 ? _lastBuyList : _lastSellList;
            deal = list[index].Last.Copy(); return true;
        }
    }

    public bool BuyerCancel(string characterName)
    {
        lock (_gate)
        {
            EnsureLoaded();
            int index = _buyList.GetIndex(characterName);
            if (index < 0) return false;
            DealInfo info = _buyList[index];
            if (info.Current.DealState is not (GameGoldDealState.None or GameGoldDealState.Cancel or GameGoldDealState.Expired))
            {
                info.Current.DealState = GameGoldDealState.Cancel;
                WriteState(info.Offset, info.Current.DealState);
            }
            _buyList.Delete(index);
            return true;
        }
    }

    public bool SellerCancel(string characterName, int gameGold, out GameGoldDeal? deal, out DealItemsPayload? items)
    {
        lock (_gate)
        {
            EnsureLoaded(); deal = null; items = null;
            int index = _sellList.GetIndex(characterName);
            if (index < 0) return false;
            DealInfo info = _sellList[index];
            if (info.Current.DealState == GameGoldDealState.None) return false;
            if (info.Current.DealState == GameGoldDealState.Expired && gameGold <= 0) return false;
            deal = info.Current.Copy(); items = info.Items.Copy();
            string buyerName = info.Current.BuyCharacterName;
            info.Current.DealState = GameGoldDealState.None;
            WriteState(info.Offset, info.Current.DealState);
            int buyerIndex = _buyList.GetIndex(buyerName);
            if (buyerIndex >= 0) _buyList.Delete(buyerIndex);
            return true;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            UnloadQuickLists();
            _file?.Dispose(); _file = null;
        }
    }

    private void LoadQuickList()
    {
        UnloadQuickLists();
        FileStream file = _file!;
        int recordSize = DataRecordSize;
        file.Position = 0;
        Span<byte> header = stackalloc byte[4];
        if (file.Read(header) != 4) return;
        int count = BinaryPrimitives.ReadInt32LittleEndian(header);
        for (int i = 0; i < count; i++)
        {
            long offset = 4L + (long)i * recordSize;
            if (offset + recordSize > file.Length) break;
            byte[] bytes = new byte[recordSize]; file.Position = offset;
            int read = 0; while (read < bytes.Length) { int n = file.Read(bytes, read, bytes.Length - read); if (n == 0) break; read += n; }
            if (read != recordSize) break;
            GameGoldDeal current = _codec.DecodeDeal(bytes);
            GameGoldDeal last = _codec.DecodeDeal(bytes.AsSpan(PackedGameGoldDealCodec.DealRecordSize));
            DealItemsPayload items = _codec.DecodeItems(bytes.AsSpan(PackedGameGoldDealCodec.DealRecordSize * 2));
            if (current.DealState == GameGoldDealState.None && last.DealState == GameGoldDealState.None)
            {
                _deleteOffsets.Add(offset);
                continue;
            }
            if (current.DealState != GameGoldDealState.None && current.DealState != GameGoldDealState.Succeed &&
                !string.IsNullOrEmpty(current.BuyCharacterName) && !string.IsNullOrEmpty(current.SellCharacterName))
            {
                var info = new DealInfo { Offset = offset, Current = current, Last = last, Items = items };
                _sellList.AddRecord(current.SellCharacterName, info);
                if (current.DealState != GameGoldDealState.Cancel) _buyList.AddRecord(current.BuyCharacterName, info);
            }
            if (last.DealState == GameGoldDealState.Succeed && !string.IsNullOrEmpty(last.BuyCharacterName) && !string.IsNullOrEmpty(last.SellCharacterName))
            {
                var info = new DealInfo { Offset = offset, Current = current, Last = last, Items = items };
                SetLatest(_lastSellList, last.SellCharacterName, offset, last);
                SetLatest(_lastBuyList, last.BuyCharacterName, offset, last);
            }
        }
    }

    private void SetLatest(QuickNameList<LastDealInfo> list, string name, long offset, GameGoldDeal deal, bool replaceExisting = false)
    {
        int index = list.GetIndex(name);
        if (index < 0)
        {
            list.AddRecord(name, new LastDealInfo { Offset = offset, Last = deal.Copy() });
            return;
        }
        if (replaceExisting || list[index].Last.SellDateTime < deal.SellDateTime)
        {
            list[index].Offset = offset;
            list[index].Last = deal.Copy();
        }
    }

    private void ExpireIfOld(DealInfo info)
    {
        if (info.Current.DealState is GameGoldDealState.None or GameGoldDealState.Expired) return;
        // Delphi Round uses banker's rounding for the TDateTime delta.
        double days = DateTime.Now.ToOADate() - info.Current.SellDateTime.ToOADate();
        if (Math.Round(days, MidpointRounding.ToEven) > 3)
        {
            info.Current.DealState = GameGoldDealState.Expired;
            WriteState(info.Offset, info.Current.DealState);
        }
    }

    private void WriteHeader()
    {
        Span<byte> bytes = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(bytes, _header);
        _file!.Position = 0; _file.Write(bytes); _file.Flush();
    }
    private void WriteCurrentAndItems(DealInfo info)
    {
        byte[] deal = new byte[PackedGameGoldDealCodec.DealRecordSize]; _codec.EncodeDeal(info.Current, deal);
        byte[] items = new byte[_codec.ItemRecordSize * 9]; _codec.EncodeItems(info.Items, items);
        _file!.Position = info.Offset; _file.Write(deal); _file.Position += PackedGameGoldDealCodec.DealRecordSize; _file.Write(items); _file.Flush();
    }
    private void WriteFullRecord(DealInfo info)
    {
        byte[] record = new byte[DataRecordSize];
        _codec.EncodeDeal(info.Current, record);
        _codec.EncodeDeal(info.Last, record.AsSpan(PackedGameGoldDealCodec.DealRecordSize));
        _codec.EncodeItems(info.Items, record.AsSpan(PackedGameGoldDealCodec.DealRecordSize * 2));
        _file!.Position = info.Offset; _file.Write(record); _file.Flush();
    }
    private void WriteLastDealFromCurrent(long offset, GameGoldDealState state)
    {
        byte[] bytes = new byte[PackedGameGoldDealCodec.DealRecordSize];
        _file!.Position = offset;
        _file.ReadExactly(bytes);
        bytes[0] = (byte)state;
        _file.Position = offset + PackedGameGoldDealCodec.DealRecordSize;
        _file.Write(bytes); _file.Flush();
    }
    private void WriteState(long offset, GameGoldDealState state)
    {
        _file!.Position = offset; _file.WriteByte((byte)state); _file.Flush();
    }
    private void ValidateItems(DealItemsPayload items)
    {
        ArgumentNullException.ThrowIfNull(items);
        int required = checked(_codec.ItemRecordSize * 9);
        if (items.Bytes.Length != required) throw new ArgumentException($"Expected {required} item bytes.", nameof(items));
    }
    private int DataRecordSize => checked(PackedGameGoldDealCodec.DealRecordSize * 2 + _codec.ItemRecordSize * 9);
    private void UnloadQuickLists() { _sellList.Clear(); _buyList.Clear(); _lastSellList.Clear(); _lastBuyList.Clear(); _deleteOffsets.Clear(); }
    private void EnsureLoaded() { ThrowIfDisposed(); if (_file is null) throw new InvalidOperationException("LoadFromFile must be called first."); }
    private void ThrowIfDisposed() { if (Volatile.Read(ref _disposed) != 0) throw new ObjectDisposedException(nameof(GameGoldDealDB)); }
}
