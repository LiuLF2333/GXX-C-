namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Portable projection of TEnvirnoment.GetSitInLinPosition.</summary>
public readonly record struct SitInLinePosition(bool IsValid, int X, int Y);

public static class EnvirSitInLinePositionPolicy
{
    /// <summary>
    /// Preserves the eight Delphi direction cases and the original final boolean
    /// expression, including its permissive OR branch for Y &lt; height.
    /// </summary>
    public static SitInLinePosition Get(int startX, int startY, int direction, int span, int width, int height)
    {
        int x = startX;
        int y = startY;
        switch (direction)
        {
            case 0: // DR_UP
            case 4: // DR_DOWN
                x += span;
                break;
            case 2: // DR_RIGHT
            case 6: // DR_LEFT
                y += span;
                break;
            case 3: // DR_DOWNRIGHT
            case 7: // DR_UPLEFT
                x += span;
                y -= span;
                break;
            case 1: // DR_UPRIGHT
            case 5: // DR_DOWNLEFT
                x += span;
                y += span;
                break;
            default:
                return new SitInLinePosition(false, startX, startY);
        }

        // Delphi: (snX >= 0) and (snX < m_nWidth) and (snY >= 0) or (snY < m_nHeight)
        bool valid = (x >= 0 && x < width && y >= 0) || y < height;
        return new SitInLinePosition(valid, x, y);
    }
}
