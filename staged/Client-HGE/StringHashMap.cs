using System.Collections;
using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>A key/value item from the Delphi TStringHashMap bucket walk.</summary>
public readonly record struct TStringHashMapEntry(string Key, nint Value);

/// <summary>
/// Managed port of Client-HGE/StringHashMap.pas. It retains the source's power-of-two
/// capacity policy, chained buckets, case-sensitive key comparison, newest-at-head bucket
/// insertion, 75% growth threshold, and lookup2 HashLittle algorithm. Pointer payloads are
/// represented with <see cref="nint"/>; the host owns pointed-to object lifetimes.
/// </summary>
public class TStringHashMap : IEnumerable<TStringHashMapEntry>
{
    public const int EMPTY_HASH = -1;
    private const uint PositiveMask = 0x7fff_ffff;
    private const uint GoldenRatio = 0x9e37_79b9;
    private readonly Encoding _legacyEncoding;
    private Bucket?[] _buckets;
    private int _count;
    private int _growThreshold;

    private sealed class Bucket(string key, nint value, uint hashCode, Bucket? next)
    {
        public string Key = key;
        public nint Value = value;
        public uint HashCode = hashCode;
        public Bucket? Next = next;
    }

    /// <summary>
    /// Creates a map with the legacy capacity rule. The Delphi client is Unicode, but its
    /// PAnsiChar hash overload passes Length(string); LegacyEncoding makes that boundary
    /// explicit and defaults to the Windows active code page on Windows, Latin-1 elsewhere.
    /// </summary>
    public TStringHashMap(int size = 256, Encoding? legacyEncoding = null)
    {
        _legacyEncoding = legacyEncoding ?? GetDefaultLegacyEncoding();
        int capacity = CalcCapacity(size);
        _buckets = new Bucket?[capacity];
        _growThreshold = (capacity >> 1) + (capacity >> 2);
    }

    public int Count => _count;
    public int BucketCount => _buckets.Length;
    public nint this[string key]
    {
        get => TryGetValue(key, out nint value) ? value : nint.Zero;
        set => AddOrSet(key, value);
    }

    public static int CalcCapacity(int requestedCapacity)
    {
        if (requestedCapacity < 0)
            throw new ArgumentOutOfRangeException(nameof(requestedCapacity));
        if (requestedCapacity == 0)
            return 4;

        int capacity = 4;
        while ((capacity >> 1) + (capacity >> 2) <= requestedCapacity)
        {
            if (capacity > (1 << 29))
                throw new ArgumentOutOfRangeException(nameof(requestedCapacity));
            capacity <<= 1;
        }
        return capacity;
    }

    public virtual uint HashOf(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        // The Pascal overload hashes PAnsiChar(Key) for Length(Key) bytes. In the active
        // Delphi Unicode build this is a code-page conversion, then a UTF-16 length slice.
        byte[] encoded = _legacyEncoding.GetBytes(key);
        int byteLength = Math.Min(key.Length, encoded.Length);
        int hash = HashLittle(encoded.AsSpan(0, byteLength), 0);
        uint positive = (uint)hash & PositiveMask;
        return (positive + 1) & PositiveMask;
    }

    public virtual uint HashOf(ReadOnlySpan<byte> data)
    {
        int hash = HashLittle(data, 0);
        uint positive = (uint)hash & PositiveMask;
        return (positive + 1) & PositiveMask;
    }

    public virtual uint HashOf(nint data, int length)
    {
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        if (length > 0 && data == nint.Zero) throw new ArgumentNullException(nameof(data));
        unsafe
        {
            return HashOf(new ReadOnlySpan<byte>((void*)data, length));
        }
    }

    /// <summary>Preserves the source's multiplicative hash overload for integer keys.</summary>
    public virtual uint HashOf(int key)
    {
        double product = (double)unchecked((uint)key) * 0.6180339887d;
        double fraction = product - Math.Floor(product);
        return unchecked((uint)Math.Truncate(_buckets.Length * fraction));
    }

    public bool IsContainKey(string key) => FindSlot(key).Bucket is not null;

    public bool TryGetValue(string key, out nint value)
    {
        Bucket? bucket = FindSlot(key).Bucket;
        if (bucket is null)
        {
            value = nint.Zero;
            return false;
        }
        value = bucket.Value;
        return true;
    }

    public bool TryAdd(string key, nint value)
    {
        ArgumentNullException.ThrowIfNull(key);
        uint hash = HashOf(key);
        int index = BucketIndex(hash, _buckets.Length);
        for (Bucket? current = _buckets[index]; current is not null; current = current.Next)
        {
            if (current.Key == key) return false;
        }

        _buckets[index] = new Bucket(key, value, hash, _buckets[index]);
        _count++;
        if (_count >= _growThreshold) Grow();
        return true;
    }

    public void AddOrSet(string key, nint value)
    {
        ArgumentNullException.ThrowIfNull(key);
        uint hash = HashOf(key);
        int index = BucketIndex(hash, _buckets.Length);
        for (Bucket? current = _buckets[index]; current is not null; current = current.Next)
        {
            if (current.Key == key)
            {
                current.Value = value;
                return;
            }
        }

        _buckets[index] = new Bucket(key, value, hash, _buckets[index]);
        _count++;
        if (_count >= _growThreshold) Grow();
    }

    public bool Modify(string key, nint value)
    {
        Bucket? bucket = FindSlot(key).Bucket;
        if (bucket is null) return false;
        bucket.Value = value;
        return true;
    }

    public bool Remove(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        int index = BucketIndex(HashOf(key), _buckets.Length);
        Bucket? previous = null;
        for (Bucket? current = _buckets[index]; current is not null; current = current.Next)
        {
            if (current.Key != key)
            {
                previous = current;
                continue;
            }

            if (previous is null) _buckets[index] = current.Next;
            else previous.Next = current.Next;
            _count--;
            return true;
        }
        return false;
    }

    public void Clear()
    {
        Array.Clear(_buckets);
        _count = 0;
    }

    public IEnumerator<TStringHashMapEntry> GetEnumerator()
    {
        for (int i = 0; i < _buckets.Length; i++)
        {
            for (Bucket? bucket = _buckets[i]; bucket is not null; bucket = bucket.Next)
                yield return new TStringHashMapEntry(bucket.Key, bucket.Value);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private (int Index, Bucket? Bucket) FindSlot(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        int index = BucketIndex(HashOf(key), _buckets.Length);
        for (Bucket? current = _buckets[index]; current is not null; current = current.Next)
            if (current.Key == key) return (index, current);
        return (index, null);
    }

    private void Grow()
    {
        int newCapacity = _buckets.Length == 0 ? 4 : checked(_buckets.Length * 2);
        Rehash(newCapacity);
    }

    private void Rehash(int capacity)
    {
        if (capacity <= 0 || capacity == _buckets.Length) return;
        Bucket?[] oldBuckets = _buckets;
        _buckets = new Bucket?[capacity];
        foreach (Bucket? head in oldBuckets)
        {
            for (Bucket? current = head; current is not null;)
            {
                Bucket? next = current.Next;
                int newIndex = BucketIndex(current.HashCode, capacity);
                current.Next = _buckets[newIndex];
                _buckets[newIndex] = current;
                current = next;
            }
        }
        _growThreshold = (capacity >> 1) + (capacity >> 2);
    }

    private static int BucketIndex(uint hash, int capacity) => (int)(hash % (uint)capacity);

    private static Encoding GetDefaultLegacyEncoding()
    {
        if (OperatingSystem.IsWindows())
        {
            try { return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage); }
            catch (ArgumentException) { }
        }
        return Encoding.Latin1;
    }

    private static int HashLittle(ReadOnlySpan<byte> data, int initValue)
    {
        uint a = unchecked(0xdeadbeefU + (uint)data.Length + (uint)initValue);
        uint b = a;
        uint c = a;
        int offset = 0;
        int remaining = data.Length;

        while (remaining > 12)
        {
            a = unchecked(a + ReadUInt32(data, offset));
            b = unchecked(b + ReadUInt32(data, offset + 4));
            c = unchecked(c + ReadUInt32(data, offset + 8));
            Mix(ref a, ref b, ref c);
            offset += 12;
            remaining -= 12;
        }

        if (remaining == 0) return unchecked((int)c);

        // lookup2's switch is intentionally fall-through, adding the final 1..12 bytes
        // to a, b, c as little-endian words before its seven-round avalanche.
        for (int i = 0; i < remaining; i++)
        {
            uint value = (uint)data[offset + i];
            int group = i / 4;
            int shift = (i & 3) * 8;
            if (group == 0) a = unchecked(a + (value << shift));
            else if (group == 1) b = unchecked(b + (value << shift));
            else c = unchecked(c + (value << shift));
        }
        Final(ref a, ref b, ref c);
        return unchecked((int)c);
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset) =>
        (uint)data[offset] |
        ((uint)data[offset + 1] << 8) |
        ((uint)data[offset + 2] << 16) |
        ((uint)data[offset + 3] << 24);

    private static uint Rot(uint value, int count) => (value << count) | (value >> (32 - count));

    private static void Mix(ref uint a, ref uint b, ref uint c)
    {
        a = unchecked(a - c); a ^= Rot(c, 4); c = unchecked(c + b);
        b = unchecked(b - a); b ^= Rot(a, 6); a = unchecked(a + c);
        c = unchecked(c - b); c ^= Rot(b, 8); b = unchecked(b + a);
        a = unchecked(a - c); a ^= Rot(c, 16); c = unchecked(c + b);
        b = unchecked(b - a); b ^= Rot(a, 19); a = unchecked(a + c);
        c = unchecked(c - b); c ^= Rot(b, 4); b = unchecked(b + a);
    }

    private static void Final(ref uint a, ref uint b, ref uint c)
    {
        c ^= b; c = unchecked(c - Rot(b, 14));
        a ^= c; a = unchecked(a - Rot(c, 11));
        b ^= a; b = unchecked(b - Rot(a, 25));
        c ^= b; c = unchecked(c - Rot(b, 16));
        a ^= c; a = unchecked(a - Rot(c, 4));
        b ^= a; b = unchecked(b - Rot(a, 14));
        c ^= b; c = unchecked(c - Rot(b, 24));
    }
}
