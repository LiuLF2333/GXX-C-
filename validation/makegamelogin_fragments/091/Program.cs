using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

// Normal page sequence: page 0 has no previous page; the final page switches
// the next caption. The refresh order must remain prior-enabled, then caption.
CheckPage(0, 3, false, TFrmMain_pgcConfigChange.NextPageCaption);
CheckPage(1, 3, true, TFrmMain_pgcConfigChange.NextPageCaption);
CheckPage(2, 3, true, TFrmMain_pgcConfigChange.GenerateListCaption);

// Preserve the control's raw index for unknown/empty states; do not normalize it.
CheckPage(-1, 3, false, TFrmMain_pgcConfigChange.NextPageCaption);
CheckPage(8, 3, true, TFrmMain_pgcConfigChange.GenerateListCaption);
CheckPage(-1, 0, false, TFrmMain_pgcConfigChange.GenerateListCaption);

try
{
    TFrmMain_pgcConfigChange.Handle(null, null!);
    throw new Exception("null host should fail");
}
catch (ArgumentNullException) { }

Console.WriteLine("MakeGameLogin pgcConfigChange checks passed.");

static void CheckPage(int index, int count, bool expectedPrior, string expectedCaption)
{
    var host = new TestHost(index, count);
    TFrmMain_pgcConfigChange.Handle(null, host);
    if (host.Prior != expectedPrior || host.Caption != expectedCaption)
        throw new Exception($"Unexpected update for index {index} / count {count}.");
    if (!host.Events.SequenceEqual(new[] { "prior", "caption" }))
        throw new Exception("Refresh operations occurred out of order.");
}

sealed class TestHost(int activePageIndex, int pageCount) : IPgcConfigChangeHost
{
    public int ActivePageIndex { get; } = activePageIndex;
    public int PageCount { get; } = pageCount;
    public bool Prior { get; private set; }
    public string Caption { get; private set; } = string.Empty;
    public List<string> Events { get; } = new();
    public bool PriorEnabled { set { Prior = value; Events.Add("prior"); } }
    public string NextCaption { set { Caption = value; Events.Add("caption"); } }
}
