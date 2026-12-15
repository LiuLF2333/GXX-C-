using System.Buffers.Binary;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Source-backed fog buffer routines from Client-HGE/SDK.pas. FogCopy preserves the
/// original MMX `paddd` operation (two unchecked 32-bit additions per 8-byte block),
/// including the legacy behavior that drops a trailing partial block. DrawFog receives
/// the 256x256 color-level lookup explicitly: SDK.pas's current local pColorLevel setup
/// is commented out, so its actual pointer value is undefined in the Delphi unit.
/// </summary>
public static class ClientSdkFog
{
    /// <summary>
    /// Adds source and destination rows using the Delphi routine's packed dword lanes.
    /// Widths are byte counts; pitches are the source/destination widths supplied by the
    /// original API. <paramref name="maxFog"/> is intentionally unused by the source.
    /// </summary>
    public static void FogCopy(
        ReadOnlySpan<byte> source,
        int sourceX,
        int sourceY,
        int sourceWidth,
        int sourceHeight,
        Span<byte> destination,
        int destinationX,
        int destinationY,
        int destinationWidth,
        int destinationHeight,
        int maxFog)
    {
        _ = maxFog;
        if (sourceWidth <= 0 || sourceHeight <= 0 || destinationWidth <= 0 || destinationHeight <= 0)
            return;
        int sourcePitch = sourceWidth;
        int destinationPitch = destinationWidth;
        if (destinationX < 0)
        {
            sourceX = checked(sourceX - destinationX);
            sourceWidth = checked(sourceWidth + destinationX);
            destinationX = 0;
        }
        if (destinationY < 0)
        {
            sourceY = checked(sourceY - destinationY);
            sourceHeight = checked(sourceHeight + destinationY);
            destinationY = 0;
        }

        if (sourceX < 0 || sourceY < 0 || sourceWidth <= 0 || sourceHeight <= 0 ||
            destinationX >= destinationWidth || destinationY >= destinationHeight)
            return;

        int rowBytes = Math.Min(sourceWidth, destinationWidth - destinationX);
        int rows = Math.Min(sourceHeight, destinationHeight - destinationY);
        // The Delphi pointer routine does not check source bounds. A managed span cannot
        // safely reproduce an out-of-range pointer read, so malformed rectangles no-op.
        rowBytes = Math.Min(rowBytes, sourcePitch - sourceX);
        rows = Math.Min(rows, Math.Max(0, source.Length / sourcePitch - sourceY));
        rows = Math.Min(rows, Math.Max(0, destination.Length / destinationPitch - destinationY));
        if (rowBytes < 8 || rows <= 0) return;

        int completeBlocks = rowBytes / 8;
        for (int row = 0; row < rows; row++)
        {
            int sourceOffset = checked((sourceY + row) * sourcePitch + sourceX);
            int destinationOffset = checked((destinationY + row) * destinationPitch + destinationX);
            for (int block = 0; block < completeBlocks; block++)
            {
                int offset = block * 8;
                uint sourceLo = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(sourceOffset + offset, 4));
                uint destinationLo = BinaryPrimitives.ReadUInt32LittleEndian(destination.Slice(destinationOffset + offset, 4));
                uint sourceHi = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(sourceOffset + offset + 4, 4));
                uint destinationHi = BinaryPrimitives.ReadUInt32LittleEndian(destination.Slice(destinationOffset + offset + 4, 4));
                BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(destinationOffset + offset, 4), unchecked(destinationLo + sourceLo));
                BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(destinationOffset + offset + 4, 4), unchecked(destinationHi + sourceHi));
            }
        }
    }

    /// <summary>Applies a caller-owned 256x256 palette transform to the visible rows.</summary>
    public static void DrawFog(
        Span<byte> surface,
        int width,
        int height,
        int pitch,
        ReadOnlySpan<byte> fogMask,
        int fogWidth,
        ReadOnlySpan<byte> colorLevel)
    {
        if (width < 0 || height < 0 || pitch < width || fogWidth < 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Invalid fog surface dimensions.");
        if (colorLevel.Length < 256 * 256)
            throw new ArgumentException("The fog color-level table must contain 65536 bytes.", nameof(colorLevel));
        int rowBytes = Math.Min(width, fogWidth);
        int surfaceRequired = height == 0 ? 0 : checked((height - 1) * pitch + rowBytes);
        int maskRequired = checked(height * fogWidth);
        if (surface.Length < surfaceRequired || fogMask.Length < maskRequired)
            throw new ArgumentException("The supplied surface or fog mask is shorter than its declared dimensions.");

        for (int row = 0; row < height; row++)
        {
            int surfaceOffset = checked(row * pitch);
            int maskOffset = checked(row * fogWidth);
            for (int column = 0; column < rowBytes; column++)
            {
                int lookupIndex = (fogMask[maskOffset + column] << 8) + surface[surfaceOffset + column];
                surface[surfaceOffset + column] = colorLevel[lookupIndex];
            }
        }
    }
}
