using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var handler = new TFrmMainLbl3MouseLeave();
var target = new LabelTarget(LabelFontStyle.Underline | LabelFontStyle.Bold | LabelFontStyle.Italic);
handler.Handle(target);
Assert(target.ReadCount == 1 && target.WriteCount == 1, "one style read-modify-write");
Assert(target.CurrentStyle == (LabelFontStyle.Bold | LabelFontStyle.Italic), "remove underline and preserve other font styles");

var plain = new LabelTarget(LabelFontStyle.Regular);
handler.Handle(plain);
Assert(plain.ReadCount == 1 && plain.WriteCount == 1, "setter still runs if underline was absent");
Assert(plain.CurrentStyle == LabelFontStyle.Regular, "no underline remains clear");

var all = new LabelTarget(LabelFontStyle.Underline | LabelFontStyle.Bold | LabelFontStyle.Strikeout);
handler.Handle(all);
Assert(all.CurrentStyle == (LabelFontStyle.Bold | LabelFontStyle.Strikeout), "unrelated flags remain unchanged");

try
{
    handler.Handle(new object());
    throw new InvalidOperationException("non-label sender must fail the Delphi-style cast");
}
catch (InvalidCastException)
{
    // expected
}

Console.WriteLine("MakeGameLogin fragment 089 hover-leave checks passed.");

sealed class LabelTarget(LabelFontStyle initial) : ILabelFontStyleTarget
{
    private LabelFontStyle _fontStyle = initial;
    public LabelFontStyle CurrentStyle => _fontStyle;
    public int ReadCount { get; private set; }
    public int WriteCount { get; private set; }

    public LabelFontStyle FontStyle
    {
        get { ReadCount++; return _fontStyle; }
        set { WriteCount++; _fontStyle = value; }
    }
}
