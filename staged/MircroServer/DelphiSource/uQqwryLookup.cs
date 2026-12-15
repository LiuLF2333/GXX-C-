using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GameOfGeeM2.CSharp.MircroServer;

/// <summary>
/// Reads the QQWry.Dat layout used by MirUpdateGate.exe and reproduces its
/// record lookup and result formatting. The original Delphi code maps the
/// complete file for each static lookup; this port reads the same bytes into
/// managed memory and releases them with the instance.
/// </summary>
/// <remarks>
/// Behavior intentionally retained from the recovered binary includes the
/// 24-bit little-endian record offsets, recursive binary-search comparison,
/// permissive non-1/2 record modes, mode-1 redirect starting at the mode byte,
/// and concatenating trimmed country and area text without a separator.
/// Text bytes are decoded as Windows code page 936 (GBK), as in the source
/// program's ANSI strings on its Chinese Windows target. Malformed offsets are
/// rejected with InvalidDataException instead of allowing an out-of-map read.
/// </remarks>
public sealed class QQWryLookup : IDisposable
{
    private const string UnknownArea = "未知地区";
    private const byte Space = (byte)' ';
    private readonly byte[] _data;
    private readonly int _firstIndex;
    private readonly int _lastIndex;
    private bool _disposed;

    /// <summary>Opens a QQWry data file and reads its 8-byte index header.</summary>
    public QQWryLookup(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        if (!File.Exists(fileName))
            throw new IOException($"文件 {fileName} 不存在！");

        long fileSize;
        try
        {
            fileSize = new FileInfo(fileName).Length;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"文件 {fileName} 无法打开！", ex);
        }

        if (fileSize == 0)
            throw new IOException($"文件 {fileName} 大小为空！");

        try
        {
            _data = File.ReadAllBytes(fileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"文件 {fileName} 不能打开！", ex);
        }

        if (_data.Length < 8)
            throw new InvalidDataException("QQWry 文件头不足 8 字节。");

        uint first = ReadUInt32(0);
        uint last = ReadUInt32(4);
        if (first > int.MaxValue || last > int.MaxValue)
            throw new InvalidDataException("QQWry 索引偏移超出支持范围。");

        _firstIndex = (int)first;
        _lastIndex = (int)last;
        long count = ((long)_lastIndex - _firstIndex) / 7 + 1;
        if (count <= 0 || _firstIndex < 0 || _lastIndex >= _data.Length ||
            (long)_firstIndex + count * 7 > _data.Length)
            throw new InvalidDataException("QQWry 索引区无效或不完整。");

        RecordCount = count;
    }

    /// <summary>Number of 7-byte index records declared by the file header.</summary>
    public long RecordCount { get; }

    /// <summary>
    /// Looks up an address using the QQWry.Dat next to the current executable,
    /// matching the recovered Delphi class method.
    /// </summary>
    public static string LookupIP(string ip) =>
        LookupIP(ip, Path.Combine(AppContext.BaseDirectory, "QQWry.Dat"));

    /// <summary>Looks up an address in an explicitly supplied QQWry file.</summary>
    public static string LookupIP(string ip, string fileName)
    {
        using var lookup = new QQWryLookup(fileName);
        return lookup.Lookup(ip);
    }

    /// <summary>Looks up an address in this data file.</summary>
    public string Lookup(string ip)
    {
        ThrowIfDisposed();
        var fields = new List<string>();
        long recNo = SearchIP(ip);
        BuildRecordText(recNo, fields);
        return fields.Count >= 3 ? fields[2].Trim() + fields[3].Trim() : string.Empty;
    }

    /// <summary>Convenience form of the original var Area API.</summary>
    public void LookupIP(string ip, out string area) => area = Lookup(ip);

    public void Dispose() => _disposed = true;

    private long SearchIP(string ip)
    {
        try
        {
            return BinarySearch(IPToInt64(ip), RecordCount, 1);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or
                                   ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            throw new FormatException("无效的IP地址！", ex);
        }
    }

    private static long IPToInt64(string ip)
    {
        ArgumentNullException.ThrowIfNull(ip);
        List<string> parts = SplitString(ip, ".");
        if (parts.Count < 4)
            throw new FormatException("IPv4 address must contain four components.");

        long result = 0;
        unchecked
        {
            for (int i = 3; i >= 0; i--)
                result += (long)DelphiStrToInt(parts[i]) << (8 * (3 - i));
        }
        return result;
    }

    // StrToInt accepts signed decimal as well as Delphi's $hex and 0xhex forms.
    private static int DelphiStrToInt(string value)
    {
        string s = value.Trim();
        bool negative = s.StartsWith("-", StringComparison.Ordinal);
        bool positive = s.StartsWith("+", StringComparison.Ordinal);
        string digits = (negative || positive) ? s[1..] : s;
        if (digits.StartsWith("$", StringComparison.Ordinal))
        {
            uint n = uint.Parse(digits[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            return unchecked((int)(negative ? 0u - n : n));
        }
        if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            uint n = uint.Parse(digits[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            return unchecked((int)(negative ? 0u - n : n));
        }
        return int.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private long BinarySearch(long ip, long upperBound, long lowerBound)
    {
        // Keep the exact recursive midpoint and comparisons from the binary.
        long mid = lowerBound + (upperBound - lowerBound) / 2;
        long startIp = ReadUInt32Padded((long)_firstIndex + (mid - 1) * 7);
        long nextStartIp = ReadUInt32Padded((long)_firstIndex + mid * 7);
        if (lowerBound == upperBound || (ip >= startIp && ip < nextStartIp))
            return mid;
        if (ip <= startIp)
            return BinarySearch(ip, mid - 1, lowerBound);
        return BinarySearch(ip, upperBound, mid + 1);
    }

    private void BuildRecordText(long recNo, List<string> fields)
    {
        byte[] buffer = new byte[255];
        ReadRecordHeader(recNo, buffer);
        int length = Array.IndexOf(buffer, (byte)0);
        if (length < 0) length = buffer.Length;
        if (length >= 2)
            buffer[length - 2] = 0; // remove CRLF, exactly as the source does
        string text = DecodeAnsi(buffer.AsSpan(0, Array.IndexOf(buffer, (byte)0)));
        fields.Clear();
        fields.AddRange(ParseCommaText(text));
        while (fields.Count < 4)
            fields.Add("无");
        if (fields.Count >= 5)
            for (int i = 4; i < fields.Count; i++)
                fields[3] += " " + fields[i];
    }

    private void ReadRecordHeader(long recNo, byte[] buffer)
    {
        if (recNo < 1 || recNo > RecordCount)
            throw new InvalidDataException("IP信息记录号过小或越界！");

        long indexPosition = checked((long)_firstIndex + (recNo - 1) * 7);
        int n = 0;
        for (int i = 0; i < 4; i++)
        {
            n += WriteAscii(buffer, n, ReadByte(indexPosition + 3 - i).ToString(CultureInfo.InvariantCulture));
            if (i != 3) buffer[n++] = (byte)'.';
        }
        PadWithSpaces(buffer, n, 16);

        int recordOffset = ReadUInt24(indexPosition + 4);
        long endIpOffset = (long)recordOffset + 3;
        n = 16;
        for (int i = 0; i < 4; i++)
        {
            n += WriteAscii(buffer, n, ReadByte(endIpOffset - i).ToString(CultureInfo.InvariantCulture));
            if (i != 3) buffer[n++] = (byte)'.';
        }
        PadWithSpaces(buffer, n, 32);

        byte[] countryArea = ReadCountryArea(recordOffset);
        int writeLength = Math.Min(countryArea.Length, buffer.Length - 32 - 2);
        countryArea.AsSpan(0, writeLength).CopyTo(buffer.AsSpan(32));
        int areaLength = Array.IndexOf(buffer, (byte)0, 32);
        if (areaLength < 0) areaLength = buffer.Length;
        areaLength -= 32;
        int crlfOffset = 32 + areaLength;
        if (areaLength > 0 && buffer[crlfOffset - 1] == Space)
            crlfOffset--;
        if (crlfOffset + 1 < buffer.Length)
        {
            buffer[crlfOffset] = 13;
            buffer[crlfOffset + 1] = 10;
        }
    }

    private byte[] ReadCountryArea(long recordOffset)
    {
        byte mode = ReadByte(recordOffset + 4);
        if (mode == 1)
        {
            int redirect = ReadUInt24(recordOffset + 5);
            byte mode2 = ReadByte(redirect);
            if (mode2 == 2)
            {
                int redirect2 = ReadUInt24((long)redirect + 1);
                byte[] country = ReadCString(redirect2);
                byte[] area = ReadStringAt((long)redirect + 4);
                return Join(country, new[] { Space }, area);
            }
            else
            {
                // This recovered implementation starts the country at the
                // target's mode byte; it differs from common QQWry readers.
                byte[] country = ReadCString(redirect);
                byte[] area = ReadStringAt((long)redirect + country.Length + 1);
                return Join(country, new[] { Space }, area);
            }
        }

        if (mode == 2)
        {
            int redirect = ReadUInt24(recordOffset + 5);
            byte[] country = ReadCString(redirect);
            byte[] area = ReadStringAt(recordOffset + 8);
            return Join(country, new[] { Space }, area);
        }

        byte[] directCountry = ReadCString(recordOffset + 4);
        byte[] directArea = ReadStringAt(recordOffset + 4 + directCountry.Length + 1);
        return Join(directCountry, new[] { Space }, directArea);
    }

    private byte[] ReadStringAt(long offset)
    {
        byte mode = ReadByte(offset);
        if (mode is 1 or 2)
        {
            int redirect = ReadUInt24(offset + 1);
            return redirect == 0 ? EncodeAnsi(UnknownArea) : ReadCString(redirect);
        }
        return ReadCString(offset);
    }

    private byte[] ReadCString(long offset)
    {
        EnsureOffset(offset, 1);
        int start = checked((int)offset);
        int end = Array.IndexOf(_data, (byte)0, start);
        if (end < 0)
            throw new InvalidDataException("QQWry 字符串缺少 NUL 结束符。");
        return _data.AsSpan(start, end - start).ToArray();
    }

    private static List<string> SplitString(string value, string delimiter)
    {
        var result = new List<string>();
        string rest = value;
        int p;
        // The original advances one character, even if a longer delimiter is supplied.
        while ((p = rest.IndexOf(delimiter, StringComparison.Ordinal)) >= 0)
        {
            result.Add(rest[..p]);
            rest = rest[(p + 1)..];
        }
        result.Add(rest);
        return result;
    }

    private static List<string> ParseCommaText(string text)
    {
        // TStringList.SetCommaText with StrictDelimiter=False: commas and
        // whitespace delimit fields, quotes preserve delimiters, doubled quotes
        // inside a quoted field become one quote.
        var result = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;
        bool started = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                    started = true;
                }
                else
                {
                    inQuotes = !inQuotes;
                    started = true;
                }
            }
            else if (!inQuotes && (c == ',' || char.IsWhiteSpace(c)))
            {
                if (started)
                {
                    result.Add(field.ToString());
                    field.Clear();
                    started = false;
                }
            }
            else
            {
                field.Append(c);
                started = true;
            }
        }
        if (started)
            result.Add(field.ToString());
        return result;
    }

    private static byte[] Join(params byte[][] pieces)
    {
        int total = pieces.Sum(p => p.Length);
        byte[] result = new byte[total];
        int offset = 0;
        foreach (byte[] piece in pieces)
        {
            piece.CopyTo(result, offset);
            offset += piece.Length;
        }
        return result;
    }

    private static int WriteAscii(byte[] destination, int offset, string value)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(value);
        bytes.CopyTo(destination, offset);
        return bytes.Length;
    }

    private static void PadWithSpaces(byte[] buffer, int current, int target)
    {
        int count = target - current;
        if (count > 0)
            buffer.AsSpan(current, count).Fill(Space);
    }

    private byte ReadByte(long offset)
    {
        EnsureOffset(offset, 1);
        return _data[(int)offset];
    }

    private int ReadUInt24(long offset)
    {
        EnsureOffset(offset, 3);
        int p = (int)offset;
        return _data[p] | (_data[p + 1] << 8) | (_data[p + 2] << 16);
    }

    private uint ReadUInt32(long offset)
    {
        EnsureOffset(offset, 4);
        int p = (int)offset;
        return (uint)(_data[p] | (_data[p + 1] << 8) | (_data[p + 2] << 16) | (_data[p + 3] << 24));
    }

    // A mapped Windows view is page-rounded; bytes after EOF read as zero in
    // the recovered maximum-IP binary-search case. Model that behavior safely.
    private uint ReadUInt32Padded(long offset)
    {
        uint value = 0;
        for (int i = 0; i < 4; i++)
        {
            long p = offset + i;
            if (p >= 0 && p < _data.Length)
                value |= (uint)_data[(int)p] << (8 * i);
        }
        return value;
    }

    private void EnsureOffset(long offset, int length)
    {
        if (offset < 0 || length < 0 || offset > _data.Length - (long)length)
            throw new InvalidDataException("QQWry 文件中的偏移超出文件范围。");
    }

    private static Encoding AnsiEncoding
    {
        get
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(936);
        }
    }

    private static string DecodeAnsi(ReadOnlySpan<byte> bytes) => AnsiEncoding.GetString(bytes);
    private static byte[] EncodeAnsi(string value) => AnsiEncoding.GetBytes(value);

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(QQWryLookup));
    }
}
