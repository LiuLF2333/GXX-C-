using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Byte-preserving port of the ParadoxConv unit's legacy encoding conversions.</summary>
public static class ParadoxConv
{
    public enum TEncoding { UCS4, UTF8, KOI8R, ISO88595, CP1251, CP866 }

    public sealed class EConvException : Exception
    {
        public string SrcEncoding { get; }
        public string DstEncoding { get; }
        public string Symbol { get; }

        public EConvException(string source, string destination, string symbol)
            : base($"Can't convert from {source} to {destination} symbol {symbol}")
        {
            SrcEncoding = source;
            DstEncoding = destination;
            Symbol = symbol;
        }
    }

    private static readonly System.Text.Encoding Utf8Strict = new UTF8Encoding(false, true);

    static ParadoxConv()
    {
        System.Text.Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static string GetCodepage()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return "CP" + GetACP().ToString(CultureInfo.InvariantCulture);

        var language = Environment.GetEnvironmentVariable("LANG") ?? string.Empty;
        var dot = language.IndexOf('.');
        return dot >= 0 && dot + 1 < language.Length ? language[(dot + 1)..] : string.Empty;
    }

    public static byte[] Encoding(TEncoding source, TEncoding destination, byte[] value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return source switch
        {
            TEncoding.UCS4 => destination switch
            {
                TEncoding.UTF8 => Ucs4ToUtf8(value),
                TEncoding.KOI8R => Ucs4ToKoi8r(value),
                TEncoding.ISO88595 => Ucs4ToIso88595(value),
                TEncoding.CP1251 => Ucs4ToCp1251(value),
                TEncoding.CP866 => Ucs4ToCp866(value),
                _ => Array.Empty<byte>()
            },
            TEncoding.UTF8 => destination switch
            {
                TEncoding.UCS4 => Utf8ToUcs4(value),
                // Preserve the original unit's routing through UCS4 for these pairs.
                TEncoding.KOI8R => Ucs4ToKoi8r(Utf8ToUcs4(value)),
                TEncoding.ISO88595 => Ucs4ToIso88595(Utf8ToUcs4(value)),
                TEncoding.CP1251 => Ucs4ToCp1251(Utf8ToUcs4(value)),
                TEncoding.CP866 => Ucs4ToCp866(Utf8ToUcs4(value)),
                _ => Array.Empty<byte>()
            },
            TEncoding.KOI8R => destination switch
            {
                TEncoding.UTF8 => Ucs4ToUtf8(Koi8rToUcs4(value)),
                TEncoding.UCS4 => Koi8rToUcs4(value),
                TEncoding.ISO88595 => Ucs4ToIso88595(Koi8rToUcs4(value)),
                TEncoding.CP1251 => Ucs4ToCp1251(Koi8rToUcs4(value)),
                TEncoding.CP866 => Ucs4ToCp866(Koi8rToUcs4(value)),
                _ => Array.Empty<byte>()
            },
            TEncoding.ISO88595 => destination switch
            {
                TEncoding.UTF8 => Ucs4ToUtf8(Iso88595ToUcs4(value)),
                TEncoding.KOI8R => Ucs4ToKoi8r(Iso88595ToUcs4(value)),
                TEncoding.UCS4 => Iso88595ToUcs4(value),
                TEncoding.CP1251 => Ucs4ToCp1251(Iso88595ToUcs4(value)),
                TEncoding.CP866 => Ucs4ToCp866(Iso88595ToUcs4(value)),
                _ => Array.Empty<byte>()
            },
            TEncoding.CP1251 => destination switch
            {
                TEncoding.UTF8 => Ucs4ToUtf8(Cp1251ToUcs4(value)),
                TEncoding.KOI8R => Ucs4ToKoi8r(Cp1251ToUcs4(value)),
                TEncoding.ISO88595 => Ucs4ToIso88595(Cp1251ToUcs4(value)),
                TEncoding.UCS4 => Cp1251ToUcs4(value),
                TEncoding.CP866 => Ucs4ToCp866(Cp1251ToUcs4(value)),
                _ => Array.Empty<byte>()
            },
            // CP866 input conversion was commented out in the Delphi source.
            _ => Array.Empty<byte>()
        };
    }

    public static byte[] Utf8ToUcs4(byte[] value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var output = new List<byte>(checked(value.Length * 4));
        for (var i = 0; i < value.Length;)
        {
            var first = value[i];
            var count = 0;
            if ((first & 0x80) == 0) count = 1;
            else
            {
                for (var mask = 0x80; (first & mask) != 0; mask >>= 1) count++;
            }

            // The Delphi loop never advanced for a stray continuation byte; reject it instead.
            if (count == 0 || count > 8)
                throw new EConvException("Utf8", "UCS4", string.Empty);

            // The source shifts the lead byte left until its high-bit run ends,
            // then shifts right again to remove the prefix bits.
            // The Pascal source starts with the original byte and only shifts
            // multi-byte leads to remove their prefix bits. Shifting ASCII
            // here would incorrectly turn every one-byte value into b << 1.
            var lead = first;
            if ((first & 0x80) != 0)
            {
                lead = (byte)(first << count);
                if (count > 1) lead = (byte)(lead >> count);
            }
            uint scalar = lead;
            if (value.Length - i < count)
                throw new EConvException("Utf8", "UCS4", string.Empty);

            for (var part = 1; part < count; part++)
            {
                var next = value[i + part];
                if ((next & 0xC0) != 0x80)
                    throw new EConvException("Utf8", "UCS4", string.Empty);
                scalar = unchecked((scalar << 6) | (uint)(next & 0x3F));
            }

            AppendUcs4(output, scalar);
            i += count;
        }
        return output.ToArray();
    }

    public static byte[] Ucs4ToUtf8(byte[] value)
    {
        ArgumentNullException.ThrowIfNull(value);
        EnsureUcs4Length(value, "Utf8");
        var output = new List<byte>(value.Length);
        for (var i = 0; i < value.Length; i += 4)
        {
            var scalar = unchecked((int)ReadUcs4(value, i));
            var count = scalar < 0x80 ? 1 : scalar < 0x800 ? 2 : scalar < 0x10000 ? 3 : scalar < 0x200000 ? 4 : scalar < 0x4000000 ? 5 : 6;
            var tail = new List<byte>(5);
            if (count >= 6) { tail.Insert(0, (byte)(0x80 | (scalar & 0x3F))); scalar >>= 6; scalar |= 0x4000000; }
            if (count >= 5) { tail.Insert(0, (byte)(0x80 | (scalar & 0x3F))); scalar >>= 6; scalar |= 0x200000; }
            if (count >= 4) { tail.Insert(0, (byte)(0x80 | (scalar & 0x3F))); scalar >>= 6; scalar |= 0x10000; }
            if (count >= 3) { tail.Insert(0, (byte)(0x80 | (scalar & 0x3F))); scalar >>= 6; scalar |= 0x800; }
            if (count >= 2) { tail.Insert(0, (byte)(0x80 | (scalar & 0x3F))); scalar >>= 6; scalar |= 0xC0; }
            output.Add(unchecked((byte)scalar));
            output.AddRange(tail);
        }
        return output.ToArray();
    }

    public static byte[] Cp1251ToUcs4(byte[] value) => DecodeSingleByte(value, 1251, "Cp1251");
    public static byte[] Ucs4ToCp1251(byte[] value) => EncodeSingleByte(value, 1251, "Cp1251");
    public static byte[] Ucs4ToCp866(byte[] value) => EncodeSingleByte(value, 866, "Cp866");
    public static byte[] Koi8rToUcs4(byte[] value) => DecodeSingleByte(value, 20866, "Koi8r");
    public static byte[] Ucs4ToKoi8r(byte[] value) => EncodeSingleByte(value, 20866, "Koi8r");
    public static byte[] Iso88595ToUcs4(byte[] value) => DecodeSingleByte(value, 28595, "ISO 8859-5");
    public static byte[] Ucs4ToIso88595(byte[] value) => EncodeSingleByte(value, 28595, "ISO 8859-5");

    private static byte[] DecodeSingleByte(byte[] value, int codePage, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(value);
        var codec = System.Text.Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        var output = new List<byte>(checked(value.Length * 4));
        foreach (var b in value)
        {
            // The original explicit CP1251 table rejects this undefined byte.
            if (codePage == 1251 && b == 0x98)
                throw new EConvException(sourceName, "UCS4", "$98");
            string decoded;
            try { decoded = codec.GetString(new[] { b }); }
            catch (DecoderFallbackException) { throw new EConvException(sourceName, "UCS4", "$" + b.ToString("X2", CultureInfo.InvariantCulture)); }
            var rune = Rune.GetRuneAt(decoded, 0);
            AppendUcs4(output, (uint)rune.Value);
        }
        return output.ToArray();
    }

    private static byte[] EncodeSingleByte(byte[] value, int codePage, string destinationName)
    {
        ArgumentNullException.ThrowIfNull(value);
        EnsureUcs4Length(value, destinationName);
        var codec = System.Text.Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        var output = new List<byte>(value.Length / 4);
        for (var i = 0; i < value.Length; i += 4)
        {
            var scalar = ReadUcs4(value, i);
            var symbol = FormatUcs4(value, i);
            if (scalar > 0x10FFFF || scalar is >= 0xD800 and <= 0xDFFF)
                throw new EConvException("UCS4", destinationName, symbol);
            try { output.AddRange(codec.GetBytes(new Rune((int)scalar).ToString())); }
            catch (EncoderFallbackException) { throw new EConvException("UCS4", destinationName, symbol); }
        }
        return output.ToArray();
    }

    private static void EnsureUcs4Length(byte[] value, string destinationName)
    {
        if (value.Length != 0 && (value.Length < 4 || (value.Length & 3) != 0))
            throw new EConvException("UCS4", destinationName, string.Empty);
    }

    private static uint ReadUcs4(byte[] value, int offset) =>
        ((uint)value[offset] << 24) | ((uint)value[offset + 1] << 16) | ((uint)value[offset + 2] << 8) | value[offset + 3];

    private static void AppendUcs4(List<byte> output, uint scalar)
    {
        output.Add((byte)(scalar >> 24));
        output.Add((byte)(scalar >> 16));
        output.Add((byte)(scalar >> 8));
        output.Add((byte)scalar);
    }

    private static string FormatUcs4(byte[] value, int offset) =>
        "$" + value[offset].ToString("X2", CultureInfo.InvariantCulture)
        + value[offset + 1].ToString("X2", CultureInfo.InvariantCulture)
        + value[offset + 2].ToString("X2", CultureInfo.InvariantCulture)
        + value[offset + 3].ToString("X2", CultureInfo.InvariantCulture);

    [DllImport("kernel32.dll")]
    private static extern uint GetACP();
}
