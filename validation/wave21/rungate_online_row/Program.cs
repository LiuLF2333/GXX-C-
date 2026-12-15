using System.Globalization;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

CultureInfo original = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    var row = RunGateOnlineRowPolicy.Project(new RunGateOnlineRowInput(
        17, "192.0.2.1", 1234, "acct", "Hero", "MAC", "v1", 1536,
        2, 9, 4, 1000, 3, 8), 3500);
    Check(row.ContextId == 17 && row.SubItems.Length == 10, "row shape differs");
    Check(row.SubItems[0] == "192.0.2.1" && row.SubItems[1] == "1234" && row.SubItems[2] == "acct" && row.SubItems[3] == "Hero", "identity columns differ");
    Check(row.SubItems[6] == "1.50KB" && row.SubItems[7] == "2/9" && row.SubItems[8] == "4", "formatted columns differ");
    Check(row.SubItems[9] == "3/8", "fresh response-file progress missing");

    var stale = RunGateOnlineRowPolicy.Project(new RunGateOnlineRowInput(
        1, "", 0, "", "", "", "", -1, 0, 0, null, 0, 8, 9), 3001);
    Check(stale.SubItems[6] == "-1B" && stale.SubItems[8] == "" && stale.SubItems[9] == "", "negative/stale fall-through differs");
    Check(RunGateOnlineRowPolicy.TickDiff(uint.MaxValue - 2, 2) == 4, "tick wrap differs");

    string pas = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../../RunGate-NewIOCP2/uFrmMain.pas"));
    string text = File.ReadAllText(pas);
    Check(text.Contains("Item.SubItems[6] := GetSizeString(Context.RecvBytesSize)") && text.Contains("Item.SubItems[9] := ''"), "Delphi row source anchors missing");
    Console.WriteLine("RunGate online row checks passed.");
}
finally
{
    CultureInfo.CurrentCulture = original;
}
