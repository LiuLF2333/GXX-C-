namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Stored projection of DrawScrn.pas TSysMsg.</summary>
public sealed record DrawScreenSysMessage(string Text, uint Tick, int Foreground, int Background);

/// <summary>Host-owned TGStringList adapter; release and delete remain separate Delphi operations.</summary>
public interface IDrawScreenSysMessageQueue
{
    int Count { get; }
    DrawScreenSysMessage GetAt(int index);
    void Lock();
    void Unlock();
    void ReleaseRecord(DrawScreenSysMessage message);
    void DeleteAt(int index);
    void Append(string text, DrawScreenSysMessage message);
    void Clear();
}

public interface IDrawScreenSysMessageRenderer
{
    void Draw(int x, int y, string text, int foreground, int background);
}

/// <summary>
/// Behavior from TDrawSysMsg.Add, Draw and Clear. Add evicts only one oldest item
/// when Count is at least ten. Draw paints the captured list before expiring its
/// oldest record, and skips all work when the local player is absent.
/// </summary>
public static class DrawScreenSysMessagePolicy
{
    public const int Capacity = 10;
    public const uint LifetimeMilliseconds = 3000;
    public const int LineSpacing = 16;

    public static void Add(IDrawScreenSysMessageQueue queue, string text, byte foreground,
        byte background, uint tick, Func<byte, int> getRgb)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(getRgb);

        queue.Lock();
        try
        {
            if (queue.Count >= Capacity)
            {
                DrawScreenSysMessage oldest = queue.GetAt(0);
                queue.ReleaseRecord(oldest);
                queue.DeleteAt(0);
            }

            var message = new DrawScreenSysMessage(text, tick, getRgb(foreground), getRgb(background));
            queue.Append(text, message);
        }
        finally
        {
            queue.Unlock();
        }
    }

    public static void Draw(IDrawScreenSysMessageQueue queue, IDrawScreenSysMessageRenderer renderer,
        bool hasLocalPlayer, uint tick, int x, int y, bool downToUp)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(renderer);
        if (!hasLocalPlayer) return;

        queue.Lock();
        try
        {
            int count = queue.Count;
            int currentY = y;
            for (int index = 0; index < count; index++)
            {
                DrawScreenSysMessage message = queue.GetAt(index);
                renderer.Draw(x, currentY, message.Text, message.Foreground, message.Background);
                currentY = downToUp
                    ? unchecked(currentY - LineSpacing)
                    : unchecked(currentY + LineSpacing);
            }

            if (count > 0)
            {
                DrawScreenSysMessage oldest = queue.GetAt(0);
                if (unchecked(tick - oldest.Tick) >= LifetimeMilliseconds)
                {
                    queue.ReleaseRecord(oldest);
                    queue.DeleteAt(0);
                }
            }
        }
        finally
        {
            queue.Unlock();
        }
    }

    public static void Clear(IDrawScreenSysMessageQueue queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        queue.Lock();
        try
        {
            queue.Clear();
        }
        finally
        {
            queue.Unlock();
        }
    }
}
