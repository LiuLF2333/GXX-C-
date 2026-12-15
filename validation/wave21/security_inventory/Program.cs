using System;
using System.IO;
using System.Linq;

var root = LocatePortRoot();
var readme = File.ReadAllText(Path.Combine(root, "README.md"));
Require(readme.Contains("ClientBass.Port.csproj", StringComparison.Ordinal),
    "README must name the excluded ClientBass project");
Require(readme.Contains("HEUR:VirTool/MSIL.Obfuscator.gen!BA", StringComparison.Ordinal),
    "README must retain the Huorong detection name");
Require(readme.Contains("do not build", StringComparison.OrdinalIgnoreCase),
    "README must state that the quarantined checker is not to be built");

var safeScript = File.ReadAllText(Path.Combine(root, "validation", "wave21", "safe_build", "safe-release-build.ps1"));
Require(!safeScript.Split('\n').Any(static line => line.TrimStart().StartsWith("\"ClientBass", StringComparison.OrdinalIgnoreCase)),
    "safe build script must not allow-list ClientBass");
Require(!safeScript.Contains("ProjectAudit", StringComparison.OrdinalIgnoreCase),
    "safe build script must not invoke the quarantined ProjectAudit checker");

var safeProgram = File.ReadAllText(Path.Combine(root, "validation", "wave21", "safe_build", "Program.cs"));
Require(safeProgram.Contains("ClientBass", StringComparison.OrdinalIgnoreCase),
    "safe build validator must exercise the ClientBass exclusion");

var topProjects = Directory.EnumerateFiles(root, "*.csproj", SearchOption.TopDirectoryOnly)
    .Select(Path.GetFileName)
    .Where(static name => name is not null)
    .Cast<string>()
    .ToArray();
Require(topProjects.Contains("ClientBass.Port.csproj", StringComparer.OrdinalIgnoreCase),
    "ClientBass project must remain visible for exclusion checks");

var auditReadme = Path.Combine(root, "validation", "wave14", "project_clientbass", "README.md");
Require(File.Exists(auditReadme), "ClientBass audit record must remain available");
var auditText = File.ReadAllText(auditReadme);
Require(auditText.Contains("Do not rerun", StringComparison.OrdinalIgnoreCase) &&
        auditText.Contains("quarantined", StringComparison.OrdinalIgnoreCase),
    "ClientBass audit record must preserve the quarantine handling instruction");

// This inventory is intentionally read-only. It never opens or loads native BASS
// payloads and never invokes an MSBuild target that can produce the quarantined DLL.
Console.WriteLine("Security inventory passed: ClientBass/BASS and ProjectAudit remain excluded.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static string LocatePortRoot()
{
    var current = new DirectoryInfo(AppContext.BaseDirectory);
    while (current is not null)
    {
        var candidate = Path.Combine(current.FullName, "GameOfGeeM2", "CSharpPort");
        if (File.Exists(Path.Combine(candidate, "Foundation.csproj"))) return candidate;
        current = current.Parent;
    }

    var cwd = Path.Combine(Directory.GetCurrentDirectory(), "GameOfGeeM2", "CSharpPort");
    if (File.Exists(Path.Combine(cwd, "Foundation.csproj"))) return cwd;
    throw new DirectoryNotFoundException("Unable to locate GameOfGeeM2/CSharpPort.");
}
