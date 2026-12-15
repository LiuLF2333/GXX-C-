using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Fail-closed guard for the supported build surface. This is a read-only
// policy check: it does not load, execute, restore, or build any BASS binary.
var root = LocatePortRoot();

var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "Foundation.csproj", "LoginSrv.Port.csproj", "MakeGameLogin.Port.csproj",
    "MicroServer.Port.csproj", "SelGate.Port.csproj", "TcpListServer.Port.csproj",
    "ClientControls.Port.csproj", "ClientActor.Core.Port.csproj",
    "Client-HGE.SDK.Port.csproj", "GameCenter.Port.csproj",
    "DBServer.Setting.Port.csproj", "RunGateProcessBlacklist.Port.csproj",
    "Launcher.Port.csproj", "LogDataServer.Port.csproj"
};

var production = allowed.Select(name => Path.Combine(root, name)).ToArray();
foreach (var project in production)
{
    if (!File.Exists(project))
        throw new FileNotFoundException($"Safe build project is missing: {Path.GetFileName(project)}", project);

    var text = File.ReadAllText(project);
    if (ContainsBannedToken(text) || ContainsCheckerName(text))
        throw new InvalidOperationException($"Safe build project references a banned BASS/checker artifact: {Path.GetFileName(project)}");
}

// BASS projects may remain in the tree for source review, but can never enter
// the safe build allow-list. Their existence proves this guard is meaningful.
var bassProjects = Directory.EnumerateFiles(root, "*.csproj", SearchOption.TopDirectoryOnly)
    .Where(path => Path.GetFileName(path).Contains("Bass", StringComparison.OrdinalIgnoreCase))
    .Select(Path.GetFileName)
    .Where(name => name is not null)
    .Cast<string>()
    .ToArray();
if (bassProjects.Length == 0)
    throw new InvalidOperationException("No BASS project found; exclusion policy was not exercised.");
if (bassProjects.Any(allowed.Contains))
    throw new InvalidOperationException("A BASS project entered the safe build allow-list.");

// Build automation must not invoke the quarantined checker or BASS projects.
var scriptExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    { ".ps1", ".cmd", ".bat", ".props", ".targets", ".yml", ".yaml" };
foreach (var script in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
    .Where(path => scriptExtensions.Contains(Path.GetExtension(path))))
{
    var text = File.ReadAllText(script);
    if (ContainsCheckerName(text))
        throw new InvalidOperationException($"Build automation references quarantined checker: {script}");
}

Console.WriteLine($"Security guard passed: {allowed.Count} safe projects; excluded {bassProjects.Length} BASS project(s); no quarantined checker automation reference.");

static bool ContainsBannedToken(string text) =>
    text.Contains("ClientBass", StringComparison.OrdinalIgnoreCase) ||
    text.Contains("Bass.Net", StringComparison.OrdinalIgnoreCase) ||
    text.Contains("BASS.dll", StringComparison.OrdinalIgnoreCase);

static bool ContainsCheckerName(string text) =>
    text.Contains("ClientBass.ProjectAudit.Check.dll", StringComparison.OrdinalIgnoreCase) ||
    text.Contains("ClientBass.ProjectAudit.Check.csproj", StringComparison.OrdinalIgnoreCase);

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

    var cwdCandidate = Path.Combine(Directory.GetCurrentDirectory(), "GameOfGeeM2", "CSharpPort");
    if (File.Exists(Path.Combine(cwdCandidate, "Foundation.csproj")))
        return cwdCandidate;
    throw new DirectoryNotFoundException("Unable to locate GameOfGeeM2/CSharpPort.");
}
