namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public enum PendingDbTaskKind
{
    Other,
    LoadHuman
}

public sealed record PendingHumanLoadIdentity(int GateIndex, int Socket);

public sealed record PendingDbTask(
    PendingDbTaskKind Kind,
    PendingHumanLoadIdentity? HumanLoad,
    int BufferLength,
    string Label);

public interface IPendingDbTaskQueue
{
    int Count { get; }
    PendingDbTask? GetAt(int index);
    void EnterTaskLock();
    void LeaveTaskLock();
    void FreeBuffer(PendingDbTask task, int bufferLength);
    void DisposeTask(PendingDbTask task);
    void RemoveAt(int index);
}

/// <summary>Exact queue-removal order for TDataEngine.DeleteHuman.</summary>
public static class DeleteHumanPendingTaskPolicy
{
    /// <summary>
    /// Scans newest to oldest and removes only the first matching human-load task.
    /// The Delphi worker frees the record buffer, disposes the task, then removes its slot.
    /// </summary>
    public static bool RemoveLatestMatching(
        IPendingDbTaskQueue queue,
        int gateIndex,
        int socket)
    {
        ArgumentNullException.ThrowIfNull(queue);
        queue.EnterTaskLock();
        try
        {
            for (int index = queue.Count - 1; index >= 0; index--)
            {
                if (queue.Count <= 0)
                    break;

                PendingDbTask? task = queue.GetAt(index);
                if (task is null || task.Kind != PendingDbTaskKind.LoadHuman)
                    continue;

                PendingHumanLoadIdentity? load = task.HumanLoad;
                if (load is null || load.GateIndex != gateIndex || load.Socket != socket)
                    continue;

                queue.FreeBuffer(task, task.BufferLength);
                queue.DisposeTask(task);
                queue.RemoveAt(index);
                return true;
            }

            return false;
        }
        finally
        {
            queue.LeaveTaskLock();
        }
    }
}
