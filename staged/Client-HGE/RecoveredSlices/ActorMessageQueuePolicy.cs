// Focused queue behavior translated from Client-HGE/Actor.pas:
// TActor.SendMsg, UpdateMsg, and CleanMsgs. This policy is separate from the
// staged TActor render/model slice so a host can adapt its concrete message record.

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Delphi Word identifier plus the payload fields copied by SendMsg.</summary>
public sealed record ActorQueueMessage(
    ushort Ident,
    int X,
    int Y,
    int Direction,
    int Feature,
    long State,
    string Text,
    int Sound);

/// <summary>
/// Queue adapter. Lock/Unlock deliberately remain explicit because the source removes
/// under one lock, releases it, and then calls SendMsg which takes a second lock to append.
/// </summary>
public interface IActorMessageQueue
{
    int Count { get; }
    ActorQueueMessage GetAt(int index);
    void Lock();
    void Unlock();
    void DeleteAt(int index);
    void Append(ActorQueueMessage message);
}

/// <summary>Host implementation of the self-actor CheckSendIdent action-speed gate.</summary>
public interface IActorMessageUpdateGate
{
    bool IsSendAllowed(ushort ident, int directionOrMagicId);
}

/// <summary>
/// Source-specific queue rules for TActor. Message IDs are Delphi Word values;
/// conversion helpers preserve the original unsigned 16-bit narrowing at call sites.
/// </summary>
public static class ActorMessageQueuePolicy
{
    public const ushort ActionMin = 10; // MShare.SM_TURN
    public const ushort ActionMax = 117; // MShare.SM_SPELL2
    public const ushort Struck = 31; // Grobal2.SM_STRUCK
    public const ushort SpaceMoveShow = 801;
    public const ushort SpaceMoveShow2 = 807;

    /// <summary>Delphi's Word narrowing: high bits wrap modulo 65536.</summary>
    public static ushort ToWord(int identifier) => unchecked((ushort)identifier);

    /// <summary>
    /// TActor.SendMsg always appends. It does not search for or replace existing messages.
    /// </summary>
    public static void Send(IActorMessageQueue queue, ActorQueueMessage message)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(message);
        WithLock(queue, () => queue.Append(message));
    }

    /// <summary>
    /// TActor.UpdateMsg coalescing. For the local player, the send-speed gate runs before
    /// queue mutation unless IsScreenSync. While locked, all entries are visited from the
    /// last index down to zero and removed when either their identifier equals the requested
    /// ID, or (for the local player) it lies in the inclusive action range or equals Struck.
    /// After unlocking, the replacement is appended through the same locked SendMsg path.
    /// </summary>
    public static bool Update(
        IActorMessageQueue queue,
        bool isSelfActor,
        ushort requestedIdent,
        int x,
        int y,
        int directionOrMagicId,
        int feature,
        long state,
        string text,
        int sound,
        bool isScreenSync,
        IActorMessageUpdateGate updateGate)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(updateGate);

        if (isSelfActor && !isScreenSync && !updateGate.IsSendAllowed(requestedIdent, directionOrMagicId))
            return false;

        WithLock(queue, () =>
        {
            for (int index = queue.Count - 1; index >= 0; index--)
            {
                ushort queuedIdent = queue.GetAt(index).Ident;
                bool selfActionOrStruck = isSelfActor &&
                    (IsActionIdentifier(queuedIdent) || queuedIdent == Struck);
                if (selfActionOrStruck || queuedIdent == requestedIdent)
                    queue.DeleteAt(index);
            }
        });

        Send(queue, new ActorQueueMessage(
            requestedIdent,
            x,
            y,
            directionOrMagicId,
            feature,
            state,
            text,
            sound));
        return true;
    }

    /// <summary>Inclusive Word range test used by UpdateMsg's self-actor purge.</summary>
    public static bool IsActionIdentifier(ushort ident) => ident >= ActionMin && ident <= ActionMax;

    /// <summary>
    /// TActor.CleanMsgs retains only the two space-move-show messages, preserving their
    /// relative order. The adapter is mutated in place from back to front.
    /// </summary>
    public static void CleanExceptSpaceMoveShows(IActorMessageQueue queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        WithLock(queue, () =>
        {
            for (int index = queue.Count - 1; index >= 0; index--)
            {
                ushort ident = queue.GetAt(index).Ident;
                if (ident != SpaceMoveShow && ident != SpaceMoveShow2)
                    queue.DeleteAt(index);
            }
        });
    }

    private static void WithLock(IActorMessageQueue queue, Action action)
    {
        queue.Lock();
        try
        {
            action();
        }
        finally
        {
            queue.Unlock();
        }
    }
}
