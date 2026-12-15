using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost { RootHeight = 220 };
var renderer = new TestRenderer();
using var menu = new TDxPopupMenu(host, renderer);
Check(menu.Width == 150 && menu.Height == 200 && menu.ItemHeight == 20 && menu.ItemIndex == -1,
    "default dimensions and selection");
Check(menu.BackgroundColor == 0xFFFFFF && menu.Alpha == 255 && menu.DrawBorder, "default visual state");

int changes = 0;
menu.Items.Changed += () => changes++;
menu.AddStrings(new[] { ("Open", (object?)1), ("-", (object?)null), ("Disabled?", (object?)2) });
Check(menu.Items.Count == 3 && changes == 1, "AddStrings update batching");
Check(menu.Items.Enabled(0) && !menu.Items.Enabled(1) && menu.Items.Visible(2), "dash separator starts disabled and items visible");
menu.Items.SetEnabled(2, false);
menu.Items.SetVisible(2, false);
menu.Items.SetChecked(0, true);
Check(changes == 1 && menu.ItemCount == 2, "metadata setters do not signal TStringList change");
Check(menu.Height == 66, "metadata field changes do not invoke TStringList.OnChange height calculation");

menu.ItemHeight = 4;
Check(menu.ItemHeight == 12, "item height is clamped to current font height");
menu.ItemHeight = 18;
Check(menu.Height == 66, "item-height assignment does not resize until item list changes");
menu.Items.AddObject("Tail");
Check(menu.Height == 60, "list change recomputes height from visible items and item height");
menu.Items.Delete(menu.Items.Count - 1);
Check(menu.Height == 42, "delete recomputes height after item-height change");

// Show resizes, focuses, fronts, and makes this the root active menu.
menu.Left = 10;
menu.Top = 190;
menu.Show();
Check(menu.Visible && menu.Height == 42 && host.ActiveMenu == menu, "show and resize");
Check(host.BringCount == 1 && host.FocusCount == 1, "show focus choreography");

// Mouse row selection indexes only visible rows. Selected row has hover state.
menu.VisibleRect = new Rectangle(10, 190, 150, 42);
menu.VirtualRect = new Rectangle(10, 190, 150, 42);
menu.MouseMove(0, 11, 194); // visible row 0 (Open)
Check(menu.ItemIndex == 0, "mouse selects first visible row");
var plan = menu.BuildPaintPlan();
Check(plan.Any(c => c.Kind == DxPopupMenuDrawKind.ItemSelection && c.VisibleIndex == 0), "selected row highlight");
Check(plan.Any(c => c.Kind == DxPopupMenuDrawKind.Separator), "separator drawn as one-pixel rule");
Check(!plan.Any(c => c.Kind == DxPopupMenuDrawKind.ItemText && c.Text == "Disabled?"), "invisible item omitted");
Check(plan.Any(c => c.Kind == DxPopupMenuDrawKind.ItemText && c.Text == "Open" && c.Color == menu.ItemColor.HotColor && c.Bold), "selected enabled item uses hot font style");

// Click closes and returns focus to the owner menu if there is one, then forwards coordinates.
int clicks = 0, clickX = -1, clickY = -1;
menu.OnClick += (_, x, y) => { clicks++; clickX = x; clickY = y; };
menu.Click(17, 199);
Check(!menu.Visible && host.ActiveMenu is null && host.PopupFocusCount == 1, "click closes menu and returns owner focus");
Check(clicks == 1 && clickX == 17 && clickY == 199, "click event receives coordinates");

// Disabled rows remain selectable/highlightable, but cannot close the menu on click.
menu.Items.SetVisible(2, true);
menu.Show();
menu.MouseMove(0, 12, 194 + 18); // visible row 1 is the dash separator
Check(menu.ItemIndex == 1, "separator occupies a selectable row index like source");
menu.Click(1, 1);
Check(menu.Visible, "disabled separator row does not close popup");

// There are no source arrow-key selection overrides: key handlers only forward/mutate their argument.
int keyEvents = 0;
menu.OnKeyDown += (TDxPopupMenu sender, ref ushort key, uint shift) => { keyEvents++; key = 42; };
ushort keyCode = 38;
int selectedBeforeKey = menu.ItemIndex;
menu.KeyDown(ref keyCode, 0);
Check(keyEvents == 1 && keyCode == 42 && menu.ItemIndex == selectedBeforeKey, "keys forwarded without built-in navigation");
char keyChar = 'x';
menu.OnKeyPress += (TDxPopupMenu sender, ref char key) => key = char.ToUpperInvariant(key);
menu.KeyPress(ref keyChar);
Check(keyChar == 'X', "keypress handler can mutate character");

// Hide from child popup notifies owner; active menu clearing occurs on hide.
var childHost = new TestHost { OwnerIsPopupMenu = true };
using var child = new TDxPopupMenu(childHost, renderer);
child.Show();
child.Hide();
Check(childHost.OwnerVisibleCalls.SequenceEqual(new[] { false }), "child popup hide closes popup owner");

Console.WriteLine("DxPopupMenu behavior checks passed.");

sealed class TestHost : IDxPopupMenuHost
{
    public bool Designing { get; set; }
    public int CurrentFontHeight { get; set; } = 12;
    public int RootHeight { get; set; }
    public bool HasPopupMenu { get; set; } = true;
    public bool OwnerIsPopupMenu { get; set; }
    public TDxPopupMenu? ActiveMenu { get; private set; }
    public int BringCount { get; private set; }
    public int FocusCount { get; private set; }
    public int PopupFocusCount { get; private set; }
    public List<bool> OwnerVisibleCalls { get; } = new();
    public void BringToFront() => BringCount++;
    public void SetFocus() => FocusCount++;
    public void FocusPopupMenu() => PopupFocusCount++;
    public void SetActiveMenu(TDxPopupMenu? menu) => ActiveMenu = menu;
    public void ClearActiveMenu(TDxPopupMenu menu) { if (ReferenceEquals(ActiveMenu, menu)) ActiveMenu = null; }
    public void SetOwnerVisible(bool visible) => OwnerVisibleCalls.Add(visible);
    public void PaintVisibleChildren() { }
}

sealed class TestRenderer : IDxPopupMenuRenderer
{
    public bool Enabled { get; set; } = true;
    public bool MouseDowned { get; set; }
    public bool MouseMoveed { get; set; }
    public List<DxPopupMenuDrawCommand> Draws { get; } = new();
    public bool HasFont(DxPopupMenuTextState state) => true;
    public Size MeasureText(DxPopupMenuTextState state, string text) => new(text.Length * 8, 16);
    public int TextHeight(DxPopupMenuTextState state, string sample) => 16;
    public void BeforePaint() { }
    public void Draw(DxPopupMenuDrawCommand command, Rectangle virtualRect, Rectangle visibleRect) => Draws.Add(command);
}
