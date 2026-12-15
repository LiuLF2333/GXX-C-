namespace GameOfGeeM2.CSharp.M2Engine;

// The assigned ObjPlayer slice derives from the shared host hierarchy.  This
// validator supplies only that constructor seam so the candidate itself can be
// compiled and exercised without importing unrelated production dependencies.
public interface IObjectRuntime { }

public class TSmartObject
{
    public TSmartObject(IObjectRuntime runtime) => Runtime = runtime;
    protected IObjectRuntime Runtime { get; }
    public string CharacterName { get; set; } = string.Empty;
    public int Permission { get; set; }
    public uint Gold { get; set; }
}
