// Focused translation of TActor.UpdateStruckMsg and CleanStruckMsg in Actor.pas.
// It retains the full TFeature payload (Integer plus 256 bytes), Int64 state flags,
// integer queue identifiers and the source's release/delete/lock ordering.
using System;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Value-copy projection of the 260-byte packed Grobal2.TFeature record.</summary>
public sealed class ActorStruckFeatureRecord
{
    public const int BufferLength = 256;
    private readonly byte[] buffer;

    public ActorStruckFeatureRecord(int feature, ReadOnlySpan<byte> buffer)
    {
        if (buffer.Length != BufferLength)
            throw new ArgumentException("TFeature.Buffer must contain exactly 256 bytes.", nameof(buffer));
        Feature = feature;
        this.buffer = buffer.ToArray();
    }

    public int Feature { get; }
    public ReadOnlySpan<byte> Buffer => buffer;
    internal ActorStruckFeatureRecord ValueCopy() => new(Feature, buffer);
}

/// <summary>
/// TChrMsg projection. Ident is an Integer in the queued Delphi record, although
/// UpdateStruckMsg's requested identifier is a Word. No actor state flags are interpreted here.
/// </summary>
public sealed record ActorStruckQueueRecord(
    int Ident,
    int X,
    int Y,
    int Direction,
    ActorStruckFeatureRecord Feature,
    long State,
    string Text,
    int Sound);

/// <summary>
/// Adapter for TGList and its owned pTChrMsg records. ReleaseRecord maps Delphi Dispose;
/// DeleteAt only removes the list slot. Keeping them separate preserves both source routines'
/// different ownership-event order. A managed-only adapter can release ancillary resources here.
/// </summary>
public interface IActorStruckMessageQueue
{
    int Count { get; }
    ActorStruckQueueRecord GetAt(int index);
    void Lock();
    void Unlock();
    void ReleaseRecord(ActorStruckQueueRecord message);
    void DeleteAt(int index);
    void Append(ActorStruckQueueRecord message);
}

public static class ActorStruckMessagePolicy
{
    public const int StruckIdentifier = 31; // Grobal2.SM_STRUCK

    /// <summary>
    /// Coalesces only the exact requested ID, then appends one replacement. Unlike UpdateMsg,
    /// this path has no local-player action purge and no CheckSendIdent speed gate. Removal and
    /// append deliberately use separate lock regions, matching UpdateStruckMsg then SendMsg.
    /// </summary>
    public static void UpdateStruckMsg(IActorStruckMessageQueue queue, ushort identifier,
        int x, int y, int direction, ActorStruckFeatureRecord feature, long state, string text, int sound)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(feature);
        ArgumentNullException.ThrowIfNull(text);

        queue.Lock();
        try
        {
            for (int index = queue.Count - 1; index >= 0; index--)
            {
                ActorStruckQueueRecord message = queue.GetAt(index);
                if (message.Ident != identifier) continue;
                // UpdateStruckMsg disposes the owned record before deleting the TGList slot.
                queue.ReleaseRecord(message);
                queue.DeleteAt(index);
            }
        }
        finally { queue.Unlock(); }

        // Delphi SendMsg assigns its record fields before taking its append lock.
        var replacement = new ActorStruckQueueRecord(identifier, x, y, direction,
            feature.ValueCopy(), state, text, sound);
        queue.Lock();
        try { queue.Append(replacement); }
        finally { queue.Unlock(); }
    }

    /// <summary>
    /// Removes every SM_STRUCK message from back to front and preserves every other record.
    /// This routine deletes the list slot before disposing its record; it changes no actor flags.
    /// </summary>
    public static void CleanStruckMsg(IActorStruckMessageQueue queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        queue.Lock();
        try
        {
            for (int index = queue.Count - 1; index >= 0; index--)
            {
                ActorStruckQueueRecord message = queue.GetAt(index);
                if (message.Ident != StruckIdentifier) continue;
                queue.DeleteAt(index);
                queue.ReleaseRecord(message);
            }
        }
        finally { queue.Unlock(); }
    }
}
