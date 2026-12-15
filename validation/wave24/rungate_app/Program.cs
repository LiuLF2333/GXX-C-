using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;
using System.Windows.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

Check(!RunGateDeploymentHostLoader.TryLoad(null, null, out var missing, out string missingError),
    "missing external host is rejected");
Check(missing is null && missingError.Contains("IOCP manager", StringComparison.Ordinal),
    "missing host error explains the actual app-service boundary");

Check(!RunGateDeploymentHostLoader.TryLoad("bad\0path", "Host", out _, out string invalidPath),
    "invalid assembly path is rejected");
Check(invalidPath.Contains("path is invalid", StringComparison.OrdinalIgnoreCase),
    "invalid path returns a visible configuration error");

Check(!RunGateDeploymentHostLoader.TryLoad("missing-deployment-host.dll", "Host", out _, out string missingFile),
    "missing host assembly is rejected");
Check(missingFile.Contains("was not found", StringComparison.Ordinal),
    "missing assembly diagnostic is explicit");

Console.WriteLine("RunGate executable host boundary checks passed.");
