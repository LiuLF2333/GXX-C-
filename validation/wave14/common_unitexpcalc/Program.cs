using System.Globalization;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Near(double expected, double actual, string message)
{
    double tolerance = Math.Max(1e-10, Math.Abs(expected) * 1e-12);
    if (!double.IsFinite(actual) || Math.Abs(expected - actual) > tolerance)
        throw new InvalidOperationException($"FAILED: {message}: expected {expected:R}, actual {actual:R}");
}

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

// The fixtures come from the 2011 tax table and the ordered boundary branches
// in UnitExpCalc.pas: 3%, 10%, 20%, 25%, 30%, 35%, then 45% after 3500.
(double Income, double Tax)[] incomeFixtures =
[
    (3_499.99, 0),
    (3_500, 0),
    (4_250, 22.5),
    (5_000, 45),
    (5_000.01, 45.001),
    (6_500, 195),
    (8_000, 345),
    (8_000.01, 345.002),
    (10_250, 795),
    (12_500, 1_245),
    (12_500.01, 1_245.0025),
    (25_000, 4_370),
    (38_500, 7_745),
    (38_500.01, 7_745.003),
    (48_500, 10_745),
    (58_500, 13_745),
    (58_500.01, 13_745.0035),
    (70_000, 17_770),
    (83_500, 22_495),
    (83_500.01, 22_495.0045),
    (100_000, 29_920),
];
foreach (var fixture in incomeFixtures)
    Near(fixture.Tax, UnitExpCalc.IncomeTaxCalc(fixture.Income), $"income-tax table at income {fixture.Income}");

// Reverse-tax fixtures are the exact inverse cut points documented by the
// Pascal branches; the top bracket also checks its unbounded continuation.
(double Tax, double Income)[] reverseFixtures =
[
    (0, 0),
    (1, 3_500 + 1 / 0.03),
    (45, 5_000),
    (45.01, 5_000.1),
    (195, 6_500),
    (345, 8_000),
    (345.01, 8_000.05),
    (795, 10_250),
    (1_245, 12_500),
    (1_245.01, 12_500.04),
    (4_370, 25_000),
    (7_745, 38_500),
    (7_745.01, 38_500 + 0.01 / 0.3),
    (10_745, 48_500),
    (13_745, 58_500),
    (13_745.01, 58_500 + 0.01 / 0.35),
    (17_770, 70_000),
    (22_495, 83_500),
    (22_495.01, 83_500 + 0.01 / 0.45),
    (29_920, 100_000),
];
foreach (var fixture in reverseFixtures)
    Near(fixture.Income, UnitExpCalc.ArcIncomeTaxCalc(fixture.Tax), $"reverse tax table at tax {fixture.Tax}");

Check(UnitExpCalc.CalcExp("intax(5000)", out double tax, out string taxInfo) && taxInfo.Length == 0,
    "intax expression evaluates through the Pascal tax table");
Near(45, tax, "intax expression result at the first bracket boundary");
Check(UnitExpCalc.CalcExp("arcintax(7745)", out double income, out string incomeInfo) && incomeInfo.Length == 0,
    "arcintax expression evaluates through the Pascal inverse table");
Near(38_500, income, "arcintax expression result at the fourth bracket boundary");
Check(!UnitExpCalc.CalcExp("arcintax(0)", out _, out string error) && error == "未交个人所得税时无法反算工资！",
    "arcintax rejects the zero-tax case using the source message");
Check(UnitExpCalc.CalcExp("stddev(1,2,3)", out double standardDeviation, out string stdDevInfo) &&
      standardDeviation == 0 && stdDevInfo.Length == 0,
    "stddev preserves the Pascal wrapper's initialized zero result");

Console.WriteLine("wave14 common_unitexpcalc Release checks passed.");
