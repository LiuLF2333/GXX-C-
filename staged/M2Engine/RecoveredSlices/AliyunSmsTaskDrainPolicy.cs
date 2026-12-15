namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>One queued SMS task whose native allocation must be released before removal.</summary>
public sealed record AliyunSmsTask(object? Player, object? Npc);

/// <summary>
/// Port of TAliyunSendSMSThread.ClearTaskList. The Delphi list stores pointers to
/// records, so each record is disposed in forward order and the list is cleared only
/// after every disposal succeeds. A disposal exception therefore preserves the
/// already-disposed prefix and the remaining list entries, matching the source.
/// </summary>
public static class AliyunSmsTaskDrainPolicy
{
    public static void Clear(IList<AliyunSmsTask?> tasks, Action<AliyunSmsTask> dispose)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(dispose);

        // Delphi evaluates Count - 1 once when entering the for loop.
        int upperBound = tasks.Count - 1;
        for (int i = 0; i <= upperBound; i++)
        {
            AliyunSmsTask? task = tasks[i];
            if (task is not null)
                dispose(task);
        }

        tasks.Clear();
    }
}
