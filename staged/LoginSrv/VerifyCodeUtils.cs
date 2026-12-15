// C# port of GameOfGeeM2/LoginSrv/VerifyCodeUtils.pas.
// The Delphi unit draws a caller-supplied code; it does not generate or validate the code
// value itself. GDI+, VCL TBitmap/TFont and Windows color conversion are delegated through
// IVerifyCodeRenderer/IVerifyCodeBitmap. The interfaces are required operations (not no-op
// defaults), so an application must connect its real rasterizer before calling MakeVerifyCode.

using System;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>A rectangle with Win32/Delphi left-top-right-bottom semantics.</summary>
public readonly record struct VerifyRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

/// <summary>Floating-point rectangle passed to GDI+ GraphicsPath.AddString.</summary>
public readonly record struct VerifyRectF(float X, float Y, float Width, float Height);

public readonly record struct VerifyPointF(float X, float Y);

/// <summary>
/// TFont projection. Style preserves Delphi's TFontStyle bit mask (bold=1, italic=2,
/// underline=4, strikeout=8); Size is in points.
/// </summary>
public readonly record struct VerifyFont(string Name, float Size, byte Style, int Color);

public enum VerifyHatchStyle
{
    Trellis,
    SmallConfetti
}

public enum VerifySmoothingMode { AntiAlias }
public enum VerifyTextRenderingHint { AntiAlias }
public enum VerifyStringAlignment { Center }
public enum VerifyHotkeyPrefix { Show }

/// <summary>Offscreen bitmap contract needed by Delphi's pixel-based wave distortion.</summary>
public interface IVerifyCodeBitmap : IDisposable
{
    int Width { get; }
    int Height { get; }
    int GetPixel(int x, int y);
    void SetPixel(int x, int y, int color);
}

/// <summary>
/// Required host drawing operations corresponding to GDI+/VCL calls in VerifyCodeUtils.pas.
/// Implementations must perform each operation, including actual hatch/curve/text rasterization.
/// </summary>
public interface IVerifyCodeRenderer
{
    VerifyRect ClipRect { get; }
    int Width { get; }
    int Height { get; }

    /// <summary>Equivalent to Delphi ColorToRGB, including system-color handling.</summary>
    int ColorToRgb(int delphiColor);

    void SetSmoothingMode(VerifySmoothingMode mode);
    void SetTextRenderingHint(VerifyTextRenderingHint hint);
    void FillHatchRectangle(VerifyRect rectangle, VerifyHatchStyle hatchStyle,
        uint foregroundArgb, uint backgroundArgb);
    void FillEllipse(float x, float y, float width, float height,
        uint foregroundArgb, uint backgroundArgb);
    void DrawLine(float x1, float y1, float x2, float y2, uint colorArgb, float width);
    void DrawClosedCurve(ReadOnlySpan<VerifyPointF> points, float tension, uint colorArgb, float width);

    IVerifyCodeBitmap CreateBitmap(int width, int height);
    void FillBitmap(IVerifyCodeBitmap bitmap, int color);
    bool IsFontFamilyAvailable(string familyName, byte style);
    void FillStringPath(IVerifyCodeBitmap bitmap, string text, string familyName, byte style,
        float sizePoints, VerifyRectF layout, VerifyStringAlignment horizontalAlignment,
        VerifyStringAlignment verticalAlignment, VerifyHotkeyPrefix hotkeyPrefix, uint colorArgb);
    void DrawBitmapColorKey(IVerifyCodeBitmap source, int destinationX, int destinationY, int transparentColor);
}

public interface IVerifyCodeRandom
{
    /// <summary>Returns a value in [0, maxExclusive), matching Delphi Random(maxExclusive).</summary>
    int Next(int maxExclusive);
}

public sealed class SystemVerifyCodeRandom : IVerifyCodeRandom
{
    private readonly Random _random;
    public SystemVerifyCodeRandom() : this(Random.Shared) { }
    public SystemVerifyCodeRandom(Random random) => _random = random ?? throw new ArgumentNullException(nameof(random));
    public int Next(int maxExclusive) => maxExclusive <= 0 ? 0 : _random.Next(maxExclusive);
}

/// <summary>Complete port of the source unit's MakeVerifyCode drawing algorithms.</summary>
public static class VerifyCodeUtils
{
    // Delphi TColor constants used by this unit: clSilver, clNone and clBlack.
    // clNone remains the source's sentinel; the host ColorToRgb implements Delphi semantics.
    public const int CaptchaBackgroundColor = 0x00C0C0C0;
    public const int CaptchaBackgroundColorTo = unchecked((int)0x1FFFFFFF);
    public const int ShapeColor = 0x00000000;
    private const int White = 0x00FFFFFF;
    private const float ShapePenWidth = 2.0f;
    private const float NoisePenWidth = 1.3f;

    /// <summary>
    /// Renders the supplied string into the caller's surface, including the background,
    /// optional hatch/line noise, optional arbitrary curve, text mask and optional wave.
    /// No code generation/verification is performed by the Pascal source either.
    /// </summary>
    public static void MakeVerifyCode(
        string code,
        IVerifyCodeRenderer renderer,
        VerifyFont font,
        int waveValue,
        bool drawNoise = true,
        int inflateRectValue = -3,
        IVerifyCodeRandom? random = null,
        bool? drawBackgroundNoise = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(renderer);
        random ??= new SystemVerifyCodeRandom();

        renderer.SetSmoothingMode(VerifySmoothingMode.AntiAlias);
        VerifyRect clip = renderer.ClipRect;
        // LoginSrv normally applies DrawNoise to the background too. RunGate passes no
        // DrawNoise argument to DrawBackGround, so its adapter can override this to true.
        DrawBackground(renderer, clip, drawBackgroundNoise ?? drawNoise, random);
        DrawCaptchaCode(renderer, code, font, waveValue, inflateRectValue, random);

        if (drawNoise)
            DrawArbitraryShape(renderer, renderer.Width, renderer.Height, random);
    }

    /// <summary>
    /// Ports ProduceWave. Pixel reads always come from the unmodified snapshot, and Round
    /// uses midpoint-to-even to match Delphi's default Math.Round behavior.
    /// </summary>
    public static void ProduceWave(IVerifyCodeBitmap bitmap, double distortion)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        if (bitmap.Width <= 0 || bitmap.Height <= 0) return;

        int width = bitmap.Width;
        int height = bitmap.Height;
        using IVerifyCodeBitmap original = CopyBitmap(bitmap);
        for (int y = 0; y <= height; y++)
        {
            // Delphi iterates through Height inclusive; a VCL TBitmap pixel write on that
            // final out-of-range row is not a valid pixel, so retain the call's effective
            // in-bounds result and skip that invalid destination row.
            if (y >= height) continue;
            for (int x = 0; x < width; x++)
            {
                int nx = RoundToDelphiInt(x + distortion * Math.Sin(Math.PI * y / 90.0));
                int ny = RoundToDelphiInt(y + distortion * Math.Cos(Math.PI * x / 48.0));
                if (nx < 0 || nx >= width) nx = 0;
                if (ny < 0 || ny >= height) ny = 0;
                bitmap.SetPixel(x, y, original.GetPixel(nx, ny));
            }
        }
    }

    public static uint ColorToArgb(int delphiColor, IVerifyCodeRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        int color = renderer.ColorToRgb(delphiColor);
        uint value = unchecked((uint)color);
        // Preserve the Delphi TColor/Windows COLORREF channel swap from the source.
        return 0xFF000000u |
            ((value & 0x000000FFu) << 16) |
            (value & 0x0000FF00u) |
            ((value & 0x00FF0000u) >> 16);
    }

    private static void DrawBackground(IVerifyCodeRenderer renderer, VerifyRect rectangle,
        bool drawNoise, IVerifyCodeRandom random)
    {
        uint colorTo = ColorToArgb(CaptchaBackgroundColorTo, renderer);
        uint color = ColorToArgb(CaptchaBackgroundColor, renderer);
        renderer.FillHatchRectangle(rectangle, VerifyHatchStyle.SmallConfetti, colorTo, color);
        // TDrawBackGround keeps the hatch in either mode and suppresses only the noisy marks.
        if (drawNoise)
        {
            DrawNoise(renderer, rectangle.Width, rectangle.Height, random);
            DrawLineNoise(renderer, rectangle.Width, rectangle.Height, colorTo, random);
        }
    }

    private static void DrawNoise(IVerifyCodeRenderer renderer, int width, int height,
        IVerifyCodeRandom random)
    {
        if (width <= 0 || height <= 0) return;
        int maxSize = Math.Max(6, Math.Max(width, height) / 50);
        int last = unchecked(width * height) / 60;
        uint foreground = ColorToArgb(CaptchaBackgroundColorTo, renderer);
        uint background = ColorToArgb(CaptchaBackgroundColor, renderer);
        // Source uses 0..j inclusive, i.e. j+1 ellipses.
        for (int i = 0; i <= last; i++)
        {
            int x = random.Next(width);
            int y = random.Next(height);
            int ellipseWidth = 1 + random.Next(maxSize);
            int ellipseHeight = 1 + random.Next(maxSize);
            renderer.FillEllipse(x, y, ellipseWidth, ellipseHeight, foreground, background);
        }
    }

    private static void DrawLineNoise(IVerifyCodeRenderer renderer, int width, int height,
        uint color, IVerifyCodeRandom random)
    {
        if (width <= 0 || height <= 0) return;
        int maxSize = Math.Max(6, Math.Max(width, height) / 50);
        int last = unchecked(width * height) / 50;
        for (int i = 0; i <= last; i++)
        {
            int x = random.Next(width);
            int y = random.Next(height);
            int dx = 2 + random.Next(maxSize);
            int dy = 2 + random.Next(maxSize);
            renderer.DrawLine(x, y, x + dx, y + dy, color, NoisePenWidth);
        }
    }

    private static void DrawCaptchaCode(IVerifyCodeRenderer renderer, string code, VerifyFont font,
        int waveValue, int inflateRectValue, IVerifyCodeRandom random)
    {
        if (code.Length == 0) return;

        VerifyRect rect = Inflate(renderer.ClipRect, inflateRectValue);
        int width = rect.Width;
        int height = rect.Height;
        if (width <= 0 || height <= 0) return;

        renderer.SetSmoothingMode(VerifySmoothingMode.AntiAlias);
        renderer.SetTextRenderingHint(VerifyTextRenderingHint.AntiAlias);

        string family = renderer.IsFontFamilyAvailable(font.Name, font.Style) ? font.Name : "Arial";
        // The Pascal source passes an absolute R.Left/R.Top while drawing the path into a
        // newly-created width x height bitmap. It also computes height as Bottom - Top*1.0.
        // Preserve both layout details for callers comparing old rendered images.
        var pathRectangle = new VerifyRectF(rect.Left, rect.Top, width,
            (float)(rect.Bottom - rect.Top * 1.0));

        using IVerifyCodeBitmap textBitmap = renderer.CreateBitmap(width, height);
        renderer.FillBitmap(textBitmap, White);
        renderer.FillStringPath(textBitmap, code, family, font.Style, font.Size, pathRectangle,
            VerifyStringAlignment.Center, VerifyStringAlignment.Center, VerifyHotkeyPrefix.Show,
            ColorToArgb(font.Color, renderer));

        if (waveValue != 0)
            ProduceWave(textBitmap, waveValue);

        // DrawGDIPImage chooses the upper-left pixel as its color-key, rather than hardcoding
        // white. This matters if the string path overlaps (0,0) after a nonzero clip offset.
        int transparentColor = textBitmap.GetPixel(0, 0);
        renderer.DrawBitmapColorKey(textBitmap, rect.Left, rect.Top, transparentColor);
    }

    private static void DrawArbitraryShape(IVerifyCodeRenderer renderer, int width, int height,
        IVerifyCodeRandom random)
    {
        if (width <= 0 || height <= 0) return;
        int halfWidth = width / 2;
        int halfHeight = height / 2;
        var points = new VerifyPointF[9];
        points[0] = new(random.Next(halfWidth), random.Next(halfHeight));
        points[1] = new(halfWidth + random.Next(halfWidth), random.Next(halfHeight));
        points[2] = new(random.Next(halfWidth), halfHeight + random.Next(height));
        points[3] = new(halfWidth + random.Next(halfWidth), halfHeight + random.Next(height));
        points[4] = new(random.Next(width), random.Next(height));
        points[5] = new(random.Next(width), random.Next(height));
        points[6] = new((halfWidth / 2) + random.Next(width - halfWidth),
            (halfHeight / 2) + random.Next(height - halfHeight));
        points[7] = new((halfWidth / 2) + random.Next(width - halfWidth),
            (halfHeight / 2) + random.Next(height - halfHeight));
        points[8] = new(halfWidth + random.Next(10), halfHeight + random.Next(20));
        float tension = random.Next(30);
        uint color = ColorToArgb(ShapeColor, renderer) & 0x00FFFFFFu;
        color |= 0x96000000u; // MakeColor(150, R, G, B)
        renderer.DrawClosedCurve(points, tension, color, ShapePenWidth);
    }

    private static VerifyRect Inflate(VerifyRect rect, int value) =>
        new(rect.Left - value, rect.Top - value, rect.Right + value, rect.Bottom + value);

    private static int RoundToDelphiInt(double value) => checked((int)Math.Round(value, MidpointRounding.ToEven));

    private static IVerifyCodeBitmap CopyBitmap(IVerifyCodeBitmap source)
    {
        IVerifyCodeBitmap copy = new BitmapCopy(source.Width, source.Height);
        for (int y = 0; y < source.Height; y++)
            for (int x = 0; x < source.Width; x++)
                copy.SetPixel(x, y, source.GetPixel(x, y));
        return copy;
    }

    /// <summary>Internal managed pixel snapshot used only to preserve ProduceWave semantics.</summary>
    private sealed class BitmapCopy : IVerifyCodeBitmap
    {
        private readonly int[] _pixels;
        public BitmapCopy(int width, int height)
        {
            Width = width;
            Height = height;
            _pixels = new int[checked(width * height)];
        }
        public int Width { get; }
        public int Height { get; }
        public int GetPixel(int x, int y) => _pixels[checked(y * Width + x)];
        public void SetPixel(int x, int y, int color) => _pixels[checked(y * Width + x)] = color;
        public void Dispose() { }
    }
}
