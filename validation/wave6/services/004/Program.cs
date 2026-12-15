using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static double Serial(int year, int month, int day) =>
    new DateOnly(year, month, day).DayNumber - new DateOnly(1899, 12, 30).DayNumber;

Check(MyDateCompatibilityPolicy.ToDateTimeSerial(20_240_229) == Serial(2024, 2, 29),
    "valid leap date converts to a Delphi midnight serial");
Check(MyDateCompatibilityPolicy.ToDateTimeSerial(20_230_229) == 0,
    "invalid leap day returns Delphi's initialized zero result");
Check(MyDateCompatibilityPolicy.ToDateTimeSerial(10_000_000) == 0,
    "threshold is exclusive");
Check(MyDateCompatibilityPolicy.ToDateTimeSerial(10_000_101) == Serial(1000, 1, 1),
    "year 1000 is accepted above the explicit source threshold");
Check(MyDateCompatibilityPolicy.ToDateTimeSerial(655_370_101) == Serial(1, 1, 1),
    "Word assignments narrow year and month before TryEncodeDate");
Check(MyDateCompatibilityPolicy.ToDateTimeSerial(int.MaxValue) == 0,
    "large malformed packed date returns zero without throwing");

Console.WriteLine("MyDateCompatibilityPolicy checks passed.");
