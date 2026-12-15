using System;
using System.IO;
using System.Linq;

// Read-only policy check for the reproducible Release build allow-list.
// This validator intentionally does not invoke MSBuild; the companion script
// performs the builds with deterministic properties and the same explicit list.
var root = LocatePortRoot();
var allowed = new[]
{
    "Foundation.csproj",
    "LoginSrv.Port.csproj",
    "MakeGameLogin.Port.csproj",
    "MicroServer.Port.csproj",
    "SelGate.Port.csproj",
    "TcpListServer.Port.csproj",
    "ClientControls.Port.csproj",
    "ClientActor.Core.Port.csproj",
    "Client-HGE.SDK.Port.csproj",
    "GameCenter.Port.csproj",
    "DBServer.Setting.Port.csproj",
    "RunGateProcessBlacklist.Port.csproj",
    "Launcher.Port.csproj",
    "LogDataServer.Port.csproj"
};

if (allowed.Any(static p => p.Contains("Bass", StringComparison.OrdinalIgnoreCase)))
    throw new InvalidOperationException("The safe Release allow-list must not contain BASS projects.");

foreach (var name in allowed)
{
    var path = Path.Combine(root, name);
    if (!File.Exists(path))
        throw new FileNotFoundException($"Allow-listed project is missing: {name}", path);

    var text = File.ReadAllText(path);
    if (text.Contains("ClientBass", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("Bass.Net", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException($"Allow-listed project references a BASS artifact: {name}");
}

var forbidden = Directory.EnumerateFiles(root, "*.csproj", SearchOption.TopDirectoryOnly)
    .Where(path => Path.GetFileName(path).Contains("Bass", StringComparison.OrdinalIgnoreCase))
    .Select(Path.GetFileName)
    .ToArray();
if (forbidden.Length == 0)
    throw new InvalidOperationException("Expected a visible BASS project so exclusion policy is actually exercised.");

Console.WriteLine($"Safe Release allow-list checks passed ({allowed.Length} projects); excluded: {string.Join(", ", forbidden)}");

static string LocatePortRoot()
{
    var current = new DirectoryInfo(AppContext.BaseDirectory);
    while (current is not null)
    {
        var candidate = Path.Combine(current.FullName, "GameOfGeeM2", "CSharpPort");
        if (File.Exists(Path.Combine(candidate, "Foundation.csproj")))
            return candidate;
        current = current.Parent;
    }

    // Validation runs from the port directory in CI and local checkouts.
    var cwdCandidate = Path.Combine(Directory.GetCurrentDirectory(), "GameOfGeeM2", "CSharpPort");
    if (File.Exists(Path.Combine(cwdCandidate, "Foundation.csproj")))
        return cwdCandidate;
    throw new DirectoryNotFoundException("Unable to locate GameOfGeeM2/CSharpPort.");
}
