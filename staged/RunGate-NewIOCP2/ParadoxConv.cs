/*
 * Port of ParadoxConv.pas, Copyright (C) 2007-2008 Kudriavtsev Pavel (divinus).
 * Original program was distributed under the GNU General Public License,
 * version 2 or (at your option) any later version, without warranty.
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>The conversion error raised by the original ParadoxConv unit.</summary>
public sealed class ConvException : Exception
{
    public string SrcEncoding { get; }
    public string DstEncoding { get; }
    public string Symbol { get; }

    public ConvException(string message, string source, string destination, string symbol)
        : base(message)
    {
        SrcEncoding = source;
        DstEncoding = destination;
        Symbol = symbol;
    }
}

public enum TextEncoding
{
    UCS4,
    UTF8,
    KOI8R,
    ISO88595,
    CP1251,
    CP866
}

/// <summary>
/// Byte-oriented port of the Delphi ParadoxConv unit. UCS4 is the unit's
/// four-byte, big-endian code-point representation (not UTF-16).
/// </summary>
public static class ParadoxConv
{
    static ParadoxConv()
    {
        // Delphi's code-page converters are built in. .NET exposes these
        // legacy pages through its standard provider.
        System.Text.Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static string GetCodepage()
    {
        if (OperatingSystem.IsWindows())
            return "CP" + GetACP().ToString(CultureInfo.InvariantCulture);

        var lang = Environment.GetEnvironmentVariable("LANG") ?? string.Empty;
        var dot = lang.IndexOf('.');
        return dot >= 0 && dot + 1 <= lang.Length ? lang[(dot + 1)..] : string.Empty;
    }

    public static byte[] Encoding(TextEncoding source, TextEncoding destination, byte[] value)
    {
        ArgumentNullException.ThrowIfNull(value);
        // Preserve the Delphi dispatcher: unsupported pairs (including an
        // identity conversion and CP866 as a source encoding) return empty.
        if (source == destination)
            return Array.Empty<byte>();

        if (source == TextEncoding.UCS4)
            return destination switch
            {
                TextEncoding.UTF8 => UCS4ToUtf8(value),
                TextEncoding.KOI8R => UCS4ToKoi8r(value),
                TextEncoding.ISO88595 => UCS4ToISO88595(value),
                TextEncoding.CP1251 => UCS4ToCp1251(value),
                TextEncoding.CP866 => UCS4ToCp866(value),
                _ => Array.Empty<byte>()
            };

        if (source == TextEncoding.UTF8)
        {
            var decoded = Utf8ToUCS4(value);
            return destination switch
            {
                TextEncoding.UCS4 => decoded,
                TextEncoding.KOI8R => UCS4ToKoi8r(decoded),
                TextEncoding.ISO88595 => UCS4ToISO88595(decoded),
                TextEncoding.CP1251 => UCS4ToCp1251(decoded),
                TextEncoding.CP866 => UCS4ToCp866(decoded),
                _ => Array.Empty<byte>()
            };
        }

        var ucs4 = source switch
        {
            TextEncoding.KOI8R => Koi8rToUCS4(value),
            TextEncoding.ISO88595 => ISO88595ToUCS4(value),
            TextEncoding.CP1251 => Cp1251ToUCS4(value),
            _ => null
        };
        if (ucs4 is null)
            return Array.Empty<byte>();

        return destination switch
        {
            TextEncoding.UTF8 => UCS4ToUtf8(ucs4),
            TextEncoding.KOI8R => UCS4ToKoi8r(ucs4),
            TextEncoding.ISO88595 => UCS4ToISO88595(ucs4),
            TextEncoding.CP1251 => UCS4ToCp1251(ucs4),
            TextEncoding.CP866 => UCS4ToCp866(ucs4),
            TextEncoding.UCS4 => ucs4,
            _ => Array.Empty<byte>()
        };
    }

    public static byte[] Utf8ToUCS4(byte[] value)
    {
        var output = new List<byte>(value.Length * 2);
        var i = 0;
        while (i < value.Length)
        {
            byte b = value[i];
            var count = (b & 0x80) == 0 ? 1 : 0;
            while ((b & 0x80) != 0)
            {
                count++;
                b = unchecked((byte)(b << 1));
            }
            if (count > 1)
                b >>= count;

            var codePoint = (int)b;
            // i is zero-based, while the Delphi source compares the number of
            // bytes remaining after the lead byte with Count - 1.
            if (value.Length - i < count)
                throw CreateException("Utf8", "UCS4", string.Empty);

            for (var j = 1; j < count; j++)
            {
                var next = value[i + j];
                if ((next & 0xC0) != 0x80)
                    throw CreateException("Utf8", "UCS4", string.Empty);
                codePoint = unchecked((codePoint << 6) | (next & 0x3F));
            }

            AppendInt32BigEndian(output, codePoint);
            i += count;
        }
        return output.ToArray();
    }

    public static byte[] UCS4ToUtf8(byte[] value)
    {
        if (value.Length == 0)
            return Array.Empty<byte>();
        ValidateUcs4Length(value, "Utf8");

        var output = new List<byte>(value.Length);
        for (var i = 0; i < value.Length; i += 4)
        {
            var codePoint = ReadInt32BigEndian(value, i);
            var count = codePoint < 0x80 ? 1
                : codePoint < 0x800 ? 2
                : codePoint < 0x10000 ? 3
                : codePoint < 0x200000 ? 4
                : codePoint < 0x4000000 ? 5 : 6;

            var encoded = new List<byte>(6);
            if (count >= 6)
            {
                encoded.Insert(0, (byte)(0x80 | (codePoint & 0x3F)));
                codePoint >>= 6;
                codePoint |= 0x4000000;
            }
            if (count >= 5)
            {
                encoded.Insert(0, (byte)(0x80 | (codePoint & 0x3F)));
                codePoint >>= 6;
                codePoint |= 0x200000;
            }
            if (count >= 4)
            {
                encoded.Insert(0, (byte)(0x80 | (codePoint & 0x3F)));
                codePoint >>= 6;
                codePoint |= 0x10000;
            }
            if (count >= 3)
            {
                encoded.Insert(0, (byte)(0x80 | (codePoint & 0x3F)));
                codePoint >>= 6;
                codePoint |= 0x800;
            }
            if (count >= 2)
            {
                encoded.Insert(0, (byte)(0x80 | (codePoint & 0x3F)));
                codePoint >>= 6;
                codePoint |= 0xC0;
            }
            encoded.Insert(0, unchecked((byte)codePoint));
            output.AddRange(encoded);
        }
        return output.ToArray();
    }

    public static byte[] Cp1251ToUCS4(byte[] value) => DecodeSingleByte(value, "Cp1251", 1251);
    public static byte[] UCS4ToCp1251(byte[] value) => EncodeSingleByte(value, "Cp1251", 1251);
    public static byte[] UCS4ToCp866(byte[] value) => EncodeSingleByte(value, "Cp866", 866);
    public static byte[] Koi8rToUCS4(byte[] value) => DecodeSingleByte(value, "Koi8r", 20866);
    public static byte[] UCS4ToKoi8r(byte[] value) => EncodeSingleByte(value, "Koi8r", 20866);
    public static byte[] ISO88595ToUCS4(byte[] value) => DecodeSingleByte(value, "ISO 8859-5", 28595);
    public static byte[] UCS4ToISO88595(byte[] value) => EncodeSingleByte(value, "ISO 8859-5", 28595);

    private static byte[] DecodeSingleByte(byte[] value, string source, int codePage)
    {
        var encoding = GetStrictEncoding(codePage);
        var output = new List<byte>(value.Length * 4);
        foreach (var item in value)
        {
            // The Delphi CP1251 table leaves 0x98 undefined.
            if (codePage == 1251 && item == 0x98)
                throw CreateException(source, "UCS4", "$98");
            try
            {
                var text = encoding.GetString(new[] { item });
                if (text.Length != 1)
                    throw new DecoderFallbackException();
                AppendInt32BigEndian(output, text[0]);
            }
            catch (DecoderFallbackException)
            {
                throw CreateException(source, "UCS4", "$" + item.ToString("X2", CultureInfo.InvariantCulture));
            }
        }
        return output.ToArray();
    }

    private static byte[] EncodeSingleByte(byte[] value, string destination, int codePage)
    {
        if (value.Length == 0)
            return Array.Empty<byte>();
        ValidateUcs4Length(value, destination);
        var encoding = GetStrictEncoding(codePage);
        var output = new List<byte>(value.Length / 4);
        for (var i = 0; i < value.Length; i += 4)
        {
            var codePoint = (uint)ReadInt32BigEndian(value, i);
            var symbol = FormatCodePoint(value, i);
            try
            {
                if (codePoint > 0x10FFFF)
                    throw new EncoderFallbackException();
                var rune = new Rune((int)codePoint);
                output.AddRange(encoding.GetBytes(rune.ToString()));
            }
            catch (Exception ex) when (ex is EncoderFallbackException or ArgumentOutOfRangeException)
            {
                throw CreateException("UCS4", destination, symbol);
            }
        }
        return output.ToArray();
    }

    private static System.Text.Encoding GetStrictEncoding(int codePage) =>
        System.Text.Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    private static void ValidateUcs4Length(byte[] value, string destination)
    {
        if (value.Length < 4 || value.Length % 4 != 0)
            throw CreateException("UCS4", destination, string.Empty);
    }

    private static string FormatCodePoint(byte[] value, int offset) =>
        "$" + value[offset].ToString("X2", CultureInfo.InvariantCulture)
        + value[offset + 1].ToString("X2", CultureInfo.InvariantCulture)
        + value[offset + 2].ToString("X2", CultureInfo.InvariantCulture)
        + value[offset + 3].ToString("X2", CultureInfo.InvariantCulture);

    private static ConvException CreateException(string source, string destination, string symbol) =>
        new($"Can't convert from {source} to {destination} symbol {symbol}", source, destination, symbol);

    private static void AppendInt32BigEndian(List<byte> output, int value)
    {
        output.Add(unchecked((byte)(value >> 24)));
        output.Add(unchecked((byte)(value >> 16)));
        output.Add(unchecked((byte)(value >> 8)));
        output.Add(unchecked((byte)value));
    }

    private static int ReadInt32BigEndian(byte[] value, int offset) =>
        unchecked((value[offset] << 24) | (value[offset + 1] << 16) | (value[offset + 2] << 8) | value[offset + 3]);

    [DllImport("kernel32.dll", EntryPoint = "GetACP")]
    private static extern uint GetACP();
}
