using System.Diagnostics;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.GfxFonts;

/// <summary>Subset of VCL TFontStyles used by the legacy texture-font service.</summary>
[Flags]
public enum GfxFontStyle { Regular = 0, Bold = 1, Italic = 2, Underline = 4, Strikeout = 8 }

public readonly record struct GfxFontMetrics(int Width, int Height, int BoldWidth,
    int DoubleWidth, int DoubleHeight, int DoubleBoldWidth)
{
    public static GfxFontMetrics LegacyDefaults => new(6, 12, 7, 12, 12, 13);
}

/// <summary>
/// HGE/DirectX/VCL font boundary. Implementations should rasterize white glyphs on a transparent
/// black surface as the Delphi GDI path did, then upload it to the existing game texture cache.
/// Font measurement and native texture lifetime stay with the concrete renderer. The client
/// project is Delphi 10.3 Unicode, so text indexing and width use UTF-16 code units, not ANSI bytes.
/// </summary>
public interface IGfxFontRenderer
{
    GfxFontMetrics Measure(string fontName, int size, GfxFontStyle style);
    IGameTexture? CreateTextTexture(string fontName, int size, GfxFontStyle style,
        string text, int width, int height);
    void DrawColor(int x, int y, IGameTexture texture, uint color);
    void FillRect(int x, int y, int width, int height, uint color);
    void ReleaseTexture(IGameTexture texture);
}

/// <summary>One cached rasterized string. Times are unsigned tick values like GetTickCount.</summary>
public sealed class TGfxFontTexture : IDisposable
{
    private readonly Action<IGameTexture>? _release;
    private bool _disposed;

    public TGfxFontTexture(Action<IGameTexture>? release = null, Func<uint>? tick = null)
    {
        _release = release;
        OutTimeTick = (tick ?? GfxFontClock.Tick)();
        OutTimeTime = 60_000;
    }

    public IGameTexture? Texture { get; set; }
    public string Text { get; set; } = string.Empty;
    public uint OutTimeTick { get; set; }
    public uint OutTimeTime { get; set; } = 60_000;
    public int X { get; set; }
    public int Y { get; set; }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (Texture is not null) _release?.Invoke(Texture);
        Texture = null;
    }
}

/// <summary>Ordered string texture cache with the Delphi incremental idle-purge policy.</summary>
public sealed class TGfxFontTextures : IDisposable
{
    private readonly object _gate = new();
    private readonly Dictionary<string, TGfxFontTexture> _byText = new(StringComparer.Ordinal);
    private readonly List<TGfxFontTexture> _ordered = new();
    private readonly Func<uint> _tick;
    private int _processIndex;

    public TGfxFontTextures(Func<uint>? tick = null)
    {
        _tick = tick ?? GfxFontClock.Tick;
        OutTimeTick = _tick();
        OutTimeTime = 1_000;
    }

    public uint OutTimeTick { get; set; }
    public uint OutTimeTime { get; set; }
    public int TextureCount { get { lock (_gate) return _ordered.Count; } }
    public IReadOnlyList<TGfxFontTexture> Items { get { lock (_gate) return _ordered.ToArray(); } }

    public TGfxFontTexture? this[int index]
    {
        get { lock (_gate) return (uint)index < (uint)_ordered.Count ? _ordered[index] : null; }
    }

    public TGfxFontTexture? Find(string text)
    {
        lock (_gate) return _byText.TryGetValue(text, out TGfxFontTexture? value) ? value : null;
    }

    public void Add(string text, TGfxFontTexture texture)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(texture);
        lock (_gate)
        {
            if (_byText.TryGetValue(text, out TGfxFontTexture? old))
            {
                if (!ReferenceEquals(old, texture)) old.Dispose();
                int index = _ordered.IndexOf(old);
                if (index >= 0) _ordered[index] = texture;
            }
            else _ordered.Add(texture);
            texture.Text = text;
            _byText[text] = texture;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            foreach (TGfxFontTexture texture in _ordered) texture.Dispose();
            _ordered.Clear();
            _byText.Clear();
            _processIndex = 0;
        }
    }

    public void FreeIdleMemory()
    {
        uint now = _tick();
        if (unchecked(now - OutTimeTick) <= OutTimeTime) return;
        OutTimeTick = now;
        uint started = now;
        lock (_gate)
        {
            int index = Math.Clamp(_processIndex, 0, _ordered.Count);
            bool yielded = false;
            while (index < _ordered.Count)
            {
                TGfxFontTexture texture = _ordered[index];
                if (unchecked(now - texture.OutTimeTick) > texture.OutTimeTime)
                {
                    _ordered.RemoveAt(index);
                    _byText.Remove(texture.Text);
                    texture.Dispose();
                    // Delphi increments the index after deleting, so the item shifted into
                    // the removed slot is deferred to the next maintenance pass.
                    index++;
                    continue;
                }

                index++;
                now = _tick();
                if (unchecked(now - started) > 10)
                {
                    _processIndex = index;
                    yielded = true;
                    break;
                }
            }
            if (!yielded) _processIndex = 0;
        }
    }

    public void Dispose() => Clear();
}

/// <summary>VCL-compatible texture font with a pluggable GDI/HGE rasterizer.</summary>
public sealed class TGfxTextureFont : IDisposable
{
    private readonly IGfxFontRenderer? _renderer;
    private readonly Func<uint> _tick;
    private bool _disposed;
    private int _fontWidth = 6, _fontHeight = 12, _fontWidthBold = 7;
    private int _doubleFontWidth = 12, _doubleFontHeight = 12, _doubleFontWidthBold = 13;

    public TGfxTextureFont(TGfxTextureFonts owner, IGfxFontRenderer? renderer = null,
        Func<uint>? tick = null)
    {
        Owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _renderer = renderer;
        _tick = tick ?? GfxFontClock.Tick;
        Name = "宋体";
        Size = 9;
        Style = GfxFontStyle.Regular;
        FontTextures = new TGfxFontTextures(_tick);
    }

    public TGfxTextureFonts Owner { get; }
    public string Name { get; set; }
    public int Size { get; set; }
    public GfxFontStyle Style { get; set; }
    public int Index { get; internal set; }
    public TGfxFontTextures FontTextures { get; }

    public void Clear() => FontTextures.Clear();
    public void FreeIdleMemory() => FontTextures.FreeIdleMemory();

    public void Initialize()
    {
        if (_renderer is null) return;
        GfxFontMetrics m = _renderer.Measure(Name, Size, Style);
        _fontWidth = Math.Abs(m.Width);
        _fontHeight = Math.Abs(m.Height);
        _fontWidthBold = Math.Abs(m.BoldWidth);
        _doubleFontWidth = Math.Abs(m.DoubleWidth);
        _doubleFontHeight = Math.Abs(m.DoubleHeight);
        _doubleFontWidthBold = Math.Abs(m.DoubleBoldWidth);
    }

    public void FinalizeFont() => Clear();

    public TGfxFontTexture? GetFontTexture(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        TGfxFontTexture? found = FontTextures.Find(text);
        if (found is not null)
        {
            found.OutTimeTick = _tick();
            return found;
        }

        if (_renderer is null) return null;
        string[] lines = SplitLines(text);
        int width = lines.Length == 0 ? 0 : lines.Max(TextWidth);
        int height = TextHeight("pP") * lines.Length;
        IGameTexture? texture = _renderer.CreateTextTexture(Name, Size, Style, text, width, height);
        if (texture is null) return null;
        var cached = new TGfxFontTexture(_renderer.ReleaseTexture, _tick)
        {
            Texture = texture,
            Text = text
        };
        FontTextures.Add(text, cached);
        return cached;
    }

    /// <summary>Delphi 10.3 String and WideString are UTF-16, so both Length calls match.</summary>
    public int TextWidth(string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        return (Style & GfxFontStyle.Bold) != 0 ? _fontWidthBold * text.Length : _fontWidth * text.Length;
    }

    public int TextHeight(string text)
    {
        if (text is null) throw new ArgumentNullException(nameof(text));
        return _fontHeight;
    }

    public IGameTexture? GetTextTexture(string text) => GetFontTexture(text)?.Texture;

    public TGfxFontTexture?[] GetFontTextureArray(string text)
    {
        if (string.IsNullOrEmpty(text)) return Array.Empty<TGfxFontTexture?>();
        var result = new List<TGfxFontTexture?>();
        foreach (char ch in text)
        {
            string character = ch.ToString();
            if (ch is >= (char)32 and <= (char)255)
            {
                TGfxFontTexture? texture = GetFontTexture(character);
                if (texture is not null) result.Add(texture);
            }
            else result.Add(null);
        }
        return result.ToArray();
    }

    public void TextOut(int x, int y, string text, uint color = 0xFFFFFFFF) => DrawText(x, y, text, color);
    public void TextOutA(int x, int y, string text, uint color = 0xFFFFFFFF) => DrawText(x, y, text, color);

    public void TextOut(int x, int y, string text, uint foreColor, uint backColor)
    {
        _renderer?.FillRect(x, y, TextWidth(text), TextHeight(text), backColor);
        DrawText(x, y, text, foreColor);
    }

    // The three TextRect overloads have only commented-out bodies in GfxFonts.pas.
    public void TextRect(Rectangle rect, int x, int y, string text, uint color = 0xFFFFFFFF) { }
    public void TextRect(Rectangle dest, Rectangle rect, int x, int y, string text, uint color = 0xFFFFFFFF) { }
    public void TextRect(Rectangle rect, int x, int y, string text, uint foreColor, uint backColor) { }

    private void DrawText(int x, int y, string text, uint color)
    {
        if (_renderer is null || string.IsNullOrEmpty(text)) return;
        string[] lines = SplitLines(text);
        int currentY = y;
        foreach (string line in lines)
        {
            int currentX = x;
            foreach (TGfxFontTexture? cached in GetFontTextureArray(line))
            {
                if (cached?.Texture is IGameTexture texture)
                {
                    _renderer.DrawColor(currentX, currentY, texture, color);
                    currentX += texture.Width;
                }
                else currentX += TextWidth("0");
            }
            currentY += TextHeight("0");
        }
    }

    private static string[] SplitLines(string text)
    {
        string normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        if (lines.Length > 1 && lines[^1].Length == 0 && normalized.EndsWith('\n'))
            Array.Resize(ref lines, lines.Length - 1);
        return lines;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        FontTextures.Dispose();
    }
}

/// <summary>Thread-safe font collection and global selected-font behavior.</summary>
public sealed class TGfxTextureFonts : IDisposable
{
    private readonly object _criticalSection = new();
    private readonly List<TGfxTextureFont> _fonts = new();
    private readonly IGfxFontRenderer? _renderer;
    private readonly Func<uint> _tick;
    private bool _disposed;

    public TGfxTextureFonts(IGfxFontRenderer? renderer = null, Func<uint>? tick = null)
    {
        _renderer = renderer;
        _tick = tick ?? GfxFontClock.Tick;
        D3DFormat = false;
        Add();
    }

    public bool D3DFormat { get; set; }
    public int Count { get { lock (_criticalSection) return _fonts.Count; } }
    public TGfxTextureFont? this[int index]
    {
        get { lock (_criticalSection) return (uint)index < (uint)_fonts.Count ? _fonts[index] : null; }
    }

    public void Lock() => Monitor.Enter(_criticalSection);
    public void UnLock() => Monitor.Exit(_criticalSection);

    public void Add(string fontName = "宋体", int fontSize = 9, GfxFontStyle fontStyles = GfxFontStyle.Regular)
    {
        lock (_criticalSection)
        {
            TGfxTextureFont? existing = _fonts.FirstOrDefault(f => f.Size == fontSize &&
                FontNameEquals(f.Name, fontName) && f.Style == fontStyles);
            if (existing is not null)
            {
                GfxFontGlobals.GfxTextureFont ??= existing;
                return;
            }
            var font = new TGfxTextureFont(this, _renderer, _tick)
            {
                Index = _fonts.Count,
                Name = fontName,
                Size = fontSize,
                Style = fontStyles
            };
            _fonts.Add(font);
            font.Initialize();
            GfxFontGlobals.GfxTextureFont ??= font;
        }
    }

    public void SetFont(string fontName = "宋体", int fontSize = 9, GfxFontStyle fontStyles = GfxFontStyle.Regular)
    {
        lock (_criticalSection)
        {
            TGfxTextureFont? current = GfxFontGlobals.GfxTextureFont;
            if (current is not null && current.Size == fontSize &&
                (FontNameEquals(current.Name, fontName) || fontName.Length == 0) &&
                current.Style == fontStyles) return;
            TGfxTextureFont? found = _fonts.FirstOrDefault(f => f.Size == fontSize &&
                (FontNameEquals(f.Name, fontName) || fontName.Length == 0) &&
                f.Style == fontStyles);
            if (found is not null) { GfxFontGlobals.GfxTextureFont = found; return; }
            GfxFontGlobals.GfxTextureFont = null;
            Add(fontName.Length == 0 ? "宋体" : fontName, fontSize, fontStyles);
        }
    }

    // Delphi SysUtils.CompareText in this client folds ASCII letters without locale rules.
    private static bool FontNameEquals(string left, string right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
        {
            char leftChar = left[i] is >= 'A' and <= 'Z' ? (char)(left[i] + ('a' - 'A')) : left[i];
            char rightChar = right[i] is >= 'A' and <= 'Z' ? (char)(right[i] + ('a' - 'A')) : right[i];
            if (leftChar != rightChar) return false;
        }
        return true;
    }

    public void RemoveFont(int index)
    {
        lock (_criticalSection)
        {
            if ((uint)index >= (uint)_fonts.Count) return;
            TGfxTextureFont old = _fonts[index];
            _fonts.RemoveAt(index);
            old.Dispose();
            for (int i = index; i < _fonts.Count; i++) _fonts[i].Index = i;
            if (ReferenceEquals(GfxFontGlobals.GfxTextureFont, old)) GfxFontGlobals.GfxTextureFont = null;
        }
    }

    public void RemoveAll()
    {
        lock (_criticalSection)
        {
            foreach (TGfxTextureFont font in _fonts) font.Dispose();
            _fonts.Clear();
            GfxFontGlobals.GfxTextureFont = null;
        }
    }

    public void FreeIdleMemory()
    {
        TGfxTextureFont[] copy;
        lock (_criticalSection) copy = _fonts.ToArray();
        foreach (TGfxTextureFont font in copy) font.FreeIdleMemory();
    }

    public void Initialize()
    {
        lock (_criticalSection)
        {
            foreach (TGfxTextureFont font in _fonts) font.Initialize();
        }
        SetFont("宋体", 9);
    }

    public void FinalizeFonts()
    {
        GfxFontGlobals.GfxTextureFont = null;
        lock (_criticalSection) foreach (TGfxTextureFont font in _fonts) font.FinalizeFont();
        SetFont("宋体", 9);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        RemoveAll();
    }
}

public static class GfxFontGlobals
{
    public static TGfxTextureFont? GfxTextureFont { get; set; }
    public static TGfxTextureFonts? GfxTextureFonts { get; set; }
}

internal static class GfxFontClock
{
    public static uint Tick() => unchecked((uint)Environment.TickCount64);
}
