using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var requests = new[]
{
    new RunGateRemoteUpdateRequest(RunGateRemoteUpdateKind.BlackIp, "deny", 100, 1, true),
    new RunGateRemoteUpdateRequest(RunGateRemoteUpdateKind.WhiteIp, "white", 100, 1, true),
    new RunGateRemoteUpdateRequest(RunGateRemoteUpdateKind.DenyMac, "mac", 100, 1, true),
    new RunGateRemoteUpdateRequest(RunGateRemoteUpdateKind.AntiPlug, "anti", 100, 1, true, false),
    new RunGateRemoteUpdateRequest(RunGateRemoteUpdateKind.AntiPlug, "", 100, 0, true),
    new RunGateRemoteUpdateRequest(RunGateRemoteUpdateKind.BlackIp, "busy", 0, 0, false),
};
var actions = RunGateRemoteUpdateSchedulePolicy.Evaluate(requests, 60_100);
Check(actions.Count == 4, "sleeping workers should follow Delphi URL guards");
Check(actions[0].Kind == RunGateRemoteUpdateKind.BlackIp && actions[1].Kind == RunGateRemoteUpdateKind.WhiteIp && actions[2].Kind == RunGateRemoteUpdateKind.DenyMac,
    "timer order differs from Delphi");
Check(actions[3].Kind == RunGateRemoteUpdateKind.AntiPlug,
    "AntiPlug timer must trigger without a prevalidated config URL");
Check(actions.All(x => x.NextTick == 60_100), "due workers must write current tick before signalling");
Check(RunGateRemoteUpdateSchedulePolicy.TickDiff(uint.MaxValue - 5, 3) == 8, "tick wrap arithmetic differs");
var nullUrl = RunGateRemoteUpdateSchedulePolicy.Evaluate(
    new[] { new RunGateRemoteUpdateRequest(RunGateRemoteUpdateKind.AntiPlug, null!, 1, 1, true) }, 60_001);
Check(nullUrl.Count == 1, "AntiPlug null URL should still wake the downloader");
var immediate = RunGateRemoteUpdateSchedulePolicy.Evaluate(
    new[] { new RunGateRemoteUpdateRequest(RunGateRemoteUpdateKind.BlackIp, "x", 9, 0, true) }, 9);
Check(immediate.Count == 1, "zero interval should be immediately due");

string pas = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../../RunGate-NewIOCP2/uFrmMain.pas"));
// The source anchors protect the extraction from silently changing timer order/guards.
string text = File.ReadAllText(pas);
Check(text.Contains("FRemoteBlackIPDown.Sleeping") && text.Contains("FRemoteWhiteIPDown.Sleeping") &&
      text.Contains("FRemoteDenyMACDown.Sleeping") && text.Contains("FAntiPlugDown.Sleeping"), "Delphi sleeping guards missing");
Check(text.IndexOf("FRemoteBlackIPDown.TriggerEvent", StringComparison.Ordinal) <
      text.IndexOf("FRemoteWhiteIPDown.TriggerEvent", StringComparison.Ordinal) &&
      text.IndexOf("FRemoteWhiteIPDown.TriggerEvent", StringComparison.Ordinal) <
      text.IndexOf("FRemoteDenyMACDown.TriggerEvent", StringComparison.Ordinal), "Delphi trigger order changed");
Console.WriteLine("RunGate remote update schedule checks passed.");
