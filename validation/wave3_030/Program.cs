using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new BehaviorHost();
var parent = new DxControlBehavior(host, new Rectangle(20, 30, 300, 200));
var child = new DxControlBehavior(host, new Rectangle(8, 9, 80, 25), parent);

child.SetAlign(DxControlAlign.Top);
Check(child.ClientRect == new Rectangle(0, 0, 300, 25), "align top covers owner width");
child.SetClientRect(new Rectangle(11, 12, 50, 40));
Check(child.ClientRect == new Rectangle(0, 0, 300, 25), "top alignment constrains later resize");

child.SetAlign(DxControlAlign.Bottom);
Check(child.ClientRect == new Rectangle(0, 175, 300, 25), "align bottom starts at owner bottom");
child.SetAlign(DxControlAlign.Left);
Check(child.ClientRect == new Rectangle(0, 0, 300, 200), "left alignment uses current width and owner height");
child.SetAlign(DxControlAlign.Right);
Check(child.ClientRect == new Rectangle(0, 0, 300, 200), "right alignment retains dimensions and right-anchors");
child.SetAlign(DxControlAlign.Client);
Check(child.ClientRect == new Rectangle(0, 0, 300, 200), "client alignment fills owner");

child.SetAlign(DxControlAlign.None);
child.ClientRect = new Rectangle(10, 20, 60, 40);
child.MoveBy(5, -3);
Check(child.ClientRect == new Rectangle(15, 17, 60, 40), "move by offset");
child.ResizeBy(10, 7);
Check(child.ClientRect == new Rectangle(15, 17, 70, 47), "resize by delta");
child.ApplyConstraint(new Rectangle(20, 10, 70, 40));
Check(child.ClientRect == new Rectangle(20, 17, 65, 33), "constraint clips each edge");

child.Designing = true;
child.SetCenter(true);
Check(child.ClientRect.Location == new Point(20, 17), "designer center toggle does not move runtime control");
child.Designing = false;
child.SetCenter(false);
child.SetCenter(true);
Check(child.ClientRect == new Rectangle(117, 83, 65, 33), "center toggle centers within owner client area");
child.MoveTo(0, 0);
child.WidthCenter();
Check(child.ClientRect.X == 117 && child.ClientRect.Y == 0, "width-center preserves vertical position");
child.HeightCenter();
Check(child.ClientRect.X == 117 && child.ClientRect.Y == 83, "height-center preserves horizontal position");

Check(host.Invalidations > 0, "geometry changes reuse behavior invalidation");
Console.WriteLine("DxControls geometry checks passed.");

sealed class BehaviorHost : IDxControlBehaviorHost
{
    public int Invalidations { get; private set; }
    public void Invalidate(DxControlBehavior control) => Invalidations++;
}
