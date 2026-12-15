namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>Remote list/update workers owned by the RunGate main timer.</summary>
public enum RunGateRemoteUpdateKind
{
    BlackIp,
    WhiteIp,
    DenyMac,
    AntiPlug
}

/// <summary>Snapshot of one worker's timer inputs. The caller owns the mutable tick fields.</summary>
public readonly record struct RunGateRemoteUpdateRequest(
    RunGateRemoteUpdateKind Kind,
    string Url,
    uint LastTick,
    uint IntervalMinutes,
    bool Sleeping,
    bool AutoUpdateEnabled = true);

/// <summary>One timer action; the main form applies <see cref="NextTick"/> and signals the worker.</summary>
public readonly record struct RunGateRemoteUpdateAction(
    RunGateRemoteUpdateKind Kind,
    string Url,
    uint NextTick);

/// <summary>
/// Pure scheduling extracted from TFrmMain.tmrRefreshInfoTimer. Delphi evaluates
/// the four workers in this order, requires a non-empty URL and a sleeping worker,
/// then writes the current tick before calling TriggerEvent. Tick arithmetic is
/// intentionally the original unsigned wrap-around formula.
/// </summary>
public static class RunGateRemoteUpdateSchedulePolicy
{
    public static IReadOnlyList<RunGateRemoteUpdateAction> Evaluate(
        IReadOnlyList<RunGateRemoteUpdateRequest> requests,
        uint currentTick)
    {
        ArgumentNullException.ThrowIfNull(requests);
        var actions = new List<RunGateRemoteUpdateAction>(requests.Count);
        foreach (var request in requests)
        {
            // The three list downloaders require a URL before signaling.  The
            // Delphi AntiPlug branch deliberately does not check its config URL:
            // it wakes the worker and lets DoDownload return when the URL is
            // empty.  Preserve that distinction here.
            if (!request.Sleeping ||
                (request.Kind != RunGateRemoteUpdateKind.AntiPlug && string.IsNullOrEmpty(request.Url)) ||
                (request.Kind == RunGateRemoteUpdateKind.AntiPlug && !request.AutoUpdateEnabled))
                continue;

            uint elapsed = TickDiff(request.LastTick, currentTick);
            uint threshold = unchecked(request.IntervalMinutes * 60_000U);
            if (elapsed >= threshold)
                actions.Add(new RunGateRemoteUpdateAction(request.Kind, request.Url, currentTick));
        }

        return actions;
    }

    public static uint TickDiff(uint start, uint end) =>
        end >= start ? end - start : unchecked(uint.MaxValue - start + end);
}
