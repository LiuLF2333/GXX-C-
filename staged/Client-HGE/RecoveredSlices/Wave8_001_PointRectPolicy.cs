namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>A Delphi-compatible rectangle for the actor's clipped render bounds.</summary>
public readonly record struct ActorRect(int Left, int Top, int Right, int Bottom);

/// <summary>Ports Actor.pas PointRect, including its ordered clipping behavior.</summary>
public static class PointRectPolicy
{
    public static ActorRect OffsetAndClip(int x, int y, ActorRect source, int mapSurfaceWidth, int mapSurfaceHeight)
    {
        // Delphi's default unchecked LongInt arithmetic wraps before clipping.
        int left = unchecked(source.Left + x);
        int top = unchecked(source.Top + y);
        int right = unchecked(source.Right + x);
        int bottom = unchecked(source.Bottom + y);

        if (left < 0) left = 0;
        if (top < 0) top = 0;
        if (right > mapSurfaceWidth) right = mapSurfaceWidth;
        if (bottom > mapSurfaceHeight) bottom = mapSurfaceHeight;
        if (right < 0) right = 0;
        if (bottom < 0) bottom = 0;

        return new ActorRect(left, top, right, bottom);
    }
}
