using GameOfGeeM2.CSharp.M2Engine;

var runtime = new ThrowOnOverlapRuntime();
var boxes = new BoxList(new BoxStorageOptions(Path.GetTempPath(), Path.Combine(Path.GetTempPath(), "unused-box-list")), runtime);
var box = new TreasureBox(source: 0) { Settings = new BoxSet { Gold = 123, GameGold = 456 } };
box.Give.Add(new BoxItem("Potion", 3));
boxes.Add(box);

var clientItem = new BoxClientItem();
BoxSet returned = boxes.GetBoxItem(0, category: 0, makeIndex: 99, ref clientItem);

Check(returned.Gold == 123 && returned.GameGold == 456,
    "Delphi preserves the already-assigned BoxSet result when a later item operation throws");
Check(clientItem.MakeIndex == 99 && clientItem.Standard.Name == "Potion" && clientItem.Standard.Price == 3 &&
      clientItem.DuraMax == 81 && clientItem.Dura == 0,
    "client item mutations completed before the exception remain visible");
Check(runtime.LoggedMessages.SequenceEqual(new[] { "[Exception] TBoxsList:GetBoxsItem" }),
    "the exception is logged through the same runtime path");

Console.WriteLine("Boxs exception result-preservation checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class ThrowOnOverlapRuntime : IBoxRuntime
{
    public string CreditPointName => "声望";
    public string GameDiamondName => "金刚石";
    public List<string> LoggedMessages { get; } = new();

    public int NextRandom(int exclusiveUpperBound) => 0;

    public bool TryGetStandardItem(string itemName, out BoxStandardItem item)
    {
        item = new BoxStandardItem { Name = itemName, DuraMax = 81 };
        return true;
    }

    public bool IsOverlapItem(in BoxStandardItem item) => throw new InvalidOperationException("synthetic overlap failure");

    public void Log(string message) => LoggedMessages.Add(message);
}
