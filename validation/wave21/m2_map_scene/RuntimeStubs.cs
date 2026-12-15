namespace GameOfGeeM2.CSharp.M2Engine;

// Minimal engine shapes for compiling the focused map-runtime adapter check.
public partial class TBaseObject { }
public partial class TDummyObject : TBaseObject
{
    public TBaseObject? m_TargetCret;
    public int SetTargetCount { get; private set; }
    public void SetTargetCreat(TBaseObject target)
    {
        SetTargetCount++;
        m_TargetCret = target;
    }
}
public sealed class TGameEvent { }
