using System.Text;
using GameOfGeeM2.CSharp.ClientHGE.RecoveredSlices;

var expected = new Dictionary<int, string>
{
    [-10] = "0秒",
    [0] = "0秒",
    [1] = "1秒",
    [59] = "59秒",
    [60] = "1分0秒",
    [61] = "1分1秒",
    [3599] = "59分59秒",
    [3600] = "1时0分0秒",
    [3601] = "1时0分1秒",
    [86399] = "23时59分59秒",
    [86400] = "1天0时0分0秒",
    [90061] = "1天1时1分1秒",
    [172800] = "2天0时0分0秒"
};
foreach ((int seconds, string text) in expected)
    Check(HintCountdownTextPolicy.GetShowText(seconds) == text, $"format {seconds}");

string measureText = HintCountdownTextPolicy.GetMeasureText(61);
Check(measureText == "1分1秒      ", "six-space width measurement suffix");
Check(measureText.Length == 10, "UTF-16 code-unit length of CJK display string plus padding");
Check(Encoding.Unicode.GetString(Encoding.Unicode.GetBytes(measureText)) == measureText,
    "UTF-16 text survives without ANSI conversion");

var underThresholdClock = new SequenceClock(1999);
var underThreshold = new HintCountdownState(10, startTick: 1000);
Check(!underThreshold.AdvanceForPaint(underThresholdClock), "999ms does not decrement");
Check(underThreshold.CountdownValue == 10 && underThreshold.StartTick == 1000, "state unchanged before threshold");
Check(underThresholdClock.ReadCount == 1, "single clock read before threshold");

var thresholdClock = new SequenceClock(2000, 2012);
var threshold = new HintCountdownState(10, startTick: 1000);
Check(threshold.AdvanceForPaint(thresholdClock), "1000ms decrements");
Check(threshold.CountdownValue == 9 && threshold.StartTick == 2012, "second clock read resets start tick");
Check(thresholdClock.ReadCount == 2, "two explicit clock reads on decrement");

var catchUpClock = new SequenceClock(6500, 6510);
var catchUp = new HintCountdownState(5, startTick: 1000);
Check(catchUp.AdvanceForPaint(catchUpClock) && catchUp.CountdownValue == 4, "long delay still decrements once per paint");

var rolloverClock = new SequenceClock(0x000002E8, 0x000002F0);
var rollover = new HintCountdownState(2, startTick: 0xFFFFFF00);
Check(rollover.AdvanceForPaint(rolloverClock), "unsigned 32-bit tick difference handles wraparound");
Check(rollover.CountdownValue == 1 && rollover.StartTick == 0x000002F0, "wrapped tick state reset");

var finishedClock = new SequenceClock(5000);
var finished = new HintCountdownState(0, startTick: 0);
Check(!finished.AdvanceForPaint(finishedClock) && finishedClock.ReadCount == 0, "nonpositive countdown does not read clock");
Check(finished.ShowText == "0秒", "zero text is still visible policy");

Console.WriteLine("Client slice 077 checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

sealed class SequenceClock(params uint[] ticks) : IHintTickClock
{
    private int _position;
    public int ReadCount => _position;
    public uint GetTickCount()
    {
        if (_position >= ticks.Length) throw new InvalidOperationException("Unexpected clock read.");
        return ticks[_position++];
    }
}
