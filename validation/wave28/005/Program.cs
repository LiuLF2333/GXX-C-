using GameOfGeeM2.CSharp.ClientHge.DxComponent.Magnetic;

var host = new Host();
using var magnetic = new TMagnetic(host);
Check(magnetic.AddWindow(1, 0), "register parent");

var moving = new MagneticMessage { Rectangle = new MagneticRect(10, 10, 30, 30) };
magnetic.WindowProc(1, MagneticMessages.WmEnterSizeMove, ref moving, out _);
host.Cursor = new MagneticPoint(11, 11);
moving.Rectangle = new MagneticRect(10, 10, 30, 30);
magnetic.WindowProc(1, MagneticMessages.WmMoving, ref moving, out _);

Check(host.DeferCalls == 1, "Delphi always ends the deferred-position batch");
Check(host.LastPositions is { Count: 0 }, "empty child set reaches the host as an empty batch");
Console.WriteLine("Magnetic empty deferred-position lifecycle check passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Host : IMagneticWindowHost
{
    public MagneticPoint Cursor { get; set; }
    public int DeferCalls { get; private set; }
    public IReadOnlyList<MagneticWindowPosition>? LastPositions { get; private set; }
    public bool IsWindow(nint handle) => handle == 1;
    public bool IsWindowVisible(nint handle) => handle == 1;
    public bool IsZoomed(nint handle) => false;
    public MagneticRect GetWindowRect(nint handle) => new(10, 10, 30, 30);
    public MagneticRect GetWorkArea() => new(0, 0, 100, 100);
    public MagneticPoint GetCursorPosition() => Cursor;
    public void DeferWindowPositions(IReadOnlyList<MagneticWindowPosition> positions)
    {
        DeferCalls++;
        LastPositions = positions.ToArray();
    }
}
