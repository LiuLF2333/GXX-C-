using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var both = RunGateAntiPlugDownloadFinishedPolicy.BuildPlan(true, true, true, true, true, true);
Check(both.SequenceEqual(new[]
{
    RunGateAntiPlugAction.UnloadRunGatePlugin,
    RunGateAntiPlugAction.SaveRunGatePlugin,
    RunGateAntiPlugAction.ReloadRunGatePlugin,
    RunGateAntiPlugAction.ReloadClientPlugin
}), "successful RunGate/client update ordering differs");

var clientOnly = RunGateAntiPlugDownloadFinishedPolicy.BuildPlan(true, false, true, true, false, true);
Check(clientOnly.SequenceEqual(new[] { RunGateAntiPlugAction.SendClientPluginUnload, RunGateAntiPlugAction.ReloadClientPlugin }),
    "client-only update must notify online clients before reload");

var failedUnload = RunGateAntiPlugDownloadFinishedPolicy.BuildPlan(true, true, true, true, false, true);
Check(failedUnload.SequenceEqual(new[]
{
    RunGateAntiPlugAction.UnloadRunGatePlugin,
    RunGateAntiPlugAction.SaveRunGatePlugin,
    RunGateAntiPlugAction.SendClientPluginUnload,
    RunGateAntiPlugAction.ReloadClientPlugin
}), "failed RunGate unload fallback differs");

var missingDownloader = RunGateAntiPlugDownloadFinishedPolicy.BuildPlan(true, true, true, false, true, true);
Check(missingDownloader.SequenceEqual(new[] { RunGateAntiPlugAction.SendClientPluginUnload, RunGateAntiPlugAction.ReloadClientPlugin }),
    "missing downloader must skip RunGate save/reload but keep client update");

var noPlugin = RunGateAntiPlugDownloadFinishedPolicy.BuildPlan(false, true, true, true, true, true);
Check(noPlugin.SequenceEqual(new[] { RunGateAntiPlugAction.SaveRunGatePlugin }),
    "without a loaded plugin Delphi only persists RunGate bytes");

string pas = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../../RunGate-NewIOCP2/uFrmMain.pas"));
string source = File.ReadAllText(pas);
int callback = source.IndexOf("procedure TFrmMain.OnAntiPlugDownloadFinished", StringComparison.Ordinal);
string callbackSource = source[callback..source.IndexOf("procedure TFrmMain.SendAllContextUnloadPlugin", callback, StringComparison.Ordinal)];
int save = callbackSource.IndexOf("FAntiPlugDown.SaveGxxRunGateDllStreamToFile", StringComparison.Ordinal);
int reload = callbackSource.IndexOf("DoReloadRungatePlugDll", StringComparison.Ordinal);
int clientUnload = callbackSource.IndexOf("SendAllContextUnloadPlugin", StringComparison.Ordinal);
Check(save >= 0 && reload > save && clientUnload > reload, "Delphi callback order anchors missing");
Console.WriteLine("RunGate anti-plug callback checks passed.");
