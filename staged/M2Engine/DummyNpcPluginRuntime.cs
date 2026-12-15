namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Host boundary for the Delphi FunctionNPC/TMerchant script dispatcher used by
/// a dummy object.  The staged port intentionally has no process-wide global
/// script engine: the M2 host must inject the dispatcher that owns the loaded
/// NPC script records and implements the original label semantics.
/// </summary>
public interface IDummyNpcRuntime
{
    bool GotoLabel(TDummyObject dummy, string label, bool externalJump);
}

/// <summary>
/// Host boundary for the native dummy plugin hooks.  Implementations are
/// responsible for translating the managed dummy to the native ABI object (or
/// for dispatching to an equivalent managed plugin host).  Keeping that bridge
/// outside <see cref="TDummyObject"/> prevents an unsafe managed-to-Delphi
/// pointer cast.
/// </summary>
public interface IDummyPluginRuntime
{
    void HookRunBegin(TDummyObject dummy, ref bool handled);
    void HookRunEnd(TDummyObject dummy);
}
