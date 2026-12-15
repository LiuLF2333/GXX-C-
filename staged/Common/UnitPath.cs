using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>Terrain categories declared by Common/UnitPath.pas.</summary>
public enum TTerrainTypes : byte
{
    ttNormal,
    ttSand,
    ttForest,
    ttRoad,
    ttObstacle,
    ttPath
}

/// <summary>
/// Delphi <c>string[16]</c>: one length byte followed by sixteen single-byte
/// characters. Raw bytes are kept so callers can choose the Delphi ANSI code page.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 17)]
public unsafe struct TShortString16
{
    public byte Length;
    public fixed byte Data[16];

    public static TShortString16 FromString(string value, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(encoding);
        var bytes = encoding.GetBytes(value);
        var result = new TShortString16 { Length = (byte)Math.Min(bytes.Length, 16) };
        for (var i = 0; i < result.Length; i++)
            result.Data[i] = bytes[i];
        return result;
    }

    public readonly string ToString(Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        var length = Math.Min(Length, (byte)16);
        var bytes = new byte[length];
        for (var i = 0; i < length; i++)
            bytes[i] = Data[i];
        return encoding.GetString(bytes);
    }

    public readonly byte[] ToByteArray()
    {
        var length = Math.Min(Length, (byte)16);
        var bytes = new byte[length];
        for (var i = 0; i < length; i++)
            bytes[i] = Data[i];
        return bytes;
    }
}

/// <summary>
/// UnitPath's TTerrainParam record. Delphi's default record alignment places
/// MoveCost at offset 20 after the 17-byte short string.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = 24)]
public struct TTerrainParam
{
    [FieldOffset(0)] public TShortString16 CellLabel;
    [FieldOffset(20)] public int MoveCost;
}

/// <summary>
/// Mutable Delphi-style dynamic array wrapper. Setting Length grows with default
/// elements or truncates, matching SetLength for the record arrays in UnitPath.
/// </summary>
public class TDynamicArray<T> : IReadOnlyList<T>
{
    private T[] _items;

    public TDynamicArray() => _items = Array.Empty<T>();
    public TDynamicArray(int length) => _items = new T[ValidateLength(length)];
    public TDynamicArray(IEnumerable<T> items) => _items = items?.ToArray() ?? throw new ArgumentNullException(nameof(items));

    public int Length
    {
        get => _items.Length;
        set
        {
            ValidateLength(value);
            Array.Resize(ref _items, value);
        }
    }

    public int Count => _items.Length;

    public T this[int index]
    {
        get => _items[index];
        set => _items[index] = value;
    }

    public T[] ToArray() => (T[])_items.Clone();
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _items.GetEnumerator();

    private static int ValidateLength(int length) => length >= 0
        ? length
        : throw new ArgumentOutOfRangeException(nameof(length));
}

/// <summary>Dynamic array of Windows TPoint-compatible coordinates; null means no path.</summary>
public sealed class TPath : TDynamicArray<Point>
{
    public TPath() { }
    public TPath(int length) : base(length) { }
    public TPath(IEnumerable<Point> points) : base(points) { }
}

/// <summary>Cell in a path-search map: two Delphi 32-bit integers.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TPathMapCell
{
    public int Distance;
    public int Direction;
}

/// <summary>Jagged, row-major equivalent of Delphi array of array of TPathMapCell.</summary>
public sealed class TPathMapArray : TDynamicArray<TPathMapCell[]>
{
    public TPathMapArray() { }
    public TPathMapArray(int height) : base(height) { }
    public TPathMapArray(IEnumerable<TPathMapCell[]> rows) : base(rows) { }
}

/// <summary>Map terrain state; Delphi Boolean occupies one byte.</summary>
[StructLayout(LayoutKind.Explicit, Size = 2)]
public struct TCellParams
{
    [FieldOffset(0)] public TTerrainTypes TerrainType;
    [FieldOffset(1), MarshalAs(UnmanagedType.U1)] public bool OnPath;
}

/// <summary>Jagged, row-major equivalent of Delphi array of array of TCellParams.</summary>
public sealed class TMapData : TDynamicArray<TCellParams[]>
{
    public TMapData() { }
    public TMapData(int height) : base(height) { }
    public TMapData(IEnumerable<TCellParams[]> rows) : base(rows) { }
}

/// <summary>Instance-method callback matching Delphi's procedure of object with var Result.</summary>
public delegate void TGetCostFunc(object sender, int x, int y, int direction, ref int result);
