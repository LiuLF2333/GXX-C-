namespace GameOfGeeM2.CSharp.M2Engine;

// ObjBase contains a type test against this derived class. The focused checker
// compiles ObjBase without bringing its unrelated gameplay dependency graph in.
internal sealed class TSmartObject : TBaseObject
{
    public TSmartObject(IObjectRuntime runtime) : base(runtime) { }
    public void ClearMovePath() { }
}
