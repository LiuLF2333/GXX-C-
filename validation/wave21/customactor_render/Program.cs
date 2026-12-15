using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Check(TMonsterDrawOrder2 order, params CustomActorDrawPass[] expected)
{
    var actual = CustomActorRenderPlan.GetPasses(order);
    Assert(actual.SequenceEqual(expected), $"unexpected pass order for {order}");
}

Check(TMonsterDrawOrder2.mdoSelf_Eff1_Eff2,
    CustomActorDrawPass.SelfMagicBefore,
    CustomActorDrawPass.Body,
    CustomActorDrawPass.BodyEffect1,
    CustomActorDrawPass.BodyEffect2,
    CustomActorDrawPass.SelfMagicAfter);
Check(TMonsterDrawOrder2.mdoEff1_Self_Eff2,
    CustomActorDrawPass.SelfMagicBefore,
    CustomActorDrawPass.BodyEffect1,
    CustomActorDrawPass.Body,
    CustomActorDrawPass.BodyEffect2,
    CustomActorDrawPass.SelfMagicAfter);
Check(TMonsterDrawOrder2.mdoEff1_Eff2_Self,
    CustomActorDrawPass.SelfMagicBefore,
    CustomActorDrawPass.BodyEffect1,
    CustomActorDrawPass.BodyEffect2,
    CustomActorDrawPass.Body,
    CustomActorDrawPass.SelfMagicAfter);

// Delphi's final else branch treats an out-of-range persisted byte like the
// mdoEff1_Eff2_Self path; it does not throw on malformed configuration.
Check((TMonsterDrawOrder2)255,
    CustomActorDrawPass.SelfMagicBefore,
    CustomActorDrawPass.BodyEffect1,
    CustomActorDrawPass.BodyEffect2,
    CustomActorDrawPass.Body,
    CustomActorDrawPass.SelfMagicAfter);

Console.WriteLine("CustomActor render-plan checks passed.");
