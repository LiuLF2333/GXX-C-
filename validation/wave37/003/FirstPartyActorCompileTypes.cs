namespace GameOfGeeM2.CSharp.M2Engine;

// ObjBase calls into TSmartObject and its legacy state projection synchronizes
// TPlayObject ghost state. These host-bound runtime types are compile fixtures
// only. TBaseObject and its m_boGhost projection remain the real staged source.
internal sealed class TSmartObject : TBaseObject
{
    public TSmartObject(IObjectRuntime runtime) : base(runtime) { }
    public void ClearMovePath() { }
}

public partial class TPlayObject : TBaseObject
{
    public TPlayObject(IObjectRuntime runtime) : base(runtime) { }
    public bool IsGhost { get; set; }
}
