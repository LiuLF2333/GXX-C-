using System.Buffers.Binary;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of Common/RLEUnit.pas. This is a byte-for-byte port of its
/// scanline encoder and PackBits-like decoder for 1, 2, 3, and 4 byte pixels.
/// The encoded stream has no per-line marker: each row is encoded independently
/// and concatenated in row order.
/// </summary>
public static class RLEUnit
{
    private const int MaxRun = 128;

    /// <summary>Upper bound for a buffer passed to <see cref="EncodeRLE(ReadOnlySpan{byte},Span{byte},int,int,int)"/>.</summary>
    public static int GetMaxEncodedSize(int width, int height, int bytesPerPixel)
    {
        ValidatePixelSize(bytesPerPixel);
        if (width <= 0 || height <= 0) return 0;
        checked
        {
            // In a worst-case alternating literal/repeat pattern, every pixel
            // can require its own packet header. This bound also covers the
            // Delphi encoder's unusual one-pixel literal tail behavior.
            int perLine = width * bytesPerPixel + width;
            return height * perLine;
        }
    }

    /// <summary>
    /// Encodes image rows into the caller's buffer and returns bytes written.
    /// As in Delphi, run detection restarts at the start of every scanline.
    /// </summary>
    public static int EncodeRLE(ReadOnlySpan<byte> input, Span<byte> output,
        int width, int height, int bytesPerPixel)
    {
        ValidatePixelSize(bytesPerPixel);
        if (width <= 0 || height <= 0) return 0;

        int widthBytes = checked(width * bytesPerPixel);
        int requiredInput = checked(widthBytes * height);
        if (input.Length < requiredInput)
            throw new ArgumentException("Input does not contain all image pixels.", nameof(input));

        int total = 0;
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> line = input.Slice(y * widthBytes, widthBytes);
            total += EncodeLine(line, output[total..], width, bytesPerPixel);
        }
        return total;
    }

    /// <summary>Allocating convenience overload; returns only bytes actually written.</summary>
    public static byte[] EncodeRLE(ReadOnlySpan<byte> input, int width, int height, int bytesPerPixel)
    {
        byte[] output = new byte[GetMaxEncodedSize(width, height, bytesPerPixel)];
        int written = EncodeRLE(input, output, width, height, bytesPerPixel);
        return output.AsSpan(0, written).ToArray();
    }

    /// <summary>
    /// Decodes until the encoded run count reaches Width*Height. To match the
    /// source, a final malformed run is copied in full even when it overshoots
    /// that pixel count; callers that need to observe those extra writes must
    /// provide a correspondingly larger output span. Truncated input and short
    /// output spans raise managed bounds exceptions instead of corrupting memory.
    /// </summary>
    public static void DecodeRLE(ReadOnlySpan<byte> input, Span<byte> output,
        int width, int height, int bytesPerPixel)
    {
        ValidatePixelSize(bytesPerPixel);
        int pixelCount = unchecked(width * height); // preserve Delphi LongInt arithmetic
        if (pixelCount <= 0) return;

        int source = 0;
        int destination = 0;
        int decodedPixels = 0;
        while (decodedPixels < pixelCount)
        {
            byte control = input[source++];
            int count;
            if (control < 128)
            {
                count = control + 1;
                decodedPixels = unchecked(decodedPixels + count);
                int byteCount = checked(count * bytesPerPixel);
                input.Slice(source, byteCount).CopyTo(output.Slice(destination, byteCount));
                source += byteCount;
                destination += byteCount;
            }
            else
            {
                count = control - 127;
                decodedPixels = unchecked(decodedPixels + count);
                ReadOnlySpan<byte> pixel = input.Slice(source, bytesPerPixel);
                for (int i = 0; i < count; i++)
                {
                    pixel.CopyTo(output.Slice(destination, bytesPerPixel));
                    destination += bytesPerPixel;
                }
                source += bytesPerPixel;
            }
        }
    }

    private static int EncodeLine(ReadOnlySpan<byte> input, Span<byte> output, int pixelCount, int bytesPerPixel)
    {
        int position = 0;
        int written = 0;
        while (pixelCount > 0)
        {
            int differentCount = CountDifferent(input[position..], bytesPerPixel, pixelCount);
            int sameCount = CountSame(input[position..], bytesPerPixel, pixelCount);
            if (differentCount > MaxRun) differentCount = MaxRun;
            if (sameCount > MaxRun) sameCount = MaxRun;

            if (differentCount > 0)
            {
                output[written++] = (byte)(differentCount - 1);
                int byteCount = differentCount * bytesPerPixel;
                input.Slice(position, byteCount).CopyTo(output[written..]);
                position += byteCount;
                written += byteCount;
                pixelCount -= differentCount;
            }

            if (sameCount > 1)
            {
                output[written++] = (byte)((sameCount - 1) | 0x80);
                input.Slice(position + (sameCount - 1) * bytesPerPixel, bytesPerPixel)
                    .CopyTo(output[written..]);
                position += sameCount * bytesPerPixel;
                written += bytesPerPixel;
                pixelCount -= sameCount;
            }
        }
        return written;
    }

    // Literal run length used by the Delphi implementation. It deliberately
    // leaves the last distinct pixel for the next packet or repeat packet.
    private static int CountDifferent(ReadOnlySpan<byte> data, int bytesPerPixel, int pixelCount)
    {
        if (pixelCount == 1) return 1;
        uint pixel = ReadPixel(data, bytesPerPixel);
        uint nextPixel = 0;
        int count = 0;
        while (pixelCount > 1)
        {
            data = data[bytesPerPixel..];
            nextPixel = ReadPixel(data, bytesPerPixel);
            if (nextPixel == pixel) break;
            pixel = nextPixel;
            count++;
            pixelCount--;
        }
        return nextPixel == pixel ? count : count + 1;
    }

    private static int CountSame(ReadOnlySpan<byte> data, int bytesPerPixel, int pixelCount)
    {
        uint pixel = ReadPixel(data, bytesPerPixel);
        int count = 1;
        pixelCount--;
        while (pixelCount > 0)
        {
            data = data[bytesPerPixel..];
            uint nextPixel = ReadPixel(data, bytesPerPixel);
            if (nextPixel != pixel) break;
            count++;
            pixelCount--;
        }
        return count;
    }

    private static uint ReadPixel(ReadOnlySpan<byte> data, int bytesPerPixel) => bytesPerPixel switch
    {
        1 => data[0],
        2 => BinaryPrimitives.ReadUInt16LittleEndian(data),
        3 => (uint)(data[0] | data[1] << 8 | data[2] << 16),
        4 => BinaryPrimitives.ReadUInt32LittleEndian(data),
        _ => throw new ArgumentOutOfRangeException(nameof(bytesPerPixel))
    };

    private static void ValidatePixelSize(int bytesPerPixel)
    {
        if (bytesPerPixel is < 1 or > 4)
            throw new ArgumentOutOfRangeException(nameof(bytesPerPixel), "The Delphi unit supports pixel sizes 1 through 4.");
    }
}
