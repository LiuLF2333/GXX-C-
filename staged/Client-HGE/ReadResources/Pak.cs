using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.ReadResources;

namespace GameOfGeeM2.CSharp.ClientHge.ReadResources;

public enum PakArchiveType
{
    Pak1,
    Pak2,
    Pak3,
    LzPakV0,
    LzPakV1
}

/// <summary>Decoded PAK pixels. Alpha is a separate, top-down, tightly packed 8-bit plane.</summary>
public sealed record PakDecodedImage(PakImageInfo Info, GameImagePixels Color, ReadOnlyMemory<byte> Alpha)
{
    /// <summary>Builds the generic renderer payload, combining a separate alpha plane when present.</summary>
    public GameImagePixels ToGameImagePixels()
    {
        if (Alpha.IsEmpty)
            return Color;

        var pixels = new byte[checked(Color.Width * Color.Height * 4)];
        ReadOnlySpan<byte> source = Color.Pixels.Span;
        ReadOnlySpan<byte> alpha = Alpha.Span;
        ReadOnlySpan<byte> palette = Color.Palette.Span;
        int bpp = Color.BitsPerPixel;
        for (int y = 0; y < Color.Height; y++)
        {
            int sourceRow = y * PakArchiveReader.GetDibStride(bpp, Color.Width);
            int outputRow = y * Color.Width * 4;
            int alphaRow = y * Color.Width;
            for (int x = 0; x < Color.Width; x++)
            {
                int dst = outputRow + x * 4;
                switch (bpp)
                {
                    case 8:
                    {
                        if (palette.Length < 1024)
                            throw new InvalidDataException("A palette must be supplied to combine alpha for an indexed PAK image.");
                        int paletteAt = source[sourceRow + x] * 4;
                        pixels[dst] = palette[paletteAt];
                        pixels[dst + 1] = palette[paletteAt + 1];
                        pixels[dst + 2] = palette[paletteAt + 2];
                        break;
                    }
                    case 16:
                    {
                        ushort value = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(sourceRow + x * 2, 2));
                        pixels[dst] = (byte)((value & 0x1f) * 255 / 31);
                        pixels[dst + 1] = (byte)(((value >> 5) & 0x3f) * 255 / 63);
                        pixels[dst + 2] = (byte)(((value >> 11) & 0x1f) * 255 / 31);
                        break;
                    }
                    case 24:
                        pixels[dst] = source[sourceRow + x * 3];
                        pixels[dst + 1] = source[sourceRow + x * 3 + 1];
                        pixels[dst + 2] = source[sourceRow + x * 3 + 2];
                        break;
                    case 32:
                        source.Slice(sourceRow + x * 4, 4).CopyTo(pixels.AsSpan(dst, 4));
                        break;
                    default:
                        throw new InvalidDataException($"Unsupported PAK pixel depth {bpp}.");
                }
                pixels[dst + 3] = alpha[alphaRow + x];
            }
        }

        return new GameImagePixels(Color.Width, Color.Height, Color.OriginX, Color.OriginY,
            32, pixels);
    }
}

/// <summary>Metadata from the 16-byte modern Pak/LZ image record or 12-byte LZ V0 record.</summary>
public readonly record struct PakImageInfo(
    int PixelFormat, byte Compression, bool HasAlpha, short Width, short Height,
    short OriginX, short OriginY, int DataLength, short BitCount = 0);

/// <summary>
/// Managed reader for Client-HGE's encrypted GEEM2/GEEPAK2/GEEPAK3 and HXM2 LZ archives.
/// It preserves the file's index transforms, 20-byte DES chaining, Pak3 image-key derivation,
/// DIB scanline alignment, V0 RLE/zlib modes and V1 separate/packed-alpha layouts. Native TDIB,
/// color-table initialization, texture cache/update callbacks and HGE rendering remain host concerns.
/// </summary>
public sealed class PakArchiveReader : IGameImageArchive
{
    public const int HeaderSize = 256;
    public const int LzFileHeaderSize = 262;
    public const int MaxImageWidth = 3200;
    public const int MaxImageHeight = 3200;
    public const int MaxImageSize = 8 << 10 << 10;
    public const int MaxImageCount = 10_000_000;

    private const int NormalFileTypeSize = 10;
    private const int LzFileTypeSize = 5;
    private const int ImageInfoV0Size = 12;
    private const int ImageInfoV1Size = 16;
    private const uint PakEncryptionKey = 0xDC6DAC1E;
    private const string LzHeaderPassword = "442517066";
    private static readonly string[] LzCheckCodes = ["D3DM2", "HXM2", "HeroM2", "HeroM2.", "HXM2.", "FreeMF"];
    private static readonly uint[][] LegacyDesSptrans = (uint[][])(typeof(DesUtils)
        .GetField("DesSptrans", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null)
        ?? throw new InvalidOperationException("Legacy DES substitution tables are unavailable."));

    private readonly FileStream _stream;
    private readonly object _streamLock = new();
    private readonly uint[] _pakKeyData;
    private readonly uint[] _pakLegacyKeyData;
    private readonly byte[] _pakChain = new byte[20];
    private readonly uint[] _lzKeyData;
    private readonly uint[] _lzLegacyKeyData;
    private readonly byte[] _lzChain = new byte[20];
    private readonly uint[] _pak3Password = new uint[64];
    private readonly int[] _imageOffsets;
    private readonly int[]? _imageSizes;
    private readonly byte[] _paletteBgra;
    private bool _disposed;

    public string FileName { get; }
    public PakArchiveType ArchiveType { get; }
    public int ImageCount { get; }
    public int IndexCount => _imageOffsets.Length;
    public int HeaderBitCount { get; }
    public uint IndexOffset { get; }
    public string CheckCode { get; }
    public IReadOnlyList<int> ImageOffsets => _imageOffsets;
    public IReadOnlyList<int>? ImageSizes => _imageSizes;

    /// <param name="password">PAK data password. Client-HGE defaults this to GEEM2.</param>
    /// <param name="lzPassword">HXM2 data password; defaults to the same value.</param>
    /// <param name="paletteBgra">The host's 256-entry BGRA game palette, required for 8-bit images.</param>
    public PakArchiveReader(string fileName, string password = "GEEM2", string? lzPassword = null,
        ReadOnlyMemory<byte> paletteBgra = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(password);
        FileName = Path.GetFullPath(fileName);
        _paletteBgra = paletteBgra.ToArray();

        (uint[] pakSchedule, byte[] pakChain) = CreateLegacyKeyMaterial(password, 0x60);
        _pakKeyData = pakSchedule;
        _pakLegacyKeyData = pakSchedule;
        pakChain.CopyTo(_pakChain, 0);
        string actualLzPassword = lzPassword ?? password;
        (uint[] lzSchedule, byte[] lzChain) = CreateLegacyKeyMaterial(actualLzPassword, 0x8F);
        _lzKeyData = lzSchedule;
        _lzLegacyKeyData = lzSchedule;
        lzChain.CopyTo(_lzChain, 0);

        _stream = new FileStream(FileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        try
        {
            if (_stream.Length < LzFileTypeSize + HeaderSize)
                throw new InvalidDataException("PAK file is shorter than its minimum header.");

            byte[] prefix = ReadAt(0, NormalFileTypeSize);
            bool isLz = Encoding.ASCII.GetString(prefix, 0, 4).Equals("HXM2", StringComparison.OrdinalIgnoreCase);
            long headerPosition;
            byte[] encryptedHeader;
            byte[] plainHeader;
            if (isLz)
            {
                ArchiveType = PakArchiveType.LzPakV0; // resolved after decrypting bfType
                headerPosition = LzFileTypeSize;
                encryptedHeader = ReadAt(headerPosition, HeaderSize);
                plainHeader = DecryptLegacyDes(encryptedHeader, LzHeaderPassword);
            }
            else
            {
                string magic = ReadShortString(prefix);
                ArchiveType = magic.StartsWith("GEEPAK3", StringComparison.OrdinalIgnoreCase) ? PakArchiveType.Pak3
                    : magic.StartsWith("GEEPAK2", StringComparison.OrdinalIgnoreCase) ? PakArchiveType.Pak2
                    : magic.StartsWith("GEEM2", StringComparison.OrdinalIgnoreCase) ? PakArchiveType.Pak1
                    : throw new InvalidDataException($"Unknown PAK signature: {magic}.");
                headerPosition = NormalFileTypeSize;
                encryptedHeader = ReadAt(headerPosition, HeaderSize);
                if (ArchiveType == PakArchiveType.Pak2)
                    plainHeader = DecryptPak2Header(encryptedHeader);
                else if (ArchiveType == PakArchiveType.Pak3)
                {
                    InitializePak3Password(_pakLegacyKeyData, _pakChain, _pak3Password);
                    plainHeader = DecryptPak3Header(encryptedHeader);
                }
                else
                    plainHeader = DecryptLegacyDes(encryptedHeader, PakEncryptionKey.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            IndexOffset = BinaryPrimitives.ReadUInt32LittleEndian(plainHeader.AsSpan(54, 4));
            HeaderBitCount = BinaryPrimitives.ReadUInt16LittleEndian(plainHeader.AsSpan(58, 2));
            ImageCount = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(plainHeader.AsSpan(46, 4)));
            if (ImageCount < 0 || ImageCount > MaxImageCount)
                throw new InvalidDataException($"Invalid PAK image count: {ImageCount}.");

            if (isLz)
            {
                byte version = plainHeader[50];
                ArchiveType = version switch
                {
                    0 => PakArchiveType.LzPakV0,
                    1 => PakArchiveType.LzPakV1,
                    _ => throw new InvalidDataException($"Unknown HXM2 Pak version: {version}.")
                };
                if (_stream.Length < LzFileHeaderSize)
                    throw new InvalidDataException("HXM2 file is missing its trailing header byte.");
            }

            uint[] keyData = IsLz ? _lzKeyData : _pakKeyData;
            byte[] chain = IsLz ? _lzChain : _pakChain;
            CheckCode = DecryptCheckCode(plainHeader, keyData, chain);
            if (IsLz ? !LzCheckCodes.Contains(CheckCode, StringComparer.Ordinal) : CheckCode != "GEEM2")
                throw new InvalidDataException("PAK password does not match the archive header.");

            int bytesPerIndex = ArchiveType == PakArchiveType.LzPakV0 ? 8 : 4;
            long indexBytes = checked((long)ImageCount * bytesPerIndex);
            if (ImageCount == 0)
            {
                _imageOffsets = Array.Empty<int>();
                _imageSizes = ArchiveType == PakArchiveType.LzPakV0 ? Array.Empty<int>() : null;
            }
            else
            {
                if (indexBytes > int.MaxValue || IndexOffset < (IsLz ? LzFileHeaderSize : NormalFileTypeSize + HeaderSize) ||
                    IndexOffset + indexBytes > _stream.Length)
                    throw new InvalidDataException("PAK index offset or size is outside the archive.");

                byte[] encryptedIndex = ReadAt(IndexOffset, (int)indexBytes);
                var offsets = new int[ImageCount];
                int[]? sizes = ArchiveType == PakArchiveType.LzPakV0 ? new int[ImageCount] : null;
                DecodeIndex(encryptedIndex, offsets, sizes);
                _imageOffsets = offsets;
                _imageSizes = sizes;
            }
        }
        catch
        {
            _stream.Dispose();
            throw;
        }
    }

    public bool TryGetImageSize(int index, out int width, out int height,
        out short originX, out short originY)
    {
        width = height = 0;
        originX = originY = 0;
        if (_disposed || !IsIndexed(index) || !TryReadImageInfo(index, out var info))
            return false;
        if (!IsValidImageInfo(info))
            return false;
        width = info.Width;
        height = info.Height;
        originX = info.OriginX;
        originY = info.OriginY;
        return true;
    }

    /// <summary>Read one image retaining its raw color depth and optional alpha plane.</summary>
    public PakDecodedImage? ReadDecodedImage(int index)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!IsIndexed(index) || !TryReadImageInfo(index, out PakImageInfo info) ||
            !IsValidImageInfo(info))
            return null;

        // The Delphi loader installs a 1x1 NULLTexture for tiny entries
        // instead of reporting a missing image. Preserve that result and the
        // source entry's origin for callers that query it.
        if ((long)info.Width * info.Height <= 4)
        {
            var placeholder = new GameImagePixels(1, 1, info.OriginX, info.OriginY, 32, new byte[4]);
            return new PakDecodedImage(info, placeholder, ReadOnlyMemory<byte>.Empty);
        }

        byte[] payload = ReadImagePayload(index, info);
        if (payload.Length == 0)
            return null;

        int bits = ArchiveType == PakArchiveType.LzPakV0 ? info.BitCount : GetBitsPerPixel(info.PixelFormat);
        int pixelStride = GetDibStride(bits, info.Width);
        int pixelLength = checked(pixelStride * info.Height);
        byte[]? colorBottomUp;
        byte[]? alphaBottomUp = null;
        bool packedAlphaIsTopDown = false;

        if (ArchiveType == PakArchiveType.LzPakV0 && info.Compression == 1)
        {
            byte[] tight = DecodeRle(payload, info.Width, info.Height, bits / 8);
            colorBottomUp = PackRows(tight, bits / 8, info.Width, info.Height);
        }
        else
        {
            if (ArchiveType == PakArchiveType.LzPakV1 && info.HasAlpha)
            {
                if (payload.Length >= pixelLength + pixelStride * info.Height)
                {
                    colorBottomUp = payload.AsSpan(0, pixelLength).ToArray();
                    alphaBottomUp = UnpackAlphaRows(payload.AsSpan(pixelLength), info.Width, info.Height, padded: true);
                }
                else if (payload.Length >= pixelLength + info.Width * info.Height)
                {
                    colorBottomUp = payload.AsSpan(0, pixelLength).ToArray();
                    alphaBottomUp = UnpackAlphaRows(payload.AsSpan(pixelLength), info.Width, info.Height, padded: false);
                }
                else if (payload.Length >= (long)info.Width * info.Height * bits / 8 + info.Width * info.Height)
                {
                    int tightPixelLength = checked(info.Width * info.Height * bits / 8);
                    colorBottomUp = PackRows(payload.AsSpan(0, tightPixelLength), bits / 8, info.Width, info.Height);
                    alphaBottomUp = UnpackAlphaRows(payload.AsSpan(tightPixelLength), info.Width, info.Height, padded: false);
                }
                else
                    return null;
            }
            else if (ArchiveType == PakArchiveType.LzPakV1 && info.PixelFormat == 5 && !info.HasAlpha &&
                     payload.Length != (long)info.Width * info.Height * 2 && info.DataLength > 0)
            {
                int tightPixelLength = checked(info.Width * info.Height * 2);
                int packedAlphaStride = (info.Width + 1) / 2;
                int packedAlphaLength = checked(packedAlphaStride * info.Height);
                if (payload.Length < tightPixelLength + packedAlphaLength)
                    return null;
                colorBottomUp = PackRows(payload.AsSpan(0, tightPixelLength), 2, info.Width, info.Height);
                alphaBottomUp = DecodePackedAlpha(payload.AsSpan(tightPixelLength, packedAlphaLength), info.Width, info.Height);
                packedAlphaIsTopDown = true;
            }
            else
            {
                if (payload.Length >= pixelLength)
                    colorBottomUp = payload.AsSpan(0, pixelLength).ToArray();
                else if (payload.Length >= (long)info.Width * info.Height * bits / 8)
                    colorBottomUp = PackRows(payload, bits / 8, info.Width, info.Height);
                else
                    return null;

                if (info.HasAlpha)
                {
                    int alphaOffset = pixelLength;
                    int paddedAlphaLength = checked(GetDibStride(8, info.Width) * info.Height);
                    int tightAlphaLength = checked(info.Width * info.Height);
                    if (payload.Length >= alphaOffset + paddedAlphaLength)
                        alphaBottomUp = UnpackAlphaRows(payload.AsSpan(alphaOffset), info.Width, info.Height, padded: true);
                    else if (payload.Length >= alphaOffset + tightAlphaLength)
                        alphaBottomUp = UnpackAlphaRows(payload.AsSpan(alphaOffset), info.Width, info.Height, padded: false);
                }

            }
        }

        byte[] topDown = FlipRows(colorBottomUp, pixelStride, info.Height);
        byte[]? alpha = alphaBottomUp is null ? null
            : packedAlphaIsTopDown ? alphaBottomUp : FlipRows(alphaBottomUp, info.Width, info.Height);
        var color = new GameImagePixels(info.Width, info.Height, info.OriginX, info.OriginY,
            bits, topDown, bits == 8 ? _paletteBgra : default);
        return new PakDecodedImage(info, color, alpha ?? ReadOnlyMemory<byte>.Empty);
    }

    /// <summary>Read one image through the shared resource-reader interface.</summary>
    public GameImagePixels? ReadImage(int index, GameImageVariant variant, bool resetWzlAlpha = false)
    {
        _ = variant; // Pak pixel variants are applied by the renderer.
        _ = resetWzlAlpha; // This option is specific to WZL resources.
        PakDecodedImage? decoded = ReadDecodedImage(index);
        if (decoded is null)
            return null;
        if (decoded.Color.BitsPerPixel == 8 && decoded.Color.Palette.Length < 1024)
            return null; // the actual table is initialized by the Client-HGE host
        return decoded.ToGameImagePixels();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stream.Dispose();
    }

    public static int GetDibStride(int bitsPerPixel, int width)
    {
        if (bitsPerPixel is not (8 or 16 or 24 or 32) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        return checked((int)(((long)width * bitsPerPixel + 31) / 32 * 4));
    }

    /// <summary>Decodes Client-HGE RLE rows with bounds checking.</summary>
    public static byte[] DecodeRle(ReadOnlySpan<byte> input, int width, int height, int bytesPerPixel)
    {
        if (width <= 0 || height <= 0 || bytesPerPixel is < 1 or > 4)
            throw new ArgumentOutOfRangeException(nameof(width));
        int pixels = checked(width * height);
        byte[] output = new byte[checked(pixels * bytesPerPixel)];
        int source = 0, pixel = 0;
        while (pixel < pixels)
        {
            if (source >= input.Length)
                throw new InvalidDataException("RLE image ends before all pixels are decoded.");
            int tag = input[source++];
            bool run = (tag & 0x80) != 0;
            int count = run ? tag - 127 : tag + 1;
            if (count > pixels - pixel)
                throw new InvalidDataException("RLE packet exceeds the image dimensions.");
            int bytes = checked(count * bytesPerPixel);
            if (run)
            {
                if (source + bytesPerPixel > input.Length)
                    throw new InvalidDataException("Truncated RLE repeat packet.");
                for (int item = 0; item < count; item++)
                    input.Slice(source, bytesPerPixel).CopyTo(output.AsSpan((pixel + item) * bytesPerPixel, bytesPerPixel));
                source += bytesPerPixel;
            }
            else
            {
                if (source + bytes > input.Length)
                    throw new InvalidDataException("Truncated RLE literal packet.");
                input.Slice(source, bytes).CopyTo(output.AsSpan(pixel * bytesPerPixel, bytes));
                source += bytes;
            }
            pixel += count;
        }
        return output;
    }

    private bool IsLz => ArchiveType is PakArchiveType.LzPakV0 or PakArchiveType.LzPakV1;
    private bool IsIndexed(int index) => index >= 0 && index < ImageCount && index < _imageOffsets.Length;

    private bool TryReadImageInfo(int index, out PakImageInfo info)
    {
        info = default;
        int offset = _imageOffsets[index];
        int headerLength = ArchiveType == PakArchiveType.LzPakV0 ? ImageInfoV0Size : ImageInfoV1Size;
        long dataFloor = IsLz ? LzFileHeaderSize : NormalFileTypeSize + HeaderSize;
        if (offset < dataFloor || (long)offset + headerLength > _stream.Length)
            return false;

        byte[] bytes = ReadAt(offset, headerLength);
        if (ArchiveType == PakArchiveType.Pak1)
            DecryptLegacyCbc(bytes, _pakLegacyKeyData, _pakChain);
        else if (ArchiveType == PakArchiveType.Pak2)
            DecryptPak2ImageHeader(bytes);
        else if (ArchiveType == PakArchiveType.Pak3)
            DecryptPak3ImageHeader(bytes, index);
        else
            DecryptLegacyCbc(bytes, _lzLegacyKeyData, _lzChain);

        if (ArchiveType == PakArchiveType.LzPakV0)
        {
            info = new PakImageInfo(0, bytes[0], false,
                BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(4, 2)),
                BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(6, 2)),
                BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(8, 2)),
                BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(10, 2)),
                _imageSizes![index] - ImageInfoV0Size,
                checked((short)HeaderBitCount));
        }
        else
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12, 4));
            info = new PakImageInfo(bytes[0], bytes[0], bytes[3] != 0,
                BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(4, 2)),
                BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(6, 2)),
                BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(8, 2)),
                BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(10, 2)), length);
        }
        return true;
    }

    private bool IsValidImageInfo(PakImageInfo info)
    {
        int bits = ArchiveType == PakArchiveType.LzPakV0 ? info.BitCount : GetBitsPerPixel(info.PixelFormat);
        return bits is 8 or 16 or 24 or 32 &&
            info.Width > 0 && info.Height > 0 && info.Width < MaxImageWidth && info.Height < MaxImageHeight &&
            Math.Abs((int)info.OriginX) <= MaxImageWidth && Math.Abs((int)info.OriginY) <= MaxImageHeight &&
            // Delphi accepts a negative Length in the image header. Classic
            // PAKs then take the raw-pixel branch; LZ readers reject it later
            // when no payload can be read. Keep the metadata valid here so
            // GetCachedImageSize preserves that source behavior.
            info.DataLength < MaxImageSize;
    }

    private byte[] ReadImagePayload(int index, PakImageInfo info)
    {
        int offset = _imageOffsets[index];
        if (ArchiveType == PakArchiveType.LzPakV0)
        {
            int dataLength = info.DataLength;
            if (dataLength < 0 || (long)offset + ImageInfoV0Size + dataLength > _stream.Length)
                return Array.Empty<byte>();
            byte[] input = ReadAt((long)offset + ImageInfoV0Size, dataLength);
            if (info.Compression == 2)
            {
                int expected = checked(GetDibStride(info.BitCount, info.Width) * info.Height);
                byte[] decoded = DecompressZlib(input, expected);
                return decoded.Length == expected ? decoded : Array.Empty<byte>();
            }
            return input;
        }

        int bits = GetBitsPerPixel(info.PixelFormat);
        int stride = GetDibStride(bits, info.Width);
        int payloadLength = info.DataLength;
        if (payloadLength <= 0)
        {
            payloadLength = checked(stride * info.Height);
            if (info.HasAlpha)
                payloadLength = checked(payloadLength + GetDibStride(8, info.Width) * info.Height);
        }
        if (payloadLength < 0 || payloadLength >= MaxImageSize ||
            (long)offset + ImageInfoV1Size + payloadLength > _stream.Length)
            return Array.Empty<byte>();
        byte[] payload = ReadAt((long)offset + ImageInfoV1Size, payloadLength);
        return info.DataLength > 0 && ArchiveType != PakArchiveType.LzPakV0
            ? DecompressZlib(payload, MaxImageSize)
            : payload;
    }

    private void DecodeIndex(byte[] encrypted, int[] offsets, int[]? sizes)
    {
        if (ImageCount == 0) return;
        if (ArchiveType == PakArchiveType.Pak3)
        {
            for (int i = 0; i < ImageCount; i++)
            {
                uint value = BinaryPrimitives.ReadUInt32LittleEndian(encrypted.AsSpan(i * 4, 4));
                value ^= _pak3Password[i % 64] ^ ~(uint)i;
                offsets[i] = unchecked((int)value);
            }
            return;
        }

        uint[] key = IsLz ? _lzKeyData : _pakKeyData;
        byte[] iv = IsLz ? _lzChain : _pakChain;
        byte[] clear = encrypted;
        int passes = ArchiveType == PakArchiveType.Pak2 ? 2 : 1;
        for (int pass = 0; pass < passes; pass++)
        {
            var output = new byte[clear.Length];
            DecryptLegacyCbc(clear, output, key, iv);
            clear = output;
        }

        if (ArchiveType == PakArchiveType.LzPakV0)
        {
            for (int i = 0; i < ImageCount; i++)
            {
                offsets[i] = BinaryPrimitives.ReadInt32LittleEndian(clear.AsSpan(i * 8, 4));
                sizes![i] = BinaryPrimitives.ReadInt32LittleEndian(clear.AsSpan(i * 8 + 4, 4));
                if (sizes[i] < ImageInfoV0Size || sizes[i] >= MaxImageSize)
                    throw new InvalidDataException($"Invalid LZ V0 image size at index {i}.");
            }
        }
        else
        {
            for (int i = 0; i < ImageCount; i++)
            {
                int value = BinaryPrimitives.ReadInt32LittleEndian(clear.AsSpan(i * 4, 4));
                offsets[i] = ArchiveType == PakArchiveType.Pak2 ? value ^ _pakChain[0] : value;
            }
        }
    }

    private byte[] ReadAt(long position, int length)
    {
        if (position < 0 || length < 0 || position + length > _stream.Length)
            throw new InvalidDataException("Read range is outside the PAK file.");
        byte[] result = new byte[length];
        lock (_streamLock)
        {
            _stream.Position = position;
            _stream.ReadExactly(result);
        }
        return result;
    }

    private string DecryptCheckCode(byte[] plainHeader, uint[] keyData, byte[] chain)
    {
        int length = plainHeader[68];
        if (length <= 0 || length > 12) return string.Empty;
        byte[] check = plainHeader.AsSpan(69, length).ToArray();
        DecryptLegacyCbc(check,
            ReferenceEquals(keyData, _lzKeyData) ? _lzLegacyKeyData : _pakLegacyKeyData, chain);
        return Encoding.Latin1.GetString(check);
    }

    private static byte[] DecryptPak2Header(byte[] encrypted)
    {
        byte[] result = new byte[encrypted.Length];
        global::GameOfGeeM2.CSharp.ClientHge.ReadResources.DesUtils.DecryptDesNew(encrypted, result, PakEncryptionKey.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return result;
    }

    private byte[] DecryptPak3Header(byte[] encrypted)
    {
        byte[] key = new byte[16];
        Buffer.BlockCopy(_pak3Password, 0, key, 0, key.Length);
        byte[] result = new byte[encrypted.Length];
        global::GameOfGeeM2.CSharp.Common.AESUtils.AESDecrypt(key, key.Length, encrypted, result, encrypted.Length);
        return result;
    }

    private void DecryptPak2ImageHeader(byte[] data)
    {
        uint[] twisted = (uint[])_pakKeyData.Clone();
        for (int i = 0; i < twisted.Length; i += 2)
            twisted[i] ^= twisted[i + 1];
        byte[] first = new byte[data.Length];
        DecryptLegacyCbc(data, first, twisted, _pakChain);
        DecryptLegacyCbc(first, data, _pakLegacyKeyData, _pakChain);
    }

    private void DecryptPak3ImageHeader(byte[] data, int index)
    {
        uint i = unchecked((uint)index);
        uint[] keyWords =
        [
            _pak3Password[(int)(i % 64)] ^ _pak3Password[(int)((i + 14) % 64)],
            _pak3Password[(int)((i + 12) % 64)] & _pak3Password[(int)((i + 19) % 64)],
            _pak3Password[(int)((i + 28) % 64)] ^ ~_pak3Password[(int)((i + 10) % 64)],
            _pak3Password[(int)((i + 1) % 64)]
        ];
        byte[] key = new byte[16];
        for (int word = 0; word < 4; word++)
            BinaryPrimitives.WriteUInt32LittleEndian(key.AsSpan(word * 4, 4), keyWords[word]);
        byte[] result = new byte[data.Length];
        global::GameOfGeeM2.CSharp.Common.AESUtils.AESDecrypt(key, key.Length, data, result, data.Length);
        result.CopyTo(data, 0);
    }

    private static void DecryptLegacyCbc(byte[] data, uint[] keyData, byte[] chain)
    {
        byte[] result = new byte[data.Length];
        DecryptLegacyCbc(data, result, keyData, chain);
        result.CopyTo(data, 0);
    }

    private static void EncryptLegacyCbc(byte[] input, byte[] output, uint[] keyData, byte[] chain) =>
        EncryptLegacyCbc(input.AsSpan(), output.AsSpan(), keyData, chain);

    private static void EncryptLegacyCbc(ReadOnlySpan<byte> input, Span<byte> output, uint[] keyData, byte[] chain)
    {
        byte[] iv = (byte[])chain.Clone();
        byte[] work = new byte[20];
        int offset = 0;
        while (input.Length - offset >= 20)
        {
            input.Slice(offset, 20).CopyTo(work);
            for (int j = 0; j < 20; j++) work[j] ^= iv[j];
            TransformLegacyDesBlock(work.AsSpan(0, 8), keyData, false);
            work.CopyTo(output.Slice(offset, 20));
            work.CopyTo(iv, 0);
            offset += 20;
        }
        int remainder = input.Length - offset;
        if (remainder == 0) return;
        TransformLegacyDesBlock(iv.AsSpan(0, 8), keyData, false);
        for (int j = 0; j < remainder; j++) output[offset + j] = (byte)(input[offset + j] ^ iv[j]);
    }

    private static void DecryptLegacyCbc(ReadOnlySpan<byte> input, Span<byte> output, uint[] keyData, byte[] chain)
    {
        byte[] iv = (byte[])chain.Clone();
        byte[] saved = new byte[20];
        int offset = 0;
        while (input.Length - offset >= 20)
        {
            input.Slice(offset, 20).CopyTo(saved);
            saved.AsSpan().CopyTo(output.Slice(offset, 20));
            TransformLegacyDesBlock(output.Slice(offset, 8), keyData, true);
            for (int j = 0; j < 20; j++) output[offset + j] ^= iv[j];
            saved.CopyTo(iv, 0);
            offset += 20;
        }
        int remainder = input.Length - offset;
        if (remainder == 0) return;
        TransformLegacyDesBlock(iv.AsSpan(0, 8), keyData, false);
        for (int j = 0; j < remainder; j++) output[offset + j] = (byte)(input[offset + j] ^ iv[j]);
    }

    private static void TransformLegacyDesBlock(Span<byte> block, ReadOnlySpan<uint> key, bool decrypt,
        bool initializationVector = false)
    {
        uint r = BinaryPrimitives.ReadUInt32LittleEndian(block[..4]);
        uint l = BinaryPrimitives.ReadUInt32LittleEndian(block.Slice(4, 4));
        uint t = ((l >> 4) ^ r) & 0x0F0F0F0F; r ^= t; l ^= t << 4;
        t = ((r >> 16) ^ l) & 0xFFFF; l ^= t; r ^= t << 16;
        t = ((l >> 2) ^ r) & (initializationVector ? 0x33333333u : 0x33333331u); r ^= t; l ^= t << 2;
        t = ((r >> 8) ^ l) & 0x00FF00FF; l ^= t; r ^= t << 8;
        t = ((l >> 1) ^ r) & 0x55555555; r ^= t; l ^= t << 1;
        r = (r >> 29) | (r << 3); l = (l >> 29) | (l << 3);
        if (decrypt)
        {
            for (int i = 30; i > 0; i -= 8)
            {
                l ^= LegacyRound(r, key, i); r ^= LegacyRound(l, key, i - 2);
                l ^= LegacyRound(r, key, i - 4); r ^= LegacyRound(l, key, i - 6);
            }
        }
        else
        {
            for (int i = 0; i < 32; i += 8)
            {
                l ^= LegacyRound(r, key, i); r ^= LegacyRound(l, key, i + 2);
                l ^= LegacyRound(r, key, i + 4); r ^= LegacyRound(l, key, i + 6);
            }
        }
        r = (r >> 3) | (r << 29); l = (l >> 3) | (l << 29);
        t = ((r >> 1) ^ l) & 0x55555555; l ^= t; r ^= t << 1;
        t = ((l >> 8) ^ r) & 0x00FF00FF; r ^= t; l ^= t << 8;
        t = ((r >> 2) ^ l) & (initializationVector ? 0x33333333u : 0x33333331u); l ^= t; r ^= t << 2;
        t = ((l >> 16) ^ r) & 0xFFFF; r ^= t; l ^= t << 16;
        t = ((r >> 4) ^ l) & 0x0F0F0F0F; l ^= t; r ^= t << 4;
        BinaryPrimitives.WriteUInt32LittleEndian(block[..4], l);
        BinaryPrimitives.WriteUInt32LittleEndian(block.Slice(4, 4), r);
    }

    private static uint LegacyRound(uint value, ReadOnlySpan<uint> key, int offset)
    {
        uint u = value ^ key[offset];
        uint t = value ^ key[offset + 1];
        t = (t >> 4) | (t << 28);
        return LegacyDesSptrans[0][(int)((u >> 2) & 63)] ^ LegacyDesSptrans[2][(int)((u >> 10) & 63)] ^
            LegacyDesSptrans[4][(int)((u >> 18) & 63)] ^ LegacyDesSptrans[6][(int)((u >> 26) & 63)] ^
            LegacyDesSptrans[1][(int)((t >> 2) & 63)] ^ LegacyDesSptrans[3][(int)((t >> 10) & 63)] ^
            LegacyDesSptrans[5][(int)((t >> 18) & 63)] ^ LegacyDesSptrans[7][(int)((t >> 26) & 63)];
    }

    private static void InitializePak3Password(ReadOnlySpan<uint> keyData, ReadOnlySpan<byte> chain, Span<uint> password)
    {
        password.Clear();
        for (int i = 0; i < 32; i++) password[i * 2] = keyData[31 - i];
        password[1] = BinaryPrimitives.ReadUInt32LittleEndian(chain[..4]);
        password[7] = BinaryPrimitives.ReadUInt32LittleEndian(chain.Slice(4, 4));
        password[11] = BinaryPrimitives.ReadUInt32LittleEndian(chain.Slice(8, 4));
        password[13] = BinaryPrimitives.ReadUInt32LittleEndian(chain.Slice(12, 4));
        password[15] = BinaryPrimitives.ReadUInt32LittleEndian(chain.Slice(16, 4));

        unchecked
        {
            int length = keyData.Length, k = 0;
            uint a = 0xBCA24215, b = 0xBD194331, c = 0xB99EAC12;
            while (length >= 3)
            {
                a += keyData[k]; b += keyData[k + 1]; c += keyData[k + 2];
                Mix1(ref a, ref b, ref c); k += 3; length -= 3;
            }
            c += (uint)keyData.Length;
            if (length >= 1) a += keyData[k];
            if (length >= 2) a += keyData[k + 1];
            MixTail1(ref a, ref b, ref c);
            password[3] = a; password[5] = b; password[9] = c;

            c = 1315423911;
            for (int i = 0; i <= 16; i++) c ^= (c << 5) + password[i] + (c >> 2);
            password[17] = c;
            c = 5381;
            for (int i = 0; i <= 17; i++) c = ((c << 5) + c) + password[i];
            password[19] = c;

            for (int i = 10; i <= 31; i++)
            {
                length = i * 2; k = 0;
                a = 0x16B997C8; b = 0x48744D94; c = 0xBA06742F;
                while (length >= 3)
                {
                    a += password[k]; b += password[k + 1]; c += password[k + 2];
                    Mix2(ref a, ref b, ref c); k += 3; length -= 3;
                }
                c += (uint)(i * 2);
                if (length >= 1) a += password[k];
                if (length >= 2) a += password[k + 1];
                MixTail2(ref a, ref b, ref c);
                password[i * 2 + 1] = c;
            }
        }
    }

    /// <summary>
    /// Derives the original Delphi DoInit 32-DWORD schedule used as input to the Pak3 mixer.
    /// The CBC implementation has an equivalent managed DES schedule, but the mixer consumes
    /// these exact legacy words, so their representation is part of the Pak3 file format.
    /// </summary>
    private static (uint[] Schedule, byte[] Chain) CreateLegacyKeyMaterial(string password, byte ivByte)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding ansi = Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
        byte[] ansiBytes = ansi.GetBytes(password);
        // Common/HashUnit.Hash receives AnsiString as Delphi's Unicode string, then
        // treats PChar(Key) as bytes while still using Length(Key). Its exact input is
        // therefore the first ansiBytes.Length bytes of the widened UTF-16 buffer.
        string widenedText = ansi.GetString(ansiBytes);
        byte[] widened = Encoding.Unicode.GetBytes(widenedText);
        byte[] digest = SHA1.HashData(widened.AsSpan(0, Math.Min(widenedText.Length, widened.Length)));
        ReadOnlySpan<byte> key = digest.AsSpan(0, 8);
        var tableField = typeof(DesUtils).GetField("DesSkb", BindingFlags.Static | BindingFlags.NonPublic);
        if (tableField?.GetValue(null) is not uint[][] tables || tables.Length != 8)
            throw new InvalidOperationException("The Client-HGE DES port does not expose its legacy key tables.");

        unchecked
        {
            uint c = BinaryPrimitives.ReadUInt32LittleEndian(key[..4]);
            uint d = BinaryPrimitives.ReadUInt32LittleEndian(key[4..]);
            uint t = ((d >> 4) ^ c) & 0x0F0F0F0F;
            c ^= t; d ^= t << 4;
            t = ((c << 18) ^ c) & 0xCCCC0000; c ^= t ^ (t >> 18);
            t = ((d << 18) ^ d) & 0xCCCC0000; d ^= t ^ (t >> 18);
            t = ((d >> 1) ^ c) & 0x55555555; c ^= t; d ^= t << 1;
            t = ((c >> 8) ^ d) & 0x00FF00FF; d ^= t; c ^= t << 8;
            t = ((d >> 1) ^ c) & 0x55555555; c ^= t; d ^= t << 1;
            d = ((d & 0xFF) << 16) | (d & 0xFF00) | ((d & 0xFF0000) >> 16) | ((c & 0xF0000000) >> 4);
            c &= 0x0FFFFFFF;

            ReadOnlySpan<byte> shifts = [0, 0, 1, 1, 1, 1, 1, 1, 0, 1, 1, 1, 1, 1, 1, 0];
            var schedule = new uint[32];
            for (int i = 0; i < 16; i++)
            {
                int rotation = shifts[i] == 0 ? 1 : 2;
                c = ((c >> rotation) | (c << (28 - rotation))) & 0x0FFFFFFF;
                d = ((d >> rotation) | (d << (28 - rotation))) & 0x0FFFFFFF;
                uint s = tables[0][(int)(c & 0x3F)] |
                    tables[1][(int)(((c >> 6) & 0x03) | ((c >> 7) & 0x3C))] |
                    tables[2][(int)(((c >> 13) & 0x0F) | ((c >> 14) & 0x30))] |
                    tables[3][(int)(((c >> 20) & 0x01) | ((c >> 21) & 0x06) | ((c >> 22) & 0x38))];
                uint keyPart = tables[4][(int)(d & 0x3F)] |
                    tables[5][(int)(((d >> 7) & 0x03) | ((d >> 8) & 0x3C))] |
                    tables[6][(int)((d >> 15) & 0x3F)] |
                    tables[7][(int)(((d >> 21) & 0x0F) | ((d >> 22) & 0x30))];
                uint t2 = (keyPart << 16) | (s & 0xFFFF);
                schedule[i * 2] = (t2 << 2) | (t2 >> 30);
                t2 = (s >> 16) | (keyPart & 0xFFFF0000);
                schedule[i * 2 + 1] = (t2 << 6) | (t2 >> 26);
            }
            byte[] chain = new byte[20];
            Array.Fill(chain, ivByte);
            TransformLegacyDesBlock(chain.AsSpan(0, 8), schedule, decrypt: false, initializationVector: true);
            return (schedule, chain);
        }
    }

    private static byte[] DecryptLegacyDes(byte[] encrypted, string password)
    {
        (uint[] schedule, byte[] chain) = CreateLegacyKeyMaterial(password, 0x8F);
        byte[] result = new byte[encrypted.Length];
        DecryptLegacyCbc(encrypted, result, schedule, chain);
        return result;
    }

    private static void Mix1(ref uint a, ref uint b, ref uint c)
    {
        a -= b; a -= c; a ^= c >> 8; b -= c; b -= a; b ^= a << 9; c -= a; c -= b; c ^= b >> 13;
        a -= b; a -= c; a ^= c >> 9; b -= c; b -= a; b ^= a << 6; c -= a; c -= b; c ^= b >> 4;
        a -= b; a -= c; a ^= c >> 8; b -= c; b -= a; b ^= a << 3; c -= a; c -= b; c ^= b >> 15;
    }
    private static void MixTail1(ref uint a, ref uint b, ref uint c)
    {
        a -= b; a -= c; a ^= c >> 4; b -= c; b -= a; b ^= a << 9; c -= a; c -= b; c ^= b >> 19;
        a -= b; a -= c; a ^= c >> 11; b -= c; b -= a; b ^= a << 14; c -= a; c -= b; c ^= b >> 5;
        a -= b; a -= c; a ^= c >> 9; b -= c; b -= a; b ^= a << 12; c -= a; c -= b; c ^= b >> 3;
    }
    private static void Mix2(ref uint a, ref uint b, ref uint c)
    {
        a -= b; a -= c; a ^= c >> 9; b -= c; b -= a; b ^= a << 3; c -= a; c -= b; c ^= b >> 12;
        a -= b; a -= c; a ^= c >> 11; b -= c; b -= a; b &= a << 7; c -= a; c -= b; c ^= b >> 10;
        a -= b; a -= c; a ^= c >> 4; b -= c; b -= a; b ^= a << 1; c -= a; c -= b; c ^= b >> 8;
    }
    private static void MixTail2(ref uint a, ref uint b, ref uint c)
    {
        a -= b; a -= c; a ^= c >> 11; b -= c; b -= a; b ^= a << 1; c -= a; c -= b; c ^= b >> 15;
        a -= b; a -= c; a ^= c >> 2; b -= c; b -= a; b ^= a << 7; c -= a; c -= b; c ^= b >> 9;
        a -= b; a -= c; a ^= c >> 1; b -= c; b -= a; b ^= a << 3; c -= a; c -= b; c |= b >> 5;
    }

    private static string ReadShortString(ReadOnlySpan<byte> value)
    {
        if (value.IsEmpty || value[0] > value.Length - 1)
            return string.Empty;
        return Encoding.Latin1.GetString(value.Slice(1, value[0]));
    }

    private static int GetBitsPerPixel(int pixelFormat) => pixelFormat switch
    {
        3 => 8,
        4 or 5 => 16,
        6 => 24,
        7 => 32,
        _ => 0
    };

    private static byte[] DecompressZlib(ReadOnlySpan<byte> input, int expectedOrMaximum)
    {
        if (expectedOrMaximum < 0 || expectedOrMaximum > MaxImageSize * 2)
            throw new InvalidDataException("Requested zlib expansion size is outside the PAK limit.");
        using var source = new MemoryStream(input.ToArray(), writable: false);
        using var inflater = new ZLibStream(source, CompressionMode.Decompress);
        using var destination = new MemoryStream(Math.Min(expectedOrMaximum, 64 * 1024));
        byte[] buffer = new byte[8192];
        while (true)
        {
            int read = inflater.Read(buffer, 0, buffer.Length);
            if (read == 0) break;
            if (destination.Length + read > MaxImageSize * 2L)
                throw new InvalidDataException("PAK zlib payload expands beyond the safety limit.");
            destination.Write(buffer, 0, read);
        }
        return destination.ToArray();
    }

    private static byte[] PackRows(ReadOnlySpan<byte> tightlyPacked, int bytesPerPixel, int width, int height)
    {
        int sourceStride = checked(width * bytesPerPixel);
        int destinationStride = GetDibStride(bytesPerPixel * 8, width);
        if (tightlyPacked.Length < (long)sourceStride * height)
            throw new InvalidDataException("PAK pixel data is shorter than the image dimensions.");
        var result = new byte[checked(destinationStride * height)];
        for (int row = 0; row < height; row++)
            tightlyPacked.Slice(row * sourceStride, sourceStride).CopyTo(result.AsSpan(row * destinationStride, sourceStride));
        return result;
    }

    private static byte[] FlipRows(ReadOnlySpan<byte> rows, int stride, int height)
    {
        var result = new byte[checked(stride * height)];
        for (int row = 0; row < height; row++)
            rows.Slice((height - row - 1) * stride, stride).CopyTo(result.AsSpan(row * stride, stride));
        return result;
    }

    private static byte[] UnpackAlphaRows(ReadOnlySpan<byte> source, int width, int height, bool padded)
    {
        int stride = padded ? GetDibStride(8, width) : width;
        if (source.Length < (long)stride * height)
            throw new InvalidDataException("PAK alpha plane is truncated.");
        byte[] result = new byte[checked(width * height)];
        for (int row = 0; row < height; row++)
            source.Slice(row * stride, width).CopyTo(result.AsSpan(row * width, width));
        return result;
    }

    private static byte[] DecodePackedAlpha(ReadOnlySpan<byte> source, int width, int height)
    {
        int rowBytes = (width + 1) / 2;
        if (source.Length < (long)rowBytes * height)
            throw new InvalidDataException("PAK packed alpha plane is truncated.");
        byte[] result = new byte[checked(width * height)];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            byte packed = source[y * rowBytes + x / 2];
            int nibble = (x & 1) == 0 ? packed >> 4 : packed & 0x0f;
            result[y * width + x] = (byte)(nibble * 17);
        }
        return result;
    }
}


