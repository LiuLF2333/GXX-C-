using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var header = new FakeHost("", "");
TFrmFilesDlg_StringGridPakDrawCell.Execute(header, column: 1, row: 0, new PakGridRect(1, 2, 90, 20));
TFrmFilesDlg_StringGridPakDrawCell.Execute(null!, column: 0, row: -1, new PakGridRect(0, 0, 10, 10));
Check(header.CanvasAccessCount == 0 && header.CellReads.Count == 0, "Rows <= 0 exit without canvas or cell access, regardless of the ignored host.");

var correct = new FakeHost("✓密码正确", "Encrypted.pak") { GridColor = 0x00ABCDEF };
TFrmFilesDlg_StringGridPakDrawCell.Execute(correct, column: 1, row: 2, new PakGridRect(10, 20, 100, 60));
Check(correct.CellReads.SequenceEqual(new[] { (3, 2), (1, 2) }), "Read status column 3 before the displayed cell.");
Check(correct.Canvas.Fills.SequenceEqual(new[] { new PakGridRect(10, 20, 100, 60) }), "Fill the full incoming cell rectangle.");
Check(correct.Canvas.Texts.SequenceEqual(new[] { (new PakGridRect(12, 22, 98, 58), "Encrypted.pak", 0) }), "Inflate the text rectangle inward by two and use default flags.");
Check(correct.Canvas.LastFontColorDuringText == TFrmFilesDlg_StringGridPakDrawCell.ColorPasswordCorrect,
    "A prefixed correct-password status selects raw Delphi $FF0000.");
Check(correct.Canvas.BrushStyle == 7 && correct.Canvas.BrushColor == 0x00112233 && correct.Canvas.FontColor == 0x00445566,
    "Brush and font state are restored after drawing.");
Check(correct.Canvas.BrushStyleDuringFill == 0 && correct.Canvas.BrushColorDuringFill == correct.GridColor,
    "Fill uses bsClear and the grid background color in source order.");

AssertStatusColor("prefix ×密码错误！！ suffix", TFrmFilesDlg_StringGridPakDrawCell.ColorPasswordWrong);
AssertStatusColor("文件不存在: ignored path", TFrmFilesDlg_StringGridPakDrawCell.ColorFileMissing);
AssertStatusColor("password correct", 0);
AssertStatusColor("密码错误", TFrmFilesDlg_StringGridPakDrawCell.ColorPasswordWrong);

var priority = new FakeHost("密码错误; 文件不存在; 密码正确", "x");
TFrmFilesDlg_StringGridPakDrawCell.Execute(priority, 2, 1, new PakGridRect(0, 0, 20, 20));
Check(priority.Canvas.LastFontColorDuringText == TFrmFilesDlg_StringGridPakDrawCell.ColorPasswordCorrect,
    "Password-correct check has first priority, before wrong and missing.");

var drawFailure = new FakeHost("密码错误", "x") { ThrowOnTextDraw = true };
Throws<InvalidOperationException>(() => TFrmFilesDlg_StringGridPakDrawCell.Execute(drawFailure, 0, 1, new PakGridRect(0, 0, 20, 20)),
    "A TextRect failure propagates.");
Check(drawFailure.Canvas.BrushStyle == 0 && drawFailure.Canvas.BrushColor == drawFailure.GridColor &&
      drawFailure.Canvas.FontColor == TFrmFilesDlg_StringGridPakDrawCell.ColorPasswordWrong,
    "Source has no finally block: a draw exception leaves the intermediate canvas state.");

Console.WriteLine("Fragment 014 StringGridPakDrawCell behavior checks passed.");

static void AssertStatusColor(string status, int expected)
{
    var host = new FakeHost(status, "display");
    TFrmFilesDlg_StringGridPakDrawCell.Execute(host, 2, 3, new PakGridRect(2, 4, 30, 40));
    Check(host.Canvas.LastFontColorDuringText == expected, $"Status '{status}' color mapping.");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class FakeHost : IStringGridPakDrawHost
{
    private readonly string _status;
    private readonly string _cell;
    public FakeHost(string status, string cell)
    {
        _status = status;
        _cell = cell;
        Canvas.thisOwner = this;
    }

    public int GridColor { get; init; } = 0x0000A0B0;
    public int CanvasAccessCount { get; private set; }
    public List<(int Column, int Row)> CellReads { get; } = new();
    public bool ThrowOnTextDraw { get; init; }
    public FakeCanvas Canvas { get; } = new();

    IPakGridCanvas IStringGridPakDrawHost.Canvas
    {
        get { CanvasAccessCount++; return Canvas; }
    }

    int IStringGridPakDrawHost.Color => GridColor;

    string IStringGridPakDrawHost.GetCell(int column, int row)
    {
        CellReads.Add((column, row));
        return column == 3 ? _status : _cell;
    }
}

sealed class FakeCanvas : IPakGridCanvas
{
    public int BrushStyle { get; set; } = 7;
    public int BrushColor { get; set; } = 0x00112233;
    public int FontColor { get; set; } = 0x00445566;
    public int BrushStyleDuringFill { get; private set; } = -1;
    public int BrushColorDuringFill { get; private set; } = -1;
    public int LastFontColorDuringText { get; private set; } = -1;
    public List<PakGridRect> Fills { get; } = new();
    public List<(PakGridRect Rect, string Text, int Flags)> Texts { get; } = new();

    public void FillRect(PakGridRect rect)
    {
        BrushStyleDuringFill = BrushStyle;
        BrushColorDuringFill = BrushColor;
        Fills.Add(rect);
    }

    public void TextRect(PakGridRect rect, string text, int textFormatFlags)
    {
        LastFontColorDuringText = FontColor;
        if (thisOwner?.ThrowOnTextDraw == true) throw new InvalidOperationException("synthetic draw failure");
        Texts.Add((rect, text, textFormatFlags));
    }

    public FakeHost? thisOwner;
}
