using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.Engine;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Assert(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var previous = new MinimalRuntime();
TActor.Runtime = previous;
var replacement = new MinimalRuntime();
using (var scope = CustomActorHostComposition.Bind(replacement))
{
    Assert(ReferenceEquals(TActor.Runtime, replacement), "Bind must install the host runtime");
    var actor = scope.Create(new TClientCustomMonsterConfig());
    Assert(actor.Config is not null, "Factory must create a configured CustomActor");
    scope.Dispose();
    scope.Dispose();
    Assert(ReferenceEquals(TActor.Runtime, previous), "Dispose must restore the previous runtime");
}

TActor.Runtime = null;
Console.WriteLine("CustomActor host composition checks passed");

sealed class MinimalRuntime : IClientActorRuntime
{
    public uint TickCount => 0;
    public IActorCanvas Canvas => throw new NotSupportedException();
    public IActorMap Map => throw new NotSupportedException();
    public IActorScene Scene => throw new NotSupportedException();
    public IActorAudio Audio => throw new NotSupportedException();
    public IActorImageGroups ImageGroups => throw new NotSupportedException();
    public TMonsterActionFrame ResolveMonsterActions(int race, int appearance) => new();
    public TMonsterActionFrame? ResolveNpcActions(int appearance) => null;
    public int GetMonsterImageOffset(int appearance) => 0;
    public int GetNpcImageOffset(int appearance) => 0;
    public TTexture? LoadActorBody(TActor actor, int frame, TColorEffect effect, out int offsetX, out int offsetY) { offsetX = 0; offsetY = 0; return null; }
    public void SetMagicSound(TActor actor, int magicId) { }
    public void SetActorSound(TActor actor) { }
    public bool ShouldHideGhost(TActor actor) => false;
    public void RunFrameAction(TActor actor, int frame) { }
    public void ActionChanged(TActor actor) { }
    public void ActionEnded(TActor actor) { }
}
