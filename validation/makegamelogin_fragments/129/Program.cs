using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var owner = new object();
var disabledHost = new TestHost { StyleEnabled = false };
var disabledControl = new TCheckBoxConstructor(disabledHost);
disabledControl.Create(owner);
Check(disabledHost.Calls.SequenceEqual(["theme.enabled", "inherited.create"]), "disabled styles call inherited constructor only after style query");
Check(ReferenceEquals(disabledHost.Owner, owner) && ReferenceEquals(disabledHost.Control, disabledControl), "owner/control passed to inherited constructor");
Check(disabledHost.Canvas is null, "disabled style path does not create canvas");

var enabledHost = new TestHost { StyleEnabled = true, Caption = "Recovery" };
var enabledControl = new TCheckBoxConstructor(enabledHost);
enabledHost.Font = new object();
enabledControl.Create(owner);
Check(enabledHost.Calls.SequenceEqual([
    "theme.enabled", "inherited.create", "canvas.create", "canvas.control", "control.font", "canvas.font",
    "canvas.handle", "gdi.set-bk-mode:1", "control.caption", "canvas.textout:16:3:Recovery", "canvas.dispose"
]), "enabled style initialization and drawing order");
Check(ReferenceEquals(enabledHost.Canvas!.Control, enabledControl), "canvas is bound to the created checkbox");
Check(ReferenceEquals(enabledHost.Canvas.Font, enabledHost.Font), "canvas receives the checkbox font");
Check(enabledHost.Canvas.TextCoordinates == (16, 3) && enabledHost.Canvas.Text == "Recovery", "caption is painted at the recovered coordinates");
Check(enabledHost.Canvas.IsDisposed, "temporary canvas is freed after drawing");

var failingHost = new TestHost { StyleEnabled = true, ThrowOnText = true };
var failingControl = new TCheckBoxConstructor(failingHost);
bool threw = false;
try { failingControl.Create(owner); }
catch (InvalidOperationException) { threw = true; }
Check(threw, "canvas draw exception propagates");
Check(failingHost.Canvas is { IsDisposed: true }, "canvas is released when drawing throws");
Check(failingHost.Calls[^1] == "canvas.dispose", "finally releases canvas after the failing draw");

Console.WriteLine("MakeGameLogin fragment 129 constructor checks passed.");

sealed class TestHost : ICheckBoxConstructionHost
{
    public bool StyleEnabled { get; init; }
    public bool StyleServicesEnabled { get { Calls.Add("theme.enabled"); return StyleEnabled; } }
    public object? Owner { get; private set; }
    public object? Control { get; private set; }
    public object? Font { get; set; }
    public string Caption { get; init; } = string.Empty;
    public bool ThrowOnText { get; init; }
    public List<string> Calls { get; } = [];
    public TestCanvas? Canvas { get; private set; }

    public void InheritedCreate(object? owner, object control)
    {
        Calls.Add("inherited.create");
        Owner = owner;
        Control = control;
    }

    public ICheckBoxConstructionCanvas CreateControlCanvas()
    {
        Calls.Add("canvas.create");
        Canvas = new TestCanvas(this);
        return Canvas;
    }

    public object? GetControlFont(object control)
    {
        Assert(ReferenceEquals(control, Control), "font is read from the inherited-created control");
        Calls.Add("control.font");
        return Font;
    }

    public string GetControlCaption(object control)
    {
        Assert(ReferenceEquals(control, Control), "caption is read from the inherited-created control");
        Calls.Add("control.caption");
        return Caption;
    }

    public int SetBackgroundMode(nint deviceContext, int mode)
    {
        Assert(deviceContext == 123 && mode == TCheckBoxConstructor.TransparentBackgroundMode, "GDI receives canvas handle and TRANSPARENT mode");
        Calls.Add($"gdi.set-bk-mode:{mode}");
        return 2; // previous background mode; Delphi drops the return value.
    }

    public sealed class TestCanvas(TestHost owner) : ICheckBoxConstructionCanvas
    {
        public object? Control { get; set; }
        public object? Font { get; set; }
        public nint Handle { get { owner.Calls.Add("canvas.handle"); return 123; } }
        public bool IsDisposed { get; private set; }
        public string? Text { get; private set; }
        public (int X, int Y) TextCoordinates { get; private set; }

        object? ICheckBoxConstructionCanvas.Control
        {
            get => Control;
            set { Control = value; owner.Calls.Add("canvas.control"); }
        }

        object? ICheckBoxConstructionCanvas.Font
        {
            get => Font;
            set { Font = value; owner.Calls.Add("canvas.font"); }
        }

        public void TextOut(int x, int y, string text)
        {
            owner.Calls.Add($"canvas.textout:{x}:{y}:{text}");
            if (owner.ThrowOnText) throw new InvalidOperationException("synthetic TextOut failure");
            TextCoordinates = (x, y);
            Text = text;
        }

        public void Dispose()
        {
            IsDisposed = true;
            owner.Calls.Add("canvas.dispose");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
