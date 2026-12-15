namespace GameOfGeeM2.CSharp.M2Engine;

// Compile fixture only: TPlayObject's full staged unit depends on the still
// incomplete gameplay graph. This fixture lets the validator compile the real
// shared/base partials without supplying production behavior.
public partial class TPlayObject : TSmartObject
{
    public bool IsGhost { get; set; }
    public TPlayObject(IObjectRuntime runtime) : base(runtime) { }
}
