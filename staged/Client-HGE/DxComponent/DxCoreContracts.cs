using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>Common image identifiers shared by the DirectX controls.</summary>
public enum ImageType
{
    PrguseWil, Prguse2Wil, Prguse3Wil, ChrSelWil, Prguse16Wil, Prguse2_16Wil,
    Prguse3_16Wil, ChrSel16Wil, UiWil, Ui1Wil, Ui2Wil, PrguseWis, Prguse2Wis,
    Prguse3Wis, NewopUiPak, Ui3Wil, UinWil, NSelectWil, UiCommonWil,
    NewUi1Pak, NewUi2Pak, NewUi3Pak, NewUi4Pak, NewUi5Pak, MobilePak
}

public enum AlignEx { None, Top, Bottom, Left, Right, Client, TopLeft, TopRight, BottomLeft, BottomRight }
public enum ImageBlendMode { Opaque = 2, SourceAlphaColor }

/// <summary>Texture facade understood by image forms, status balls, and the bottom bar.</summary>
public interface IGameTexture
{
    int Width { get; }
    int Height { get; }
    Rectangle ClientRectangle { get; }
    Rectangle ClientRect { get; }
    object? NativeHandle { get; }
    bool IsOpaqueAt(int x, int y);
}

/// <summary>One cache contract shared by all controls; unsupported queries may return null.</summary>
public interface IGameImages
{
    IGameTexture? this[int index] { get; }
    IGameTexture? GetCachedImage(int index, out int offsetX, out int offsetY)
    {
        offsetX = 0;
        offsetY = 0;
        return this[index];
    }
    void GetCachedImageSize(int index, out Size size, out Point offset)
    {
        IGameTexture? image = GetCachedImage(index, out int x, out int y);
        size = image is null ? Size.Empty : new Size(image.Width, image.Height);
        offset = new Point(x, y);
    }
    IGameTexture? GetImage(int index) => this[index];
}

/// <summary>Common renderer bridge. Legacy image-form calls use integer blend IDs.</summary>
public interface IGameCanvas
{
    int BlendDefault { get; }
    int BlendSrcAlphaColor { get; }
    void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode);
    void Draw(int x, int y, IGameTexture texture, int blendMode);
    void StretchDraw(Rectangle destination, Rectangle source, IGameTexture texture, int blendMode);
    void FillRectAlpha(Rectangle rectangle, int color, byte alpha);
    void FrameRect(Rectangle rectangle, int color);

    // Bottom-bar controls preserve their color and clip arguments rather than flattening them.
    void Draw(int x, int y, IGameTexture texture, ImageBlendMode blend);
    void Draw(int x, int y, Rectangle source, IGameTexture texture, ImageBlendMode blend);
    void Draw(int x, int y, IGameTexture texture) => Draw(x, y, texture, ImageBlendMode.Opaque);
    void Draw(int x, int y, Rectangle source, IGameTexture texture) =>
        Draw(x, y, source, texture, ImageBlendMode.Opaque);
    void FillRectAlpha(Rectangle rectangle, Color color, byte alpha);
    void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, Color color);
}

public delegate void GetImageHandler(object sender, ImageType type, ref IGameImages? image);

/// <summary>Concrete adapter texture convenient for tests and managed resource loaders.</summary>
public sealed class GameTexture : IGameTexture
{
    public GameTexture(int width, int height, Rectangle? clientRectangle = null, object? nativeHandle = null,
        Func<int, int, bool>? opaqueAt = null)
    {
        Width = width;
        Height = height;
        ClientRectangle = clientRectangle ?? new Rectangle(0, 0, width, height);
        NativeHandle = nativeHandle;
        _opaqueAt = opaqueAt;
    }

    private readonly Func<int, int, bool>? _opaqueAt;
    public int Width { get; }
    public int Height { get; }
    public Rectangle ClientRectangle { get; }
    public Rectangle ClientRect => ClientRectangle;
    public object? NativeHandle { get; }
    public bool IsOpaqueAt(int x, int y) => _opaqueAt?.Invoke(x, y) ?? true;
}

public interface IMessagePump
{
    bool IsTerminated { get; }
    void ProcessPendingMessages();
    void SetModalForm(DxImageForm? form);
    /// <summary>Removes a hidden image form from the engine's modal-form ordering.</summary>
    void DeleteModalForm(DxImageForm form);
}
