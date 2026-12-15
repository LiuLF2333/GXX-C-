using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static AxeMonPoseState State(AxeMonPoseStrategy strategy, bool dead = false, bool stone = false,
    int race = 7, int appearance = 10, int direction = 3, int current = 1, bool skeleton = false) =>
    new(strategy, race, appearance, -1, direction, dead, skeleton, stone, current,
        0, 900, 0, false, 1234);

var data = new ActionData();
data.Actions = new AxeMonActions(
    Stand: new AxeMonAction(100, 4, 2),
    Die: new AxeMonAction(200, 6, 1),
    Death: new AxeMonAction(300, 3, 2),
    Critical: new AxeMonAction(400, 8, 0));

// Directional stand: start + dir * (frames + skipped frames) + valid pose frame.
var result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.SkeletonOma), data);
Check(result.Frame == 100 + 3 * 6 + 1 && result.DefaultFrameCount == 4, "directional stand");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.SkeletonOma, current: -1), data);
Check(result.Frame == 100 + 3 * 6, "negative stand pose clamps to zero");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.SkeletonOma, current: 4), data);
Check(result.Frame == 100 + 3 * 6, "past stand pose clamps to zero");

result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.SkeletonOma, dead: true), data);
Check(result.Frame == 200 + 3 * 7 + 5, "directional die last frame");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.SkeletonOma, dead: true, skeleton: true), data);
Check(result.Frame == 300, "skeleton uses death pose start");

result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.Mon24_4, stone: true), data);
Check(result.Frame == 300 + 3 * 5, "stone revive directional start");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.Mon23_1, stone: true), data);
Check(result.Frame == 850 - 900 + 30, "Mon23 stone fixed frame formula");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.SculptureMonster, stone: true, race: 48), data);
Check(result.Frame == 300, "sculpture races 48/49 use constant death start");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.SculptureMonster, stone: true, race: 50), data);
Check(result.Frame == 0, "sculpture unlisted race defaults to zero");

result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.MoonMonster, dead: true, appearance: 31), data);
Check(result.Frame == 302 && result.DownDrawLevel == 1, "moon death frame and down draw side effect");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.GasKuDeGi, dead: true, skeleton: true), data);
Check(result.Frame == 300, "gas skeleton death pose");

result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.DragonBallMonster), data);
Check(result.Frame == 101 && result.DefaultFrameCount == 4, "nondirectional stand strategy");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.DragonBallMonster, dead: true), data);
Check(result.Frame == 205, "nondirectional die last frame");

result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.Mon27_3, race: 201), data);
Check(result.Appearance == 258 && data.LastAppearance == 258, "race 201 changes appearance before lookup");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.Mon27_3, race: 201, stone: true), data);
Check(result.Frame == 0 && result.Appearance is null, "race 201 stone pose");

result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.FireDragonGuard), data);
Check(result.Frame == 103 && result.BodyOffset == 733, "fire dragon guard stand/offset");

result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.Mon38_X, stone: true), data);
Check(result.Frame == 1234, "Mon38 delegates to inherited actor frame");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.Mon38_X, dead: true, appearance: 630), data);
Check(result.Frame == 430, "appearance 630 dug-up false uses critical animation");
result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.Mon38_X, dead: true, appearance: 630) with { IsDigUp = true }, data);
Check(result.Frame == 1234, "appearance 630 dug-up true keeps inherited frame");

result = AxeMonFrameCalculator.GetDefaultFrame(State(AxeMonPoseStrategy.EggMonster, appearance: 777), data);
Check(result.Frame == 0 && data.LastRace == 7 && data.LastAppearance == 777, "missing action data returns zero");

var custom = State(AxeMonPoseStrategy.SkeletonOma) with { ChangeAppearance = 12 };
result = AxeMonFrameCalculator.GetDefaultFrame(custom, data);
Check(result.Frame == 1234 && result.DefaultFrameCount == 17, "custom appearance delegates to base actor");

Console.WriteLine("wave3_024 checks passed");

sealed class ActionData : IAxeMonActionData
{
    public AxeMonActions Actions { get; set; }
    public int LastRace { get; private set; }
    public int LastAppearance { get; private set; }
    public AxeMonPoseResult GetBaseDefaultFrame(in AxeMonPoseState state) =>
        new(state.BaseDefaultFrame, state.IsDead ? null : 17);
    public bool TryGetActions(int race, int appearance, out AxeMonActions actions)
    {
        LastRace = race;
        LastAppearance = appearance;
        actions = Actions;
        return appearance != 777;
    }
    public int GetBodyOffset(int appearance) => appearance + 723;
}
