namespace GameOfGeeM2.CSharp.ClientHge.ReadResources;

/// <summary>
/// Projects the legacy WIS reader onto the shared archive/pixel boundary used by
/// <see cref="GameImages"/>. WIS decoding and its trailing-index scan stay in
/// <see cref="WisImages"/>; native texture creation is performed once by the
/// GameImages host renderer instead of by the WIS-specific renderer.
/// </summary>
public sealed class WisGameImageArchive : IGameImageArchive
{
    private readonly WisImages _reader;
    private readonly CaptureRenderer _capture = new();
    private readonly byte[] _paletteBgra;
    private bool _disposed;

    public WisGameImageArchive(string fileName, ReadOnlyMemory<byte> paletteBgra)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (paletteBgra.Length < 256 * 4)
            throw new ArgumentException("WIS indexed images require a 256-entry BGRA palette.", nameof(paletteBgra));

        FileName = Path.GetFullPath(fileName);
        _paletteBgra = paletteBgra[..(256 * 4)].ToArray();
        _reader = new WisImages(FileName, _capture);
        _reader.Initialize();
    }

    public string FileName { get; }
    public int ImageCount => _reader.ImageCount;

    public bool TryGetImageSize(int index, out int width, out int height,
        out short originX, out short originY)
    {
        width = height = 0;
        originX = originY = 0;
        if (_disposed || !_reader.TryGetImageSize(index, out int imageWidth, out int imageHeight,
                out int imageOriginX, out int imageOriginY))
            return false;

        width = imageWidth;
        height = imageHeight;
        originX = checked((short)imageOriginX);
        originY = checked((short)imageOriginY);
        return true;
    }

    public GameImagePixels? ReadImage(int index, GameImageVariant variant, bool resetWzlAlpha = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _ = variant; // WIS is indexed; the shared renderer applies Gray/Bright transforms.
        _ = resetWzlAlpha; // This option is only used by WZL archives.

        if (_reader.GetCachedImage(index, out int originX, out int originY) is not WisDecodedImage decoded)
            return null;

        int width = decoded.Width;
        int height = decoded.Height;
        if (width <= 0 || height <= 0 || (long)width * height != decoded.Pixels.Length)
            return null;

        // Delphi copies sequential WIS rows into TDIB.ScanLine[0..Height-1].
        // ScanLine[0] is the bottom DIB row; normalize to the top-down contract
        // expected by GameImages while retaining the exact indexed pixel bytes.
        byte[] topDown = new byte[decoded.Pixels.Length];
        ReadOnlySpan<byte> source = decoded.Pixels.Span;
        for (int row = 0; row < height; row++)
            source.Slice((height - row - 1) * width, width).CopyTo(topDown.AsSpan(row * width, width));

        return new GameImagePixels(width, height, checked((short)originX), checked((short)originY),
            8, topDown, _paletteBgra);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _reader.Dispose();
        _disposed = true;
    }

    private sealed class CaptureRenderer : IWisImageRenderer
    {
        public object CreateTexture(WisDecodedImage image, WisImageVariant variant) => image;
        public object CreateBitmap(WisDecodedImage image) => image;
    }
}
