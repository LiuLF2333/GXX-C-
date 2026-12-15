using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Managed port of the caption-token layer used by TDxImageButtonEx. The original
/// control is built on custom Delphi/DirectX controls; those services are explicit
/// interfaces here so the parser/layout behavior can be integrated with the C# renderer.
/// </summary>
[Flags]
public enum ButtonFontStyle
{
    None = 0,
    Bold = 1,
    Italic = 2,
    Underline = 4,
    Strikeout = 8
}

public enum ButtonImageBank
{
    Looks,
    DnItems,
    StateItem
}

public readonly record struct ButtonPoint(int X, int Y);
public readonly record struct ButtonRectangle(int Left, int Top, int Right, int Bottom);
public readonly record struct ButtonCaptionFont(string Name, int Color, int Size, ButtonFontStyle Style, bool Bold);
public readonly record struct ButtonTexture(int Width, int Height, object? NativeHandle = null);

public interface IButtonFont
{
    int TextWidth(string text);
    int TextHeight(string sampleText);
    void DrawText(int x, int y, string text, int color);
    void DrawOutlinedText(int x, int y, string text, int foregroundColor, int outlineColor);
}

public interface IButtonImageCollection
{
    int Count { get; }
    bool TryGetImage(int index, out ButtonTexture texture);
    bool TryGetCachedImage(int index, out ButtonTexture texture, out int originX, out int originY);
}

/// <summary>Delphi globals needed to resolve the image markup in captions.</summary>
public interface IButtonImageSourceResolver
{
    int EffectImageCount { get; }
    IButtonImageCollection? GetEffectImages(int index);
    IButtonImageCollection? GetBankImages(ButtonImageBank bank, int index);
    IButtonImageCollection? NewopUiImages { get; }
}

/// <summary>Font and palette access corresponding to TextureFonts, CurrentFont and GetRGB.</summary>
public interface IButtonTextEnvironment
{
    string CurrentFontName { get; }
    int CurrentFontHeight { get; }
    IButtonFont? CurrentFont { get; }
    IButtonFont? FindFont(string name, int size, ButtonFontStyle style);
    int GetPaletteColor(int paletteIndex);
}

public interface IButtonCanvas
{
    void Draw(ButtonTexture texture, int x, int y);
    void DrawBlend(ButtonTexture texture, int x, int y);
}

public interface IImageButtonExEnvironment : IButtonImageSourceResolver, IButtonTextEnvironment
{
}

/// <summary>State read from the inherited TDxImageButton during caption rendering.</summary>
public readonly record struct ImageButtonExVisualState(
    ButtonRectangle VirtualRectangle,
    int Width,
    int Height,
    bool Enabled,
    bool MouseDowned,
    int CaptionOffsetX,
    int CaptionOffsetY,
    int CaptionDownOffsetX,
    int CaptionDownOffsetY);

public abstract class ButtonToken
{
    protected ButtonToken(ButtonTokenLine owner) => Owner = owner;

    public ButtonTokenLine Owner { get; }
    public int Width { get; protected set; }
    public int Height { get; protected set; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }

    public abstract void Initialize(IImageButtonExEnvironment environment);
    public abstract void Paint(int pointX, int pointY, IImageButtonExEnvironment environment, IButtonCanvas canvas);
}

public sealed class ButtonTextToken : ButtonToken
{
    internal ButtonTextToken(ButtonTokenLine owner, string caption, ButtonCaptionFont font) : base(owner)
    {
        Caption = caption;
        FontName = font.Name;
        FontColor = font.Color;
        FontSize = font.Size;
        FontStyle = font.Style;
        FontStroke = font.Bold;
    }

    public string Caption { get; }
    public string FontName { get; }
    public int FontColor { get; }
    public int FontSize { get; }
    public ButtonFontStyle FontStyle { get; }
    public bool FontStroke { get; }

    public override void Initialize(IImageButtonExEnvironment environment)
    {
        var font = FindFont(environment);
        if (font is null)
            return;

        Width = font.TextWidth(Caption);
        Height = font.TextHeight("Pp");
        if (FontStroke)
        {
            Width += 2;
            Height += 2;
        }
    }

    public override void Paint(int pointX, int pointY, IImageButtonExEnvironment environment, IButtonCanvas canvas)
    {
        if (Caption.Length == 0)
            return;

        var font = FindFont(environment);
        if (font is null)
            return;

        int x = pointX + OffsetX;
        int y = pointY + OffsetY;
        if (FontStroke)
            font.DrawOutlinedText(x, y, Caption, FontColor, unchecked((int)0x00000000));
        else
            font.DrawText(x, y, Caption, FontColor);
    }

    private IButtonFont? FindFont(IButtonTextEnvironment environment)
    {
        IButtonFont? font = null;
        if (FontName.Length != 0)
            font = environment.FindFont(FontName, FontSize, FontStyle);
        return font ?? environment.FindFont(environment.CurrentFontName, FontSize, FontStyle);
    }
}

public sealed class ButtonImageToken : ButtonToken
{
    public ButtonImageToken(ButtonTokenLine owner, IButtonImageCollection images, int imageIndex) : base(owner)
    {
        Images = images;
        ImageIndex = imageIndex;
    }

    public IButtonImageCollection Images { get; }
    public int ImageIndex { get; }
    // Kept for source compatibility. The Delphi TTokenImage.Paint ignores this flag.
    public bool DrawBlend { get; set; }

    public override void Initialize(IImageButtonExEnvironment environment)
    {
        if (Images.TryGetImage(ImageIndex, out var texture))
        {
            Width = texture.Width;
            Height = texture.Height;
        }
    }

    public override void Paint(int pointX, int pointY, IImageButtonExEnvironment environment, IButtonCanvas canvas)
    {
        if (Images.TryGetImage(ImageIndex, out var texture))
            canvas.Draw(texture, pointX + OffsetX, pointY + OffsetY);
    }
}

public sealed class ButtonPlayImageToken : ButtonToken
{
    private uint _drawTick;
    private int _drawIndex;

    public ButtonPlayImageToken(
        ButtonTokenLine owner,
        IButtonImageCollection images,
        int startIndex,
        int drawCount,
        int drawTime,
        int offsetX,
        int offsetY,
        bool drawBlend,
        uint initialTick) : base(owner)
    {
        Images = images;
        StartIndex = startIndex;
        DrawCount = drawCount;
        DrawTime = drawTime;
        OffsetX = offsetX;
        OffsetY = offsetY;
        DrawBlend = drawBlend;
        _drawIndex = startIndex;
        _drawTick = initialTick;
    }

    public IButtonImageCollection Images { get; }
    public int StartIndex { get; }
    public int DrawCount { get; }
    public int DrawTime { get; }
    public bool DrawBlend { get; }
    public int CurrentIndex => _drawIndex;

    public override void Initialize(IImageButtonExEnvironment environment)
    {
        // The Delphi override calls inherited Initialize, which has no work, then
        // deliberately reports zero dimensions for animated images.
        Width = 0;
        Height = 0;
    }

    public override void Paint(int pointX, int pointY, IImageButtonExEnvironment environment, IButtonCanvas canvas)
    {
        if (Images.TryGetCachedImage(_drawIndex, out var texture, out int originX, out int originY))
        {
            int x = pointX + OffsetX + originX;
            int y = pointY + OffsetY + originY;
            if (DrawBlend)
                canvas.DrawBlend(texture, x, y);
            else
                canvas.Draw(texture, x, y);
        }

        uint currentTick = unchecked((uint)Environment.TickCount);
        if (unchecked(currentTick - _drawTick) > unchecked((uint)DrawTime))
        {
            _drawTick = currentTick;
            _drawIndex++;
            if (_drawIndex - StartIndex + 1 > DrawCount)
                _drawIndex = StartIndex;
        }
    }
}

public sealed class ButtonTokenLine
{
    private readonly List<ButtonToken> _tokens = new();

    public int Count => _tokens.Count;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public IReadOnlyList<ButtonToken> Tokens => _tokens;
    public ButtonToken this[int index] => _tokens[index];

    public void AddToken(ButtonToken token)
    {
        if (!ReferenceEquals(token.Owner, this))
            throw new ArgumentException("Token belongs to a different line.", nameof(token));
        _tokens.Add(token);
    }

    public void Clear() => _tokens.Clear();

    public void RecalculateSize(IImageButtonExEnvironment environment)
    {
        Width = 0;
        Height = 0;
        foreach (var token in _tokens)
        {
            token.Initialize(environment);
            if (token is ButtonTextToken)
            {
                Height = Math.Max(Height, token.Height);
                Width += token.Width;
            }
        }

        if (environment.CurrentFont is { } currentFont)
        {
            if (Width <= 0)
                Width = currentFont.TextWidth("0");
            if (Height <= 0)
                Height = environment.CurrentFontHeight;
        }
    }
}

public sealed class ButtonTokenLines
{
    public const int ExpandLineHeight = 2;
    private readonly List<ButtonTokenLine> _lines = new();

    public int Count => _lines.Count;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public IReadOnlyList<ButtonTokenLine> Lines => _lines;
    public ButtonTokenLine this[int index] => _lines[index];

    public ButtonTokenLine AddLine()
    {
        var line = new ButtonTokenLine();
        _lines.Add(line);
        return line;
    }

    public void Clear()
    {
        foreach (var line in _lines)
            line.Clear();
        _lines.Clear();
        Width = 0;
        Height = 0;
    }

    public void RecalculateSize(IImageButtonExEnvironment environment)
    {
        Width = 0;
        Height = 0;
        int addedHeight = 0;
        foreach (var line in _lines)
        {
            line.RecalculateSize(environment);
            Width = Math.Max(Width, line.Width);
            Height += line.Height + addedHeight;
            addedHeight = ExpandLineHeight;
        }
    }
}

/// <summary>
/// Caption parsing and drawing portion of TDxImageButtonEx. Call SetCaptionA when
/// assigning a newly parsed (Up-state) caption; SetCaptionV intentionally only
/// changes the visible/base caption, matching the Delphi implementation.
/// </summary>
public sealed class DxImageButtonExCaption
{
    private readonly ButtonTokenLines _lines = new();

    public string Caption { get; private set; } = string.Empty;
    public ButtonTokenLines Lines => _lines;

    public void SetCaptionA(string? value, ButtonCaptionFont upFont, IImageButtonExEnvironment environment)
    {
        value ??= string.Empty;
        _lines.Clear();
        var outputCaption = new System.Text.StringBuilder();
        string[] sourceLines = Regex.Split(value, "\\r\\n|\\n|\\r");
        for (int i = 0; i < sourceLines.Length; i++)
        {
            var line = _lines.AddLine();
            if (i != 0)
                outputCaption.Append(Environment.NewLine);
            outputCaption.Append(ProcessButtonText(sourceLines[i], line, upFont, environment));
        }

        _lines.RecalculateSize(environment);
        Caption = outputCaption.ToString();
    }

    public void SetCaptionV(string? value) => Caption = value ?? string.Empty;

    public void Draw(
        ImageButtonExVisualState state,
        IImageButtonExEnvironment environment,
        IButtonCanvas canvas)
    {
        if (Caption.Length == 0)
            return;

        int textOffsetX = 0;
        int textOffsetY = 0;
        if (state.Enabled)
        {
            if (state.MouseDowned)
            {
                textOffsetX = state.CaptionOffsetX + state.CaptionDownOffsetX;
                textOffsetY = state.CaptionOffsetY + state.CaptionDownOffsetY;
            }
            else
            {
                textOffsetX = state.CaptionOffsetX;
                textOffsetY = state.CaptionOffsetY;
            }
        }

        var virtualRect = state.VirtualRectangle;
        int left = virtualRect.Left + (state.Width - _lines.Width) / 2;
        int top = virtualRect.Top + (state.Height - _lines.Height) / 2;
        int right = left + _lines.Width;

        // Images are rendered in a first pass and deliberately ignore the caption's
        // pressed-state offset, as in the original DoDrawCaption implementation.
        foreach (var line in _lines.Lines)
        {
            foreach (var token in line.Tokens)
            {
                if (token is not ButtonTextToken)
                    token.Paint(virtualRect.Left, virtualRect.Top, environment, canvas);
            }
        }

        int lineTop = top;
        foreach (var line in _lines.Lines)
        {
            int lineLeft = left + (right - left - line.Width) / 2;
            int pointX = lineLeft;
            foreach (var token in line.Tokens)
            {
                if (token is ButtonTextToken)
                {
                    token.Paint(pointX + textOffsetX, lineTop + textOffsetY, environment, canvas);
                    pointX += token.Width;
                }
            }
            lineTop += line.Height + ButtonTokenLines.ExpandLineHeight;
        }
    }

    private static string ProcessButtonText(
        string text,
        ButtonTokenLine line,
        ButtonCaptionFont font,
        IImageButtonExEnvironment environment)
    {
        var result = new System.Text.StringBuilder();
        var pendingText = new System.Text.StringBuilder();
        int position = 0;
        while (position < text.Length)
        {
            int open = text.IndexOf('<', position);
            if (open < 0)
            {
                pendingText.Append(text, position, text.Length - position);
                result.Append(AddTextTokens(pendingText.ToString(), line, font, environment));
                pendingText.Clear();
                break;
            }

            pendingText.Append(text, position, open - position);
            int close = text.IndexOf('>', open + 1);
            if (close < 0)
            {
                pendingText.Append(text, open, text.Length - open);
                result.Append(AddTextTokens(pendingText.ToString(), line, font, environment));
                pendingText.Clear();
                break;
            }

            string markup = text.Substring(open, close - open + 1);
            if (TryCreateImageToken(markup, line, environment, FlushPendingText))
            {
                // Delphi first emits accumulated plain text, then appends the image token.
                // The callback performs that flush before TryCreateImageToken adds its token.
            }
            else
            {
                pendingText.Append(markup);
            }
            position = close + 1;
        }

        if (text.Length == 0)
            result.Append(AddTextTokens(string.Empty, line, font, environment));
        else if (position >= text.Length && pendingText.Length > 0)
        {
            result.Append(AddTextTokens(pendingText.ToString(), line, font, environment));
            pendingText.Clear();
        }

        return result.ToString();

        void FlushPendingText()
        {
            if (pendingText.Length == 0) return;
            result.Append(AddTextTokens(pendingText.ToString(), line, font, environment));
            pendingText.Clear();
        }
    }

    private static string AddTextTokens(
        string text,
        ButtonTokenLine line,
        ButtonCaptionFont font,
        IImageButtonExEnvironment environment)
    {
        if (text.Length == 0)
        {
            line.AddToken(new ButtonTextToken(line, string.Empty, font));
            return text;
        }

        var visible = new System.Text.StringBuilder();
        int cursor = 0;
        while (cursor < text.Length)
        {
            int open = text.IndexOf('{', cursor);
            if (open < 0)
            {
                AddPlainText(text.Substring(cursor));
                break;
            }

            int close = text.IndexOf('}', open + 1);
            if (close < 0)
            {
                AddPlainText(text.Substring(cursor));
                break;
            }

            string before = text.Substring(cursor, open - cursor);
            if (before.Length > 0)
                AddPlainText(before);

            string body = text.Substring(open + 1, close - open - 1);
            int pipe = body.IndexOf('|');
            bool customColorText = false;
            if (body.Length > 0 && pipe >= 0 && TryParseDelphiInteger(body.Substring(pipe + 1), out int paletteIndex)
                && paletteIndex is >= 0 and <= 255)
            {
                customColorText = true;
                string coloredText = body.Substring(0, pipe);
                if (coloredText.Length > 0)
                {
                    line.AddToken(new ButtonTextToken(line, coloredText,
                        font with { Color = environment.GetPaletteColor(paletteIndex) }));
                    visible.Append(coloredText);
                }
            }

            if (!customColorText)
                AddPlainText("{" + body + "}");

            cursor = close + 1;
        }

        return visible.ToString();

        void AddPlainText(string value)
        {
            if (value.Length == 0)
                return;
            line.AddToken(new ButtonTextToken(line, value, font));
            visible.Append(value);
        }
    }

    private static bool TryCreateImageToken(
        string markup,
        ButtonTokenLine line,
        IImageButtonExEnvironment environment,
        Action beforeConsume)
    {
        string[] fields = markup.Length >= 2
            ? markup.Substring(1, markup.Length - 2).Split(':')
            : Array.Empty<string>();
        if (fields.Length == 0)
            return false;

        string name = fields[0];
        int value1 = GetIntegerField(fields, 1, -1);
        int value2 = GetIntegerField(fields, 2, -1);
        int offsetX;
        int offsetY;

        if (Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText(name, "Img")
            && value1 >= 0 && value2 >= 0)
        {
            offsetX = GetIntegerField(fields, 3, 0);
            offsetY = GetIntegerField(fields, 4, 0);
            IButtonImageCollection? images = value2 < environment.EffectImageCount
                ? environment.GetEffectImages(value2) : null;
            beforeConsume();
            if (images is not null)
                AddImage(images, value1, offsetX, offsetY);
            // The Delphi parser treats a syntactically valid token as consumed even
            // when the referenced effect-image collection is absent.
            return true;
        }

        if (Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText(name, "Looks")
            && value1 >= 0)
        {
            IButtonImageCollection? images = environment.GetBankImages(ButtonImageBank.Looks, value1);
            beforeConsume();
            if (images is not null)
                AddImage(images, value1 % 10000, GetIntegerField(fields, 2, 0), GetIntegerField(fields, 3, 0));
            return true;
        }

        if (Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText(name, "DnItems")
            && value1 >= 0)
        {
            IButtonImageCollection? images = environment.GetBankImages(ButtonImageBank.DnItems, value1);
            beforeConsume();
            if (images is not null)
                AddImage(images, value1 % 10000, GetIntegerField(fields, 2, 0), GetIntegerField(fields, 3, 0));
            return true;
        }

        if (Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText(name, "StateItem")
            && value1 >= 0)
        {
            IButtonImageCollection? images = environment.GetBankImages(ButtonImageBank.StateItem, value1);
            beforeConsume();
            if (images is not null)
                AddImage(images, value1 % 10000, GetIntegerField(fields, 2, 0), GetIntegerField(fields, 3, 0));
            return true;
        }

        if (Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText(name, "NewopUI")
            && value1 >= 0)
        {
            IButtonImageCollection? images = environment.NewopUiImages;
            beforeConsume();
            if (images is not null)
                AddImage(images, value1, GetIntegerField(fields, 2, 0), GetIntegerField(fields, 3, 0));
            return true;
        }

        if (Wave9_097_DxImageButtonMarkupComparisonPolicy.SameText(name, "PlayImg")
            && value1 >= 0 && value2 >= 0)
        {
            int playCount = GetIntegerField(fields, 3, 0);
            int playTime = GetIntegerField(fields, 4, 0);
            if (playTime <= 0)
                playTime = 100;

            IButtonImageCollection? images = null;
            if (value1 < environment.EffectImageCount && playCount > 0)
                images = environment.GetEffectImages(value1);
            offsetX = GetIntegerField(fields, 5, 0);
            offsetY = GetIntegerField(fields, 6, 0);
            bool blend = GetIntegerField(fields, 7, 0) != 0;
            beforeConsume();
            if (images is not null)
                line.AddToken(new ButtonPlayImageToken(line, images, value2, playCount, playTime,
                    offsetX, offsetY, blend, unchecked((uint)Environment.TickCount)));
            return true;
        }

        return false;

        void AddImage(IButtonImageCollection images, int imageIndex, int x, int y)
        {
            line.AddToken(new ButtonImageToken(line, images, imageIndex) { OffsetX = x, OffsetY = y });
        }
    }

    private static int GetIntegerField(string[] fields, int index, int defaultValue) =>
        index < fields.Length && TryParseDelphiInteger(fields[index], out int value) ? value : defaultValue;

    private static bool TryParseDelphiInteger(string text, out int value)
    {
        if (text.StartsWith("$", StringComparison.Ordinal))
            return int.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
