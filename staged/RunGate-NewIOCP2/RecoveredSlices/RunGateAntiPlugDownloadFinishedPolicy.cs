namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

public enum RunGateAntiPlugAction
{
    UnloadRunGatePlugin,
    SaveRunGatePlugin,
    ReloadRunGatePlugin,
    SendClientPluginUnload,
    ReloadClientPlugin
}

/// <summary>
/// Pure ordering for TFrmMain.OnAntiPlugDownloadFinished. File I/O, DLL handles,
/// and online-user notification remain host callbacks. The branch deliberately
/// preserves Delphi's behavior when the downloader is unavailable or no RunGate
/// plugin is loaded.
/// </summary>
public static class RunGateAntiPlugDownloadFinishedPolicy
{
    public static IReadOnlyList<RunGateAntiPlugAction> BuildPlan(
        bool runGatePluginLoaded,
        bool runGateUpdated,
        bool clientUpdated,
        bool downloaderAssigned,
        bool unloadSucceeded,
        bool clientDllChanged)
    {
        var plan = new List<RunGateAntiPlugAction>();
        if (runGatePluginLoaded)
        {
            bool unloadOk = false;
            if (runGateUpdated && downloaderAssigned)
            {
                plan.Add(RunGateAntiPlugAction.UnloadRunGatePlugin);
                unloadOk = unloadSucceeded;
                plan.Add(RunGateAntiPlugAction.SaveRunGatePlugin);
                if (unloadOk)
                    plan.Add(RunGateAntiPlugAction.ReloadRunGatePlugin);
            }

            if (clientUpdated)
            {
                if (!unloadOk && clientDllChanged)
                    plan.Add(RunGateAntiPlugAction.SendClientPluginUnload);
                plan.Add(RunGateAntiPlugAction.ReloadClientPlugin);
            }
        }
        else if (runGateUpdated && downloaderAssigned)
        {
            plan.Add(RunGateAntiPlugAction.SaveRunGatePlugin);
        }

        return plan;
    }
}
