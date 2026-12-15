using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeConfigPageHost(pageCount: 5, activePageIndex: 2);
var sender = new object();
TFrmMain_btnPriorClick.Handle(sender, host);
Require(host.RefreshCount == 1, "the handler forwards exactly once");
Require(host.ActivePageIndex == 2 && host.PageCount == 5, "the fragment does not change page index or boundaries");
Require(host.Events.SequenceEqual(new[] { "UpdateConfigPage" }), "the only observable event is the ordered refresh call");

host.ActivePageIndex = 0;
TFrmMain_btnPriorClick.Handle(null, host);
Require(host.RefreshCount == 2 && host.ActivePageIndex == 0, "first-page boundary remains owned by the refresh host");
Require(host.Events.SequenceEqual(new[] { "UpdateConfigPage", "UpdateConfigPage" }), "sender is ignored and refresh order is preserved");

bool rejectedNullHost = false;
try { TFrmMain_btnPriorClick.Handle(sender, null!); }
catch (ArgumentNullException) { rejectedNullHost = true; }
Require(rejectedNullHost, "a missing UI adapter is rejected");

Console.WriteLine("TFrmMain.btnPriorClick forwarding and page-state checks passed.");

sealed class FakeConfigPageHost(int pageCount, int activePageIndex) : IConfigPageRefreshHost
{
    public int PageCount { get; } = pageCount;
    public int ActivePageIndex { get; set; } = activePageIndex;
    public int RefreshCount { get; private set; }
    public List<string> Events { get; } = [];

    public void UpdateConfigPage()
    {
        Events.Add("UpdateConfigPage");
        RefreshCount++;
    }
}
