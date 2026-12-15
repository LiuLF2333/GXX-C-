namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of Common/HashTable.pas. Bucket nodes are owned by this table;
/// Data values are opaque, caller-owned references and are never disposed.
/// </summary>
public class THashTable : IDisposable
{
    private readonly int _size;
    private readonly List<THashTableItem>?[] _buckets;
    private int _recordCount;

    public THashTable(int size = 256)
    {
        if (size < 0) throw new ArgumentOutOfRangeException(nameof(size));
        _size = size;
        _buckets = new List<THashTableItem>?[size];
    }

    /// <summary>The Delphi Count property reports bucket capacity, not records.</summary>
    public int Count => _buckets.Length;
    public int RecordCount => _recordCount;

    public virtual uint HashOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        // Delphi 10.3 string is UTF-16. The source passes Pointer(Name) and
        // Length(Name) to CRC16, so it hashes the first Length(Name) bytes of
        // the UTF-16 buffer rather than all bytes or an ANSI re-encoding.
        byte[] bytes = GetLegacyStringBytes(name);
        return Crc16(bytes, name.Length);
    }

    /// <summary>Port of the unit-level HashIndex helper.</summary>
    public static int HashIndex(int value)
    {
        string text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return (int)(Crc16(GetLegacyStringBytes(text), text.Length) % 2000);
    }

    public int IndexOf(string name) => GetBucketIndex(name);

    public string this[string name]
    {
        get => GetValue(name);
        set => SetValue(name, value);
    }

    public string GetValue(string name) => Find(name)?.Value ?? string.Empty;

    /// <summary>
    /// Mirrors Delphi Values[] write: always pushes a new head node, even if
    /// the key already exists. Existing Data/Int are not carried forward.
    /// </summary>
    public void SetValue(string name, string value)
    {
        AddNode(new THashTableItem(name, value, null, -1), name);
    }

    public int GetInteger(string name) => Find(name)?.Int ?? -1;

    /// <summary>Does nothing when the key does not exist.</summary>
    public void SetInteger(string name, int value)
    {
        THashTableItem? item = Find(name);
        if (item is not null) item.Int = value;
    }

    public object? GetData(string name) => Find(name)?.Data;

    /// <summary>
    /// Mirrors Delphi Datas[] write: pushes a new node with empty Value and
    /// Int=-1, even when another node with the same key already exists.
    /// </summary>
    public void SetData(string name, object? value)
    {
        AddNode(new THashTableItem(name, string.Empty, value, -1), name);
    }

    /// <summary>Bucket-head Data access; no ownership transfer occurs.</summary>
    public object? GetItem(int index) => GetHead(index)?.Data;

    public void SetItem(int index, object? value)
    {
        THashTableItem? item = GetHead(index);
        if (item is not null) item.Data = value;
    }

    /// <summary>Bucket-head Value access.</summary>
    public string GetString(int index) => GetHead(index)?.Value ?? string.Empty;

    public void SetString(int index, string value)
    {
        THashTableItem? item = GetHead(index);
        if (item is not null) item.Value = value;
    }

    /// <summary>
    /// Always inserts at the head and allows duplicate keys. The Boolean
    /// result is undefined in the Pascal source; this port returns true for a
    /// successfully inserted record.
    /// </summary>
    public bool Add(string name, string value, object? data, int intValue = -1)
    {
        AddNode(new THashTableItem(name, value, data, intValue), name);
        return true;
    }

    /// <summary>Changes only the newest matching duplicate.</summary>
    public bool Modify(string name, string value)
    {
        THashTableItem? item = Find(name);
        if (item is null) return false;
        item.Value = value;
        return true;
    }

    /// <summary>Removes and frees only the newest matching key node.</summary>
    public void Remove(string name)
    {
        int bucketIndex = GetBucketIndex(name);
        List<THashTableItem>? bucket = _buckets[bucketIndex];
        if (bucket is null) return;
        int itemIndex = bucket.FindIndex(item => string.Equals(item.Key, name, StringComparison.Ordinal));
        if (itemIndex < 0) return;
        bucket.RemoveAt(itemIndex);
        _recordCount--;
        if (bucket.Count == 0) _buckets[bucketIndex] = null;
    }

    /// <summary>Deletes only the head node of the specified bucket.</summary>
    public void Delete(int index)
    {
        List<THashTableItem>? bucket = _buckets[index];
        if (bucket is null || bucket.Count == 0) return;
        bucket.RemoveAt(0);
        _recordCount--;
        if (bucket.Count == 0) _buckets[index] = null;
    }

    public void Clear()
    {
        Array.Clear(_buckets);
        _recordCount = 0;
    }

    /// <summary>Snapshot of a bucket chain in Delphi traversal order (head first).</summary>
    public IReadOnlyList<THashTableItem> GetBucketItems(int index) =>
        _buckets[index] is { } bucket ? bucket.ToArray() : Array.Empty<THashTableItem>();

    public void Dispose() => Clear();

    protected THashTableItem? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        List<THashTableItem>? bucket = _buckets[GetBucketIndex(name)];
        return bucket?.FirstOrDefault(item => string.Equals(item.Key, name, StringComparison.Ordinal));
    }

    private void AddNode(THashTableItem item, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(item.Value);
        int index = GetBucketIndex(name);
        (_buckets[index] ??= new List<THashTableItem>()).Insert(0, item);
        _recordCount++;
    }

    private int GetBucketIndex(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        // Delphi evaluates HashOf before taking the bucket modulus. Preserve
        // that order even for a zero-sized table, since subclasses may
        // override HashOf with observable behavior before the divide-by-zero.
        uint hash = HashOf(name);
        return (int)(hash % (uint)_size);
    }

    private THashTableItem? GetHead(int index)
    {
        List<THashTableItem>? bucket = _buckets[index];
        return bucket is { Count: > 0 } ? bucket[0] : null;
    }

    private static byte[] GetLegacyStringBytes(string value)
    {
        // Delphi's pointer-to-UnicodeString plus Length(string) byte count
        // exposes precisely this prefix of the UTF-16LE backing bytes.
        byte[] bytes = new byte[value.Length];
        for (int i = 0; i < bytes.Length; i++)
        {
            char codeUnit = value[i / 2];
            bytes[i] = (byte)((i & 1) == 0 ? codeUnit : codeUnit >> 8);
        }
        return bytes;
    }

    private static ushort Crc16(ReadOnlySpan<byte> bytes, int count)
    {
        ushort crc = 0xFFFF;
        if (count < 32)
        {
            for (int i = 0; i < count; i++)
                crc = Crc16Byte(crc, bytes[i]);
        }
        else
        {
            int step = count / 32 + 1;
            for (int i = 0, decCount = count - 1; i < decCount; i += step)
                crc = Crc16Byte(crc, bytes[i]);
        }

        // Source's OldCRC parameter defaults to zero and is fed as two bytes
        // after the data. Keep the general rule explicit for byte compatibility.
        ushort oldCrc = 0;
        for (int i = 0; i < 2; i++)
        {
            crc = (ushort)(Crc16Table[crc >> 8] ^ (ushort)(crc << 8) ^ (oldCrc >> 8));
            oldCrc = (ushort)(oldCrc << 8);
        }
        return crc;
    }

    private static ushort Crc16Byte(ushort crc, byte value) =>
        (ushort)(Crc16Table[crc >> 8] ^ (ushort)(crc << 8) ^ value);

    private static readonly ushort[] Crc16Table =
    [
        0x0000,0x1021,0x2042,0x3063,0x4084,0x50A5,0x60C6,0x70E7,0x8108,0x9129,0xA14A,0xB16B,0xC18C,0xD1AD,0xE1CE,0xF1EF,
        0x1231,0x0210,0x3273,0x2252,0x52B5,0x4294,0x72F7,0x62D6,0x9339,0x8318,0xB37B,0xA35A,0xD3BD,0xC39C,0xF3FF,0xE3DE,
        0x2462,0x3443,0x0420,0x1401,0x64E6,0x74C7,0x44A4,0x5485,0xA56A,0xB54B,0x8528,0x9509,0xE5EE,0xF5CF,0xC5AC,0xD58D,
        0x3653,0x2672,0x1611,0x0630,0x76D7,0x66F6,0x5695,0x46B4,0xB75B,0xA77A,0x9719,0x8738,0xF7DF,0xE7FE,0xD79D,0xC7BC,
        0x48C4,0x58E5,0x6886,0x78A7,0x0840,0x1861,0x2802,0x3823,0xC9CC,0xD9ED,0xE98E,0xF9AF,0x8948,0x9969,0xA90A,0xB92B,
        0x5AF5,0x4AD4,0x7AB7,0x6A96,0x1A71,0x0A50,0x3A33,0x2A12,0xDBFD,0xCBDC,0xFBBF,0xEB9E,0x9B79,0x8B58,0xBB3B,0xAB1A,
        0x6CA6,0x7C87,0x4CE4,0x5CC5,0x2C22,0x3C03,0x0C60,0x1C41,0xEDAE,0xFD8F,0xCDEC,0xDDCD,0xAD2A,0xBD0B,0x8D68,0x9D49,
        0x7E97,0x6EB6,0x5ED5,0x4EF4,0x3E13,0x2E32,0x1E51,0x0E70,0xFF9F,0xEFBE,0xDFDD,0xCFFC,0xBF1B,0xAF3A,0x9F59,0x8F78,
        0x9188,0x81A9,0xB1CA,0xA1EB,0xD10C,0xC12D,0xF14E,0xE16F,0x1080,0x00A1,0x30C2,0x20E3,0x5004,0x4025,0x7046,0x6067,
        0x83B9,0x9398,0xA3FB,0xB3DA,0xC33D,0xD31C,0xE37F,0xF35E,0x02B1,0x1290,0x22F3,0x32D2,0x4235,0x5214,0x6277,0x7256,
        0xB5EA,0xA5CB,0x95A8,0x8589,0xF56E,0xE54F,0xD52C,0xC50D,0x34E2,0x24C3,0x14A0,0x0481,0x7466,0x6447,0x5424,0x4405,
        0xA7DB,0xB7FA,0x8799,0x97B8,0xE75F,0xF77E,0xC71D,0xD73C,0x26D3,0x36F2,0x0691,0x16B0,0x6657,0x7676,0x4615,0x5634,
        0xD94C,0xC96D,0xF90E,0xE92F,0x99C8,0x89E9,0xB98A,0xA9AB,0x5844,0x4865,0x7806,0x6827,0x18C0,0x08E1,0x3882,0x28A3,
        0xCB7D,0xDB5C,0xEB3F,0xFB1E,0x8BF9,0x9BD8,0xABBB,0xBB9A,0x4A75,0x5A54,0x6A37,0x7A16,0x0AF1,0x1AD0,0x2AB3,0x3A92,
        0xFD2E,0xED0F,0xDD6C,0xCD4D,0xBDAA,0xAD8B,0x9DE8,0x8DC9,0x7C26,0x6C07,0x5C64,0x4C45,0x3CA2,0x2C83,0x1CE0,0x0CC1,
        0xEF1F,0xFF3E,0xCF5D,0xDF7C,0xAF9B,0xBFBA,0x8FD9,0x9FF8,0x6E17,0x7E36,0x4E55,0x5E74,0x2E93,0x3EB2,0x0ED1,0x1EF0
    ];
}

/// <summary>One hash-chain node. The Data reference is opaque and caller-owned.</summary>
public sealed class THashTableItem
{
    internal THashTableItem(string key, string value, object? data, int intValue)
    {
        Key = key;
        Value = value;
        Data = data;
        Int = intValue;
    }

    public string Key { get; }
    public string Value { get; internal set; }
    public object? Data { get; internal set; }
    public int Int { get; internal set; }
}
