using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

public interface IGameCanvas { }

public abstract class DxControl
{
    public static IGameCanvas? Canvas { get; set; }
    public bool AutoSize { get; set; }
    public bool Floating { get; set; }
    public bool Designing { get; set; }
    public bool Enabled { get; set; } = true;
    public int Width { get; set; }
    public int Height { get; set; }
    public Rectangle VirtualRect { get; set; }
    public Rectangle VisibleRect { get; set; }
    public Action? PaintHook { get; set; }
    protected void DoPaint() => PaintHook?.Invoke();
    public virtual bool InRange(int x, int y) => false;
    public virtual void Paint() { }
}
