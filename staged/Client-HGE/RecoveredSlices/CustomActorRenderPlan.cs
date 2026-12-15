using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Draw passes emitted by <c>TCustomActor.DrawChr</c>.</summary>
public enum CustomActorDrawPass
{
    SelfMagicBefore,
    Body,
    BodyEffect1,
    BodyEffect2,
    SelfMagicAfter
}

/// <summary>
/// Host-neutral rendering plan for the custom-monster actor.  The Delphi method
/// interleaves inherited body drawing with the two optional body effects; keeping
/// that ordering in a small pure policy lets a renderer adapter remain testable
/// without importing HGE or the mutable PlayScene implementation.
/// </summary>
public static class CustomActorRenderPlan
{
    private static readonly IReadOnlyList<CustomActorDrawPass> SelfFirst =
        new[]
        {
            CustomActorDrawPass.SelfMagicBefore,
            CustomActorDrawPass.Body,
            CustomActorDrawPass.BodyEffect1,
            CustomActorDrawPass.BodyEffect2,
            CustomActorDrawPass.SelfMagicAfter
        };

    private static readonly IReadOnlyList<CustomActorDrawPass> Effect1AroundBody =
        new[]
        {
            CustomActorDrawPass.SelfMagicBefore,
            CustomActorDrawPass.BodyEffect1,
            CustomActorDrawPass.Body,
            CustomActorDrawPass.BodyEffect2,
            CustomActorDrawPass.SelfMagicAfter
        };

    private static readonly IReadOnlyList<CustomActorDrawPass> EffectsBeforeBody =
        new[]
        {
            CustomActorDrawPass.SelfMagicBefore,
            CustomActorDrawPass.BodyEffect1,
            CustomActorDrawPass.BodyEffect2,
            CustomActorDrawPass.Body,
            CustomActorDrawPass.SelfMagicAfter
        };

    /// <summary>
    /// Returns the exact pass order from Delphi's three DrawOrder branches.  The
    /// self-magic passes are retained even when their configured image is absent:
    /// the source calls the helper before and after the branch, and the helper
    /// itself decides whether it has anything to draw. Delphi uses an
    /// <c>else</c> fallback for values outside the three declared enum members;
    /// preserve that tolerant behavior for malformed configuration bytes.
    /// </summary>
    public static IReadOnlyList<CustomActorDrawPass> GetPasses(TMonsterDrawOrder2 drawOrder) =>
        drawOrder switch
        {
            TMonsterDrawOrder2.mdoSelf_Eff1_Eff2 => SelfFirst,
            TMonsterDrawOrder2.mdoEff1_Self_Eff2 => Effect1AroundBody,
            TMonsterDrawOrder2.mdoEff1_Eff2_Self => EffectsBeforeBody,
            _ => EffectsBeforeBody
        };
}
