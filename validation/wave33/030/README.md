# Wave 33 / 030 — hero internal-experience integration boundary

This follow-up checked whether the isolated `PlayerExperienceSharing` helper can be wired into the current `TPlayObject.GetExpNG` entry point without inventing runtime behavior.

`ObjPlayer.pas:TPlayObject.GetExpNG` uses `m_MyHero` as a `TBaseObject` reference, then dispatches internal experience to `THeroObject.GetExpNG`. The staged `TPlayObject` currently has no concrete `THeroObject` actor or hero-recipient dispatch. `ObjPlayerHeroTargetState.cs` retains the separate `m_MyHero` relation as `TBaseObject?`, while `ExperienceHero` in `ObjPlayer.cs` is a distinct `TPlayObject?` property. A search of the staged C# sources found no assignment that maps an active hero to `ExperienceHero` and no production call to `PlayerExperienceSharing.Apply`.

Calling the player's `GetExpNG` recursively would use the player's internal-progression and script behavior in place of the Delphi hero actor's progression. The helper also exposes `@HeroGetNGExp` script dispatch, which belongs to `THeroObject.GetExpNG`; `TPlayObject.GetExpNG` itself only sends `RM_WINEXP` and records player internal progression. The standalone helper validators prove the policy slice only, not its integration with the live entry point.

The sharing helper therefore remains isolated until the C# runtime has an explicit hero actor, recipient mapping, and hero-specific progression callback. This task made no production change and did not introduce a fallback actor or fake runtime assignment.

The earlier player-entry audit is documented in [Wave 32/017](../../wave32/017/README.md). No live server, player data, or network service was used for this integration-boundary review.
