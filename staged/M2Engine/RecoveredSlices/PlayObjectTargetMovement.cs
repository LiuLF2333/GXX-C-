namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Source-backed target-coordinate movement from TAnimalObject in ObjBase.pas.
/// Map collision, map occupancy, movement messages and actual run behavior are
/// owned by the injected IObjectRuntime; this partial preserves target state,
/// direction selection and Delphi's retry ordering.
/// </summary>
public partial class TPlayObject
{
    // ObjBase initializes both coordinates to -1 for an unset target.
    public int m_nTargetX { get; set; } = -1;
    public int m_nTargetY { get; set; } = -1;

    public virtual void SetTargetXY(int x, int y)
    {
        m_nTargetX = x;
        m_nTargetY = y;
    }

    /// <summary>Delegates the source TBaseObject.RunTo operation through the real map/runtime boundary.</summary>
    public virtual bool RunTo(int direction, bool allowOccupied)
    {
        if (IsDingShen) return false;
        return Runtime.RunTo(this, direction, allowOccupied);
    }

    /// <summary>Ports TAnimalObject.GotoTargetXY including its direction retry loop.</summary>
    public virtual void GotoTargetXY() => MoveTowardTarget(run: false);

    /// <summary>Ports TAnimalObject.RunToTargetXY including its direction retry loop.</summary>
    public virtual void RunToTargetXY() => MoveTowardTarget(run: true);

    private void MoveTowardTarget(bool run)
    {
        int currentX = m_nCurrX;
        int currentY = m_nCurrY;
        if (currentX == m_nTargetX && currentY == m_nTargetY) return;

        int direction = TBaseObject.DirectionDown;
        if (m_nTargetX > currentX)
        {
            direction = TBaseObject.DirectionRight;
            if (m_nTargetY > currentY) direction = TBaseObject.DirectionDownRight;
            if (m_nTargetY < currentY) direction = TBaseObject.DirectionUpRight;
        }
        else if (m_nTargetX < currentX)
        {
            direction = TBaseObject.DirectionLeft;
            if (m_nTargetY > currentY) direction = TBaseObject.DirectionDownLeft;
            if (m_nTargetY < currentY) direction = TBaseObject.DirectionUpLeft;
        }
        else if (m_nTargetY > currentY)
        {
            direction = TBaseObject.DirectionDown;
        }
        else if (m_nTargetY < currentY)
        {
            direction = TBaseObject.DirectionUp;
        }

        if (run) RunTo(direction, allowOccupied: false);
        else WalkTo((byte)direction, allowOccupied: false);

        int retryDirection = direction;
        int retryBias = Runtime.NextRandom(3);
        for (int i = TBaseObject.DirectionUp; i <= TBaseObject.DirectionUpLeft; i++)
        {
            if (currentX != m_nCurrX || currentY != m_nCurrY) break;

            if (retryBias != 0)
                retryDirection++;
            else if (retryDirection > 0)
                retryDirection--;
            else
                retryDirection = TBaseObject.DirectionUpLeft;

            if (retryDirection > TBaseObject.DirectionUpLeft)
                retryDirection = TBaseObject.DirectionUp;

            if (run) RunTo(retryDirection, allowOccupied: false);
            else WalkTo((byte)retryDirection, allowOccupied: false);
        }
    }
}
