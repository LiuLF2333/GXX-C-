using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

public enum ImageType { PrguseWil }
public enum ProgressValueType : byte { None, ValueAndMax, Value, Percentage }
public interface IGameTexture { int Width { get; } int Height { get; } }
public interface IGameImages { IGameTexture? this[int index] { get; } }
public interface IGameCanvas
{
    int BlendDefault { get; }
    void Draw(int x, int y, Rectangle source, IGameTexture texture, int blendMode);
}
public delegate void GetImageHandler(object sender, ImageType type, ref IGameImages? image);
