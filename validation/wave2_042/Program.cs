using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

var host = new TestHost();
var root = new DxControlBehavior(host, new Rectangle(0, 0, 100, 100));
var parent = new DxControlBehavior(host, new Rectangle(10, 12, 30, 30), root);
var child = new DxControlBehavior(host, new Rectangle(4, 5, 20, 20), parent);
Equal(new Rectangle(14, 17, 20, 20), child.VirtualRect, "nested virtual rectangle");
Equal(new Rectangle(14, 17, 20, 20), child.VisibleRect, "visible rectangle");
Check(child.InRange(14, 17), "left/top hit included");
Check(!child.InRange(34, 17), "right edge exclusive");
Check(!child.InRange(14, 37), "bottom edge exclusive");

var clippedParent = new DxControlBehavior(host, new Rectangle(90, 90, 10, 10), root);
var clippedChild = new DxControlBehavior(host, new Rectangle(5, 5, 15, 15), clippedParent);
Equal(new Rectangle(95, 95, 5, 5), clippedChild.VisibleRect, "ancestor clipping");

// Delphi ShortRect preserves the calculated max/min edges for disjoint rectangles;
// System.Drawing.Rectangle.Intersect instead canonicalizes empty intersections to 0,0,0,0.
var separatedParent = new DxControlBehavior(host, new Rectangle(0, 0, 10, 10));
var separatedChild = new DxControlBehavior(host, new Rectangle(20, 30, 5, 7), separatedParent);
Equal(new Rectangle(20, 30, -10, -20), separatedChild.VisibleRect,
    "disjoint visible rectangle keeps Delphi ShortRect edge coordinates");

// Alpha is tested in virtual-rectangle coordinates after selecting the first nonnegative face.
var imageHit = new DxControlBehavior(host, new Rectangle(20, 20, 8, 8), root)
{
    ImageUp = -1,
    ImageHot = 7,
    ImageDown = 8,
    Transparent = true
};
host.Texture = new DxControlHitTexture(8, 8);
host.AlphaResult = false;
Check(!imageHit.InRange(23, 24), "alpha false excludes point");
Equal(7, host.LastImageIndex, "hot face selected before down");
Equal((3, 4), host.LastAlphaPoint, "alpha point is local");
imageHit.OnInRealArea = (_, x, y, _) => x == 3 && y == 4;
Check(imageHit.InRange(23, 24), "real-area hook runs after alpha and may override");
Check(!imageHit.InRange(24, 24), "real-area local coordinate");

// A parent remains a candidate when no child hits. If overlapping children hit, Delphi's
// reverse loop overwrites each result, leaving the lowest child index as final priority.
var hitRoot = new DxControlBehavior(host, new Rectangle(0, 0, 50, 50));
var lowerIndex = new DxControlBehavior(host, new Rectangle(5, 5, 20, 20), hitRoot);
var higherIndex = new DxControlBehavior(host, new Rectangle(5, 5, 20, 20), hitRoot);
Equal(lowerIndex, hitRoot.FindActiveControl(7, 7), "lower child index wins overlapping hits");
lowerIndex.Visible = false;
Equal(higherIndex, hitRoot.FindActiveControl(7, 7), "visible overlapping child");
higherIndex.EnableMouse = false;
Equal(hitRoot, hitRoot.FindActiveControl(7, 7), "disabled mouse child ignored, parent retained");
higherIndex.OnFindActiveControl = (_, _, _) => higherIndex;
Equal(higherIndex, higherIndex.FindActiveControl(-1, -1), "custom find callback bypasses standard gates");

// MouseDown is always forwarded; MouseUp is accepted only for left/right and configured flags.
var eventControl = new DxControlBehavior(host, new Rectangle(0, 0, 10, 10));
int downCalls = 0, upCalls = 0, clickCalls = 0;
eventControl.OnMouseDown = (_, _, _, _, _) => downCalls++;
eventControl.OnMouseUp = (_, _, _, _, _) => upCalls++;
eventControl.OnClick = (_, _, _) => clickCalls++;
eventControl.MouseDown(DxControlMouseButtons.Middle, 0, 1, 1);
eventControl.MouseUp(DxControlMouseButtons.Middle, 0, 1, 1);
Equal(1, downCalls, "MouseDown forwards all buttons");
Equal(0, upCalls, "MouseUp ignores middle button");
Equal(0, clickCalls, "middle does not click");
eventControl.MouseUp(DxControlMouseButtons.Left, 0, 1, 1);
Equal(1, upCalls, "left MouseUp forwarded");
Equal(1, clickCalls, "left MouseUp clicks");
eventControl.MouseEvents = DxControlMouseButtons.Right;
eventControl.MouseUp(DxControlMouseButtons.Left, 0, 1, 1);
Equal(1, clickCalls, "disabled button flag suppresses click");

// Root-owned hover/capture state sends leave/up to the prior control and enter/move to the new one.
var stateRoot = new DxControlBehavior(host, new Rectangle(0, 0, 50, 50));
var first = new DxControlBehavior(host, new Rectangle(0, 0, 20, 20), stateRoot);
var second = new DxControlBehavior(host, new Rectangle(20, 0, 20, 20), stateRoot);
var transitions = new List<string>();
first.OnMouseEnter = _ => transitions.Add("first-enter");
first.OnMouseLeave = _ => transitions.Add("first-leave");
second.OnMouseEnter = _ => transitions.Add("second-enter");
second.OnMouseLeave = _ => transitions.Add("second-leave");
first.SetMouseMoveed(true);
second.SetMouseMoveed(true);
second.SetMouseDowned(true);
first.SetMouseDowned(true);
Check(ReferenceEquals(stateRoot.MouseDownControl, first), "pressed control replaced");
first.SetMouseDowned(false);
Equal("first-enter,first-leave,second-enter", string.Join(',', transitions), "hover transitions");
Check(host.Invalidations >= 7, "hover/capture transitions request repaint");

var lifecycle = new LifecycleControl(host);
lifecycle.OnHide = _ => lifecycle.Log.Add("hide");
lifecycle.OnShow = _ => lifecycle.Log.Add("show");
lifecycle.Visible = false;
lifecycle.Visible = true;
lifecycle.Enabled = false;
lifecycle.Enabled = true;
Equal("hide,do-hide,do-show,show,disable,enable", string.Join(',', lifecycle.Log), "visibility and enabled hook order");

Console.WriteLine("DxControls state/event/hit checks passed.");

sealed class TestHost : IDxControlBehaviorHost
{
    public DxControlHitTexture? Texture { get; set; }
    public bool AlphaResult { get; set; } = true;
    public int LastImageIndex { get; private set; }
    public (int X, int Y) LastAlphaPoint { get; private set; }
    public int Invalidations { get; private set; }

    public bool TryGetHitTexture(DxControlBehavior control, int imageIndex, out DxControlHitTexture texture)
    {
        LastImageIndex = imageIndex;
        texture = Texture ?? default;
        return Texture.HasValue;
    }

    public bool CheckTextureAlpha(DxControlBehavior control, DxControlHitTexture texture, int localX, int localY)
    {
        LastAlphaPoint = (localX, localY);
        return AlphaResult;
    }

    public void Invalidate(DxControlBehavior control) => Invalidations++;
}

sealed class LifecycleControl(IDxControlBehaviorHost host) : DxControlBehavior(host, new Rectangle(0, 0, 1, 1))
{
    public List<string> Log { get; } = new();
    protected override void DoShow() => Log.Add("do-show");
    protected override void DoHide() => Log.Add("do-hide");
    protected override void DoEnable() => Log.Add("enable");
    protected override void DoDisable() => Log.Add("disable");
}
