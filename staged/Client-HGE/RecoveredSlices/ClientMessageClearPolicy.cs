namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Only the identifier needed by TfrmMain.ClearMsg(Word).</summary>
public interface IQueuedClientProcessMessage
{
    ushort Ident { get; }
}

/// <summary>
/// Host queue contract for TfrmMain.m_MsgList. DisposeRemovedRecord must release
/// the removed Delphi TProcessMessage allocation and its managed AnsiString fields.
/// </summary>
public interface IClientProcessMessageQueue
{
    int Count { get; }
    IQueuedClientProcessMessage GetAt(int index);
    void Lock();
    void Unlock();
    void DeleteAt(int index);
    void DisposeRemovedRecord(IQueuedClientProcessMessage message);
}

/// <summary>
/// Exact queue mutation used by TfrmMain.ClearMsg(wIdent: Word). It traverses
/// from the last element toward zero, deleting and disposing every matching
/// record while holding the queue lock, and always unlocks in a finally block.
/// Nonmatching records retain their relative order.
/// </summary>
public static class ClientMessageClearPolicy
{
    public static int ClearByIdentifier(IClientProcessMessageQueue queue, ushort identifier)
    {
        ArgumentNullException.ThrowIfNull(queue);

        int removedCount = 0;
        queue.Lock();
        try
        {
            // Delphi evaluates Count once to initialize the descending for-loop.
            for (int index = queue.Count - 1; index >= 0; index--)
            {
                IQueuedClientProcessMessage message = queue.GetAt(index);
                if (message.Ident != identifier)
                    continue;

                // Delphi's sequence is List.Delete(I) followed by Dispose(record).
                queue.DeleteAt(index);
                queue.DisposeRemovedRecord(message);
                removedCount++;
            }
        }
        finally
        {
            queue.Unlock();
        }

        return removedCount;
    }
}
