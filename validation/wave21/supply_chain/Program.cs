using System.Xml.Linq;

// Read-only dependency/build-policy audit.  It deliberately does not restore,
// build, load, or execute any project.  The supported migration projects use
// framework references plus Microsoft.Data.Sqlite for the SQLite slices; no
// obfuscator, packer, post-build loader, or binary-weaving package is allowed.
var root = LocatePortRoot();
var projects = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
    .Where(path => !IsGeneratedPath(path))
    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
    .ToArray();
if (projects.Length == 0)
    throw new InvalidOperationException("No source projects were found under CSharpPort.");

var allowedPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "Microsoft.Data.Sqlite"
};
var suspicious = new[]
{
    "obfuscat", "dotfusc", "confuser", "protector", "reactor", "babel",
    "smartassembly", "costura", "ilmerge", "ilmerger", "dnspy", "packer",
    "weaver", "postbuild", "nativepack"
};

var packageRefs = new List<(string Project, string Id)>();
var violations = new List<string>();
foreach (var project in projects)
{
    XDocument document;
    try
    {
        document = XDocument.Load(project, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
    }
    catch (Exception error)
    {
        violations.Add($"{Relative(project)}: XML parse failed: {error.Message}");
        continue;
    }

    foreach (var reference in document.Descendants().Where(static e => e.Name.LocalName == "PackageReference"))
    {
        var id = (string?)reference.Attribute("Include") ?? (string?)reference.Attribute("Update") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(id))
        {
            violations.Add($"{Relative(project)}: PackageReference has no Include/Update.");
            continue;
        }
        packageRefs.Add((Relative(project), id));
        if (!allowedPackages.Contains(id))
            violations.Add($"{Relative(project)}: unsupported package '{id}'.");
        if (ContainsSuspicious(id))
            violations.Add($"{Relative(project)}: suspicious package '{id}'.");
    }

    foreach (var element in document.Descendants().Where(static e =>
        e.Name.LocalName is "Exec" or "Target" or "PostBuildEvent" or "PreBuildEvent"))
    {
        var text = string.Join(" ", element.Attributes().Select(a => a.Value).Append(element.Value));
        if (ContainsSuspicious(text))
            violations.Add($"{Relative(project)}: suspicious build command/target text '{text.Trim()}'.");
    }
}

if (violations.Count != 0)
    throw new InvalidOperationException("Supply-chain policy violations:\n" + string.Join("\n", violations));

var packageSummary = packageRefs.Count == 0
    ? "none"
    : string.Join(", ", packageRefs.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
        .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
        .Select(g => $"{g.Key} ({g.Count()})"));
Console.WriteLine($"Supply-chain policy passed: {projects.Length} source projects; PackageReferences: {packageSummary}; no obfuscator/packer/weaver targets.");

bool ContainsSuspicious(string value) => suspicious.Any(token => value.Contains(token, StringComparison.OrdinalIgnoreCase));
string Relative(string path) => Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');

static bool IsGeneratedPath(string path) => path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
    .Any(part => part.Equals("bin", StringComparison.OrdinalIgnoreCase) || part.Equals("obj", StringComparison.OrdinalIgnoreCase));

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
