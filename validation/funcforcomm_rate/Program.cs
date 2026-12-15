using System.Globalization;
using GameOfGeeM2.CSharp.LoginGate;

CultureInfo originalCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    Check(FuncForComm.FormatRate(1_536, 1_500_000) == "↑1.50K  ↓1.46M",
        "ShowThreadInfo K/M rate values use Delphi Format('%f') two-place precision");
    Check(FuncForComm.FormatRate(1_024, 1_025) == "↑1024B  ↓1.00K",
        "byte threshold and two-place K format are preserved");
}
finally
{
    CultureInfo.CurrentCulture = originalCulture;
}

Console.WriteLine("LoginGate traffic rate formatting checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
