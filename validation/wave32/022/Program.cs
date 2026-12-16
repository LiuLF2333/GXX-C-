using GameOfGeeM2.CSharp.M2Engine;

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjSmartMon.pas"));
Equal(true, source.Contains("Round(m_Abil.AC1 / 100 * m_nInheritedPercent)", StringComparison.Ordinal),
    "active Delphi source uses inherited percentage scaling before Round");

var clone = new TCopyMonAbilityRules(0);
clone.InheritedPercent = 150;
var smallHalfway = TCopyMonAbilitySlice.FromMaster(7, 7, 7, 7, 7, 7, 7, 7, 7, 7,
    3, 4, 7, 7);
var smallHalfwayResult = clone.ApplyInheritedPercent(smallHalfway, null);
Equal(10, smallHalfwayResult.AC1, "7 * 150 / 100 is an exact 10.5 tie and rounds to even");
Equal(10u, smallHalfwayResult.MaxHP, "unsigned max HP exact 10.5 tie rounds to even");

var negativeHalfway = TCopyMonAbilitySlice.FromMaster(-7, -7, -7, -7, -7, -7, -7, -7, -7, -7,
    3, 4, 7, 7);
var negativeHalfwayResult = clone.ApplyInheritedPercent(negativeHalfway, null);
Equal(-10, negativeHalfwayResult.AC1, "negative exact -10.5 tie rounds to even");

clone.InheritedPercent = 550;
var largerHalfway = TCopyMonAbilitySlice.FromMaster(577, 577, 577, 577, 577, 577, 577, 577, 577, 577,
    3, 4, 577, 577);
var largerHalfwayResult = clone.ApplyInheritedPercent(largerHalfway, null);
Equal(3174, largerHalfwayResult.AC1, "577 * 550 / 100 is an exact 3173.5 tie and rounds to even");
Equal(3174u, largerHalfwayResult.MaxHP, "unsigned max HP exact 3173.5 tie rounds to even");

clone.InheritedPercent = 945;
var extendedMidpoint = TCopyMonAbilitySlice.FromMaster(810, 810, 810, 810, 810, 810, 810, 810, 810, 810,
    3, 4, 810, 810);
var extendedMidpointResult = clone.ApplyInheritedPercent(extendedMidpoint, null);
Equal(7655, extendedMidpointResult.AC1,
    "Win32 Extended intermediate rounding moves 810 / 100 * 945 above the 7654.5 tie");
Equal(7655u, extendedMidpointResult.MaxHP,
    "unsigned max HP follows the Win32 Extended intermediate result");
var negativeExtendedMidpoint = extendedMidpoint with
{
    AC1 = -810, AC2 = -810, MAC1 = -810, MAC2 = -810,
    DC1 = -810, DC2 = -810, MC1 = -810, MC2 = -810, SC1 = -810, SC2 = -810
};
var negativeExtendedResult = clone.ApplyInheritedPercent(negativeExtendedMidpoint, null);
Equal(-7655, negativeExtendedResult.AC1,
    "negative scaling applies the same extended intermediate and nearest-even semantics");

clone.InheritedPercent = 200;
var wrappedSource = TCopyMonAbilitySlice.FromMaster(int.MaxValue, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    0, 0, uint.MaxValue, 0);
var wrappedResult = clone.ApplyInheritedPercent(wrappedSource, null);
Equal(-2, wrappedResult.AC1, "scaled Int32 result retains the unchecked narrowing cast");
Equal(4_294_967_294u, wrappedResult.MaxHP, "scaled UInt32 result retains the unchecked narrowing cast");

Console.WriteLine("ObjSmartMon inherited-percent exact-rounding checks passed.");
