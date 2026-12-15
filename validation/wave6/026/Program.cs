using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

DateTime anchor = new(2026, 12, 13, 10, 0, 0, DateTimeKind.Unspecified);
Check(Wave6DropIntervalPolicy.MinutesBetween(anchor.AddMinutes(5).AddSeconds(59), anchor) == 5,
    "fractional tail truncates instead of rounding up");
Check(Wave6DropIntervalPolicy.MinutesBetween(anchor, anchor.AddMinutes(5).AddSeconds(59)) == 5,
    "difference is absolute in reverse order");
Check(Wave6DropIntervalPolicy.MinutesBetween(anchor.AddDays(1).AddSeconds(30), anchor) == 1_440,
    "whole-day and fractional-minute conversion");
Check(Wave6DropIntervalPolicy.MinutesBetween(anchor.AddTicks(1), anchor) == 0,
    "sub-minute tick difference truncates to zero");

Check(Wave6DropIntervalPolicy.IsBlocked(6, anchor.AddMinutes(5).AddSeconds(59), anchor),
    "positive interval strictly greater than whole elapsed minutes blocks");
Check(!Wave6DropIntervalPolicy.IsBlocked(5, anchor.AddMinutes(5).AddSeconds(59), anchor),
    "equal whole-minute interval is allowed even with remaining seconds");
Check(!Wave6DropIntervalPolicy.IsBlocked(0, anchor, anchor), "zero interval disables the gate");
Check(!Wave6DropIntervalPolicy.IsBlocked(-1, anchor, anchor), "negative interval disables the gate");
Check(Wave6DropIntervalPolicy.IsBlocked(int.MaxValue, anchor, anchor),
    "maximum integer interval still blocks a zero-minute elapsed interval");

Console.WriteLine("Wave6 drop interval policy checks passed.");
