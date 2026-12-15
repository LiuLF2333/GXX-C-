using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost();
var handler = new TfrmGUIChatTopButtonNoMoveHandler(host);

Check(!host.ResourcesChanged, "test begins with shared dirty flag clear");
handler.chkChatTopButtonNoMoveClick(sender: new object());
Check(host.ResourcesChanged, "click sets shared dirty flag");

handler.chkChatTopButtonNoMoveClick(sender: null);
Check(host.ResourcesChanged, "sender is not inspected and setting true is idempotent");

Console.WriteLine("MakeGameLogin fragment 029 checks passed.");

sealed class TestHost : IGuiResourceChangeHost
{
    public bool ResourcesChanged { get; set; }
}
