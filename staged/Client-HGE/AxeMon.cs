namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Action-data record used by the legacy monster pose table. Values map directly to
/// TActionInfo.start/frame/skip; frame and skip are not normalized because the
/// Delphi formulas use their raw values, including zero and negative data.
/// </summary>
public readonly record struct AxeMonAction(int Start, int FrameCount, int Skip);

/// <summary>Only the action groups read by AxeMon.GetDefaultFrame are required.</summary>
public readonly record struct AxeMonActions(
    AxeMonAction Stand,
    AxeMonAction Die,
    AxeMonAction Death,
    AxeMonAction Critical);

public enum AxeMonPoseStrategy
{
    SkeletonOma,
    MoonMonster,
    GasKuDeGi,
    MonEffect,
    Mon26_6,
    Mon23_1,
    Mon24_4,
    SculptureMonster,
    Mon27_3,
    DragonBallMonster,
    FireSpiritMonster,
    EggMonster,
    Mon35FireDragon,
    FireDragonGuard,
    Mon27_6,
    Mon29_0,
    Mon38_X,
    XueLingLeaderMonster
}

/// <summary>Inputs read from TActor and the concrete AxeMon subclass.</summary>
public readonly record struct AxeMonPoseState(
    AxeMonPoseStrategy Strategy,
    int Race,
    int Appearance,
    int ChangeAppearance,
    int Direction,
    bool IsDead,
    bool IsSkeleton,
    bool StoneMode,
    int CurrentDefaultFrame,
    int DefaultFrameCount,
    int BodyOffset,
    int DownDrawLevel,
    bool IsDigUp,
    int BaseDefaultFrame);

/// <summary>Runtime boundary for shared actor behavior and monster action metadata.</summary>
public interface IAxeMonActionData
{
    AxeMonPoseResult GetBaseDefaultFrame(in AxeMonPoseState state);
    bool TryGetActions(int race, int appearance, out AxeMonActions actions);
    int GetBodyOffset(int appearance);
}

/// <summary>Result includes Delphi GetDefaultFrame's observable field updates.</summary>
public readonly record struct AxeMonPoseResult(
    int Frame,
    int? DefaultFrameCount = null,
    int? DownDrawLevel = null,
    int? Appearance = null,
    int? BodyOffset = null);

/// <summary>
/// Frame formulas extracted from the GetDefaultFrame overrides in AxeMon.pas.
/// This is a behavior slice: rendering, effects, and monster run state stay with
/// the host actor engine.
/// </summary>
public static class AxeMonFrameCalculator
{
    public static AxeMonPoseResult GetDefaultFrame(in AxeMonPoseState state, IAxeMonActionData actionData)
    {
        ArgumentNullException.ThrowIfNull(actionData);
        if (state.ChangeAppearance >= 0)
            return actionData.GetBaseDefaultFrame(state);

        int appearance = state.Appearance;
        if (state.Strategy == AxeMonPoseStrategy.Mon27_3 && state.Race == 201 && !state.StoneMode)
            appearance = 258;

        int? changedAppearance = appearance != state.Appearance ? appearance : null;
        if (state.Strategy == AxeMonPoseStrategy.FireDragonGuard)
        {
            int bodyOffset = actionData.GetBodyOffset(appearance);
            if (!actionData.TryGetActions(state.Race, appearance, out AxeMonActions guardActions))
                return new AxeMonPoseResult(0, Appearance: changedAppearance, BodyOffset: bodyOffset);

            return new AxeMonPoseResult(
                unchecked(guardActions.Stand.Start + state.Direction),
                Appearance: changedAppearance,
                BodyOffset: bodyOffset);
        }

        if (!actionData.TryGetActions(state.Race, appearance, out AxeMonActions actions))
            return new AxeMonPoseResult(0, Appearance: changedAppearance);

        int? defFrameCount = null;
        int? downDrawLevel = null;
        int frame;

        if (state.Strategy == AxeMonPoseStrategy.Mon38_X)
        {
            // The active source implementation delegates to TActor, then overrides
            // appearance 630 while it is not dug up. The apparent death/stone/stand
            // formula block below this point in the Pascal file is commented out.
            AxeMonPoseResult inherited = actionData.GetBaseDefaultFrame(state);
            if (appearance == 630 && !state.IsDigUp)
                inherited = inherited with { Frame = unchecked(actions.Critical.Start + state.Direction * 10) };
            return inherited with { Appearance = changedAppearance };
        }

        if (state.IsDead)
        {
            switch (state.Strategy)
            {
                case AxeMonPoseStrategy.MoonMonster:
                    if (IsDownDrawAppearance(state.Appearance)) downDrawLevel = 1;
                    frame = Last(actions.Death);
                    break;
                case AxeMonPoseStrategy.SkeletonOma:
                    if (IsDownDrawAppearance(state.Appearance)) downDrawLevel = 1;
                    frame = state.IsSkeleton ? actions.Death.Start : DirectionalLast(actions.Die, state.Direction);
                    break;
                case AxeMonPoseStrategy.GasKuDeGi:
                    frame = state.IsSkeleton ? actions.Death.Start : DirectionalLast(actions.Die, state.Direction);
                    break;
                case AxeMonPoseStrategy.DragonBallMonster:
                case AxeMonPoseStrategy.EggMonster:
                case AxeMonPoseStrategy.XueLingLeaderMonster:
                    frame = Last(actions.Die);
                    break;
                case AxeMonPoseStrategy.Mon27_6:
                    frame = Last(actions.Die);
                    break;
                default:
                    frame = DirectionalLast(actions.Die, state.Direction);
                    break;
            }
        }
        else if (IsStoneFrame(state.Strategy, state.StoneMode))
        {
            frame = state.Strategy switch
            {
                AxeMonPoseStrategy.Mon23_1 => unchecked(850 - state.BodyOffset + state.Direction * 10),
                AxeMonPoseStrategy.Mon24_4 => DirectionalStart(actions.Death, state.Direction),
                AxeMonPoseStrategy.SculptureMonster => SculptureStone(actions.Death, state.Race, state.Direction),
                AxeMonPoseStrategy.Mon27_3 when state.Race == 201 => 0,
                AxeMonPoseStrategy.Mon27_3 => DirectionalStart(actions.Death, state.Direction),
                _ => 0
            };
        }
        else
        {
            defFrameCount = actions.Stand.FrameCount;
            frame = UsesDirectionalStand(state.Strategy)
                ? DirectionalStand(actions.Stand, state.Direction, state.CurrentDefaultFrame)
                : Stand(actions.Stand, state.CurrentDefaultFrame);
        }

        return new AxeMonPoseResult(frame, defFrameCount, downDrawLevel, changedAppearance);
    }

    private static bool UsesDirectionalStand(AxeMonPoseStrategy strategy) => strategy is
        AxeMonPoseStrategy.SkeletonOma or AxeMonPoseStrategy.MoonMonster or AxeMonPoseStrategy.GasKuDeGi or
        AxeMonPoseStrategy.MonEffect or AxeMonPoseStrategy.Mon26_6 or AxeMonPoseStrategy.Mon23_1 or
        AxeMonPoseStrategy.Mon24_4 or AxeMonPoseStrategy.SculptureMonster or AxeMonPoseStrategy.Mon27_3 or
        AxeMonPoseStrategy.FireSpiritMonster or AxeMonPoseStrategy.Mon35FireDragon or
        AxeMonPoseStrategy.Mon29_0;

    private static bool IsStoneFrame(AxeMonPoseStrategy strategy, bool stone) => stone && strategy is
        AxeMonPoseStrategy.Mon23_1 or AxeMonPoseStrategy.Mon24_4 or AxeMonPoseStrategy.SculptureMonster or
        AxeMonPoseStrategy.Mon27_3 or AxeMonPoseStrategy.Mon38_X;

    private static bool IsDownDrawAppearance(int appearance) => appearance is >= 30 and <= 34 or 151;

    private static int CurrentFrame(AxeMonAction action, int current) =>
        current < 0 || current >= action.FrameCount ? 0 : current;

    private static int Stand(AxeMonAction action, int current) => unchecked(action.Start + CurrentFrame(action, current));

    private static int DirectionalStand(AxeMonAction action, int direction, int current) =>
        unchecked(action.Start + direction * (action.FrameCount + action.Skip) + CurrentFrame(action, current));

    private static int Last(AxeMonAction action) => unchecked(action.Start + action.FrameCount - 1);

    private static int DirectionalLast(AxeMonAction action, int direction) =>
        unchecked(action.Start + direction * (action.FrameCount + action.Skip) + action.FrameCount - 1);

    private static int DirectionalStart(AxeMonAction action, int direction) =>
        unchecked(action.Start + direction * (action.FrameCount + action.Skip));

    private static int SculptureStone(AxeMonAction action, int race, int direction) => race switch
    {
        47 => DirectionalStart(action, direction),
        48 or 49 => action.Start,
        _ => 0
    };
}
