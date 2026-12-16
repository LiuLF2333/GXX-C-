using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var info = new RobotAutoRunInfo
{
    RunTick = 0,
    RunTimeLength = 0,
    RunCommand = RobotAutoRunCommands.NpcLabelJumpId,
    Method = RobotAutoRunCommands.SecondId,
    NumericParam1 = 1,
    Param2 = "tick-target"
};

var crossedDuringEvaluation = new SequenceRobotHost(1, 1_001, 1_002);
RobotAutoRunInfo fired = RobotAutoRun.RunIfDue(info, crossedDuringEvaluation);
Check(crossedDuringEvaluation.ReadCount == 3, "outer gate, interval check, and stored tick use separate samples");
Check(fired.RunTick == 1_002 && crossedDuringEvaluation.ResetCount == 1 &&
      crossedDuringEvaluation.Label == "tick-target" && !crossedDuringEvaluation.Force,
    "threshold crossed after the outer gate still jumps and records the final tick sample");

var exactBoundary = new SequenceRobotHost(1, 1_000);
RobotAutoRunInfo notYetDue = RobotAutoRun.RunIfDue(info, exactBoundary);
Check(exactBoundary.ReadCount == 2 && exactBoundary.ResetCount == 0 && notYetDue.RunTick == 0,
    "elapsed equal to the configured interval does not jump");

var outerGateClosed = new SequenceRobotHost(0);
RobotAutoRunInfo unchanged = RobotAutoRun.RunIfDue(info, outerGateClosed);
Check(outerGateClosed.ReadCount == 1 && outerGateClosed.ResetCount == 0 && unchanged.RunTick == 0,
    "failed outer gate does not take interval or update samples");

Console.WriteLine("Wave 37 / 006 ObjRobot tick-sampling checks passed.");

sealed class SequenceRobotHost(params uint[] ticks) : IRobotAutoRunHost
{
    private readonly uint[] _ticks = ticks;
    private int _position;

    public uint TickCount => _position < _ticks.Length
        ? _ticks[_position++]
        : throw new InvalidOperationException("Unexpected tick sample");
    public int ReadCount => _position;
    public DateTime LocalNow => DateTime.UnixEpoch;
    public int DelphiDayOfWeek => 1;
    public bool HasRobotNpc => true;
    public bool HasEnvironment => true;
    public int ResetCount { get; private set; }
    public string? Label { get; private set; }
    public bool Force { get; private set; }

    public void ResetScriptGotoCount() => ResetCount++;
    public void GotoLabel(string label, bool force) { Label = label; Force = force; }
}
