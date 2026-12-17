using System.Text.RegularExpressions;
using System.Xml.Linq;

const string CSharpProjectTypeGuid = "{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}";

string repositoryRoot = FindRepositoryRoot();
string solutionPath = Path.Combine(repositoryRoot, "GameOfGeeM2.CSharpApps.sln");
string solution = File.ReadAllText(solutionPath);
int checks = 0;

void Check(bool condition, string message)
{
    checks++;
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

string[] expectedLibraries =
[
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
    "LogDataServer.Port.csproj",
];

string[] expectedApps =
[
    "apps/Launcher/Launcher.App.csproj",
    "apps/DBServer/DBServer.App.csproj",
    "apps/GameCenter/GameCenter.App.csproj",
    "apps/LoginGate/LoginGate.App.csproj",
    "apps/LoginSrv/LoginSrv.App.csproj",
    "apps/SelGate/SelGate.App.csproj",
    "apps/RunGate/RunGate.App.csproj",
    "apps/LogDataServer/LogDataServer.App.csproj",
    "apps/TcpListServer/TcpListServer.App.csproj",
    "apps/ClientHostReadiness/ClientHostReadiness.App.csproj",
];

string[] expectedProjects = [.. expectedLibraries, .. expectedApps];
HashSet<string> expectedProjectSet = new(expectedProjects, StringComparer.OrdinalIgnoreCase);
HashSet<string> expectedAppSet = new(expectedApps, StringComparer.OrdinalIgnoreCase);
HashSet<string> expectedLibrarySet = new(expectedLibraries, StringComparer.OrdinalIgnoreCase);

var projectPattern = new Regex(
    "^Project\\(\"(?<type>\\{[^}]+\\})\"\\)\\s*=\\s*\"(?<name>[^\"]+)\",\\s*\"(?<path>[^\"]+)\",\\s*\"(?<guid>\\{[^}]+\\})\"\\s*$",
    RegexOptions.Multiline | RegexOptions.CultureInvariant);
var solutionProjectMatches = projectPattern.Matches(solution);
var solutionProjects = solutionProjectMatches
    .Cast<Match>()
    .Where(match => string.Equals(
        match.Groups["type"].Value,
        CSharpProjectTypeGuid,
        StringComparison.OrdinalIgnoreCase))
    .Select(match => new SolutionProject(
        match.Groups["name"].Value,
        NormalizePath(match.Groups["path"].Value),
        match.Groups["guid"].Value.ToUpperInvariant()))
    .ToArray();

Check(solutionProjects.Length == 24, $"Apps solution must contain 24 C# projects; found {solutionProjects.Length}.");
Check(
    solutionProjects.Select(project => project.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 24,
    "Apps solution contains duplicate project paths.");
Check(
    solutionProjects.Select(project => project.Guid).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 24,
    "Apps solution contains duplicate project GUIDs.");

HashSet<string> solutionProjectSet = new(
    solutionProjects.Select(project => project.Path),
    StringComparer.OrdinalIgnoreCase);
Check(solutionProjectSet.SetEquals(expectedProjectSet), "Apps solution project manifest differs from the 24-project build matrix.");
Check(
    solutionProjects.Count(project => expectedAppSet.Contains(project.Path)) == 10,
    "Apps solution must contain exactly ten application projects.");
Check(
    solutionProjects.Count(project => expectedLibrarySet.Contains(project.Path)) == 14,
    "Apps solution must contain exactly fourteen library projects.");
Check(
    !solutionProjects.Any(project => project.Path.StartsWith("validation/", StringComparison.OrdinalIgnoreCase)),
    "Product solution must not include validation projects.");
Check(
    !solutionProjectSet.Contains("ClientBass.Port.csproj")
        && !solutionProjectSet.Contains("MemoryModule.Port.csproj"),
    "BASS-bearing and quarantined projects must remain outside the safe product solution.");
Check(
    !solutionProjectSet.Contains("StagedAudit.csproj")
        && !solutionProjectSet.Contains("StagedPortableAudit.csproj"),
    "Standalone staged audits must remain outside the product solution.");

string[] expectedSolutionConfigurations =
[
    "Debug|Any CPU",
    "Debug|x64",
    "Debug|x86",
    "Release|Any CPU",
    "Release|x64",
    "Release|x86",
];
string[] solutionPlatforms = Regex
    .Matches(
        solution,
        "^\\s*(?<config>(?:Debug|Release)\\|[^=]+?)\\s*=\\s*(?<value>(?:Debug|Release)\\|[^\\r\\n]+?)\\s*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)
    .Cast<Match>()
    .Select(match => match.Groups["config"].Value.Trim())
    .ToArray();
Check(
    solutionPlatforms.Order(StringComparer.Ordinal).SequenceEqual(expectedSolutionConfigurations.Order(StringComparer.Ordinal)),
    "Apps solution must expose the six Debug/Release Any CPU/x64/x86 configurations.");

var configurationPattern = new Regex(
    "^\\s*(?<guid>\\{[^}]+\\})\\.(?<configuration>[^.]+)\\.(?<kind>ActiveCfg|Build\\.0)\\s*=\\s*(?<value>[^\\r\\n]+?)\\s*$",
    RegexOptions.Multiline | RegexOptions.CultureInvariant);
Dictionary<(string Guid, string Configuration, string Kind), string> configurationMappings = configurationPattern.Matches(solution)
    .Cast<Match>()
    .ToDictionary(
        match => (
            Guid: match.Groups["guid"].Value.ToUpperInvariant(),
            Configuration: match.Groups["configuration"].Value.Trim(),
            Kind: match.Groups["kind"].Value),
        match => match.Groups["value"].Value.Trim());

foreach (SolutionProject project in solutionProjects)
{
    string projectPath = Path.Combine(repositoryRoot, project.Path.Replace('/', Path.DirectorySeparatorChar));
    Check(File.Exists(projectPath), $"Solution project does not exist: {project.Path}");

    XDocument projectXml = XDocument.Load(projectPath);
    string? targetFramework = SingleProperty(projectXml, "TargetFramework");
    Check(
        string.Equals(targetFramework, "net10.0-windows", StringComparison.Ordinal),
        $"{project.Path} must target net10.0-windows; found '{targetFramework ?? "<missing>"}'.");

    foreach (string configuration in expectedSolutionConfigurations)
    {
        string expectedTarget = configuration.StartsWith("Debug|", StringComparison.Ordinal)
            ? "Debug|Any CPU"
            : "Release|Any CPU";
        (string Guid, string Configuration, string Kind) key = (project.Guid, configuration, "ActiveCfg");
        Check(
            configurationMappings.TryGetValue(key, out string? activeConfiguration)
                && string.Equals(activeConfiguration, expectedTarget, StringComparison.Ordinal),
            $"{project.Name} has an invalid {configuration} ActiveCfg mapping.");

        key = (project.Guid, configuration, "Build.0");
        Check(
            configurationMappings.TryGetValue(key, out string? buildConfiguration)
                && string.Equals(buildConfiguration, expectedTarget, StringComparison.Ordinal),
            $"{project.Name} has an invalid {configuration} Build.0 mapping.");
    }

    if (expectedAppSet.Contains(project.Path))
    {
        Check(
            string.Equals(SingleProperty(projectXml, "OutputType"), "WinExe", StringComparison.Ordinal),
            $"{project.Path} must remain a WinExe target.");
        Check(
            string.Equals(SingleProperty(projectXml, "UseWindowsForms"), "true", StringComparison.OrdinalIgnoreCase),
            $"{project.Path} must enable Windows Forms.");
        Check(
            string.Equals(SingleProperty(projectXml, "TreatWarningsAsErrors"), "true", StringComparison.OrdinalIgnoreCase),
            $"{project.Path} must keep TreatWarningsAsErrors enabled.");
    }
}

string[] discoveredApps = Directory
    .EnumerateFiles(Path.Combine(repositoryRoot, "apps"), "*.csproj", SearchOption.AllDirectories)
    .Select(path => NormalizePath(Path.GetRelativePath(repositoryRoot, path)))
    .Where(path => !IsBuildOutputPath(path))
    .Order(StringComparer.OrdinalIgnoreCase)
    .ToArray();
Check(
    discoveredApps.SequenceEqual(expectedApps.Order(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase),
    "The apps tree must contain exactly the ten application projects listed in the product solution.");

string foundationPath = Path.Combine(repositoryRoot, "Foundation.csproj");
XDocument foundation = XDocument.Load(foundationPath);
Check(
    string.Equals(SingleProperty(foundation, "EnableDefaultCompileItems"), "false", StringComparison.OrdinalIgnoreCase),
    "Foundation must retain explicit compile items to prevent stale obj sources from entering the build.");
Check(
    foundation
        .Descendants()
        .Where(element => element.Name.LocalName == "Compile")
        .Select(element => element.Attribute("Include")?.Value)
        .Any(include => !string.IsNullOrWhiteSpace(include)),
    "Foundation must declare explicit compile items.");

string wave38Root = Path.Combine(repositoryRoot, "validation", "wave38");
string[] wave38Projects = Directory
    .EnumerateDirectories(wave38Root)
    .Where(directory => Regex.IsMatch(Path.GetFileName(directory), "^\\d{3}$", RegexOptions.CultureInvariant))
    .SelectMany(directory => Directory.EnumerateFiles(directory, "*.csproj", SearchOption.TopDirectoryOnly))
    .ToArray();
Check(wave38Projects.Length == 14, $"Wave 38 must retain 14 isolated validator projects; found {wave38Projects.Length}.");
Check(
    wave38Projects.All(path => !solutionProjectSet.Contains(NormalizePath(Path.GetRelativePath(repositoryRoot, path)))),
    "Wave 38 validator projects must remain outside the product solution.");

string wave39Root = Path.Combine(repositoryRoot, "validation", "wave39");
string[] wave39TaskDirectories = Directory
    .EnumerateDirectories(wave39Root)
    .Select(Path.GetFileName)
    .Where(name => name is not null && Regex.IsMatch(name, "^\\d{3}$", RegexOptions.CultureInvariant))
    .Order(StringComparer.Ordinal)
    .ToArray()!;
string[] expectedWave39Tasks = Enumerable.Range(1, 50).Select(number => number.ToString("D3")).ToArray();
Check(
    wave39TaskDirectories.SequenceEqual(expectedWave39Tasks, StringComparer.Ordinal),
    "Wave 39 must contain every numbered task directory from 001 through 050.");
foreach (string task in expectedWave39Tasks)
{
    string taskDirectory = Path.Combine(wave39Root, task);
    int projectCount = Directory.EnumerateFiles(taskDirectory, "*.csproj", SearchOption.TopDirectoryOnly).Count();
    Check(projectCount == 1, $"Wave 39 task {task} must contain exactly one csproj; found {projectCount}.");
}

string runnerPath = Path.Combine(wave39Root, "Validate-Wave39.ps1");
string runner = File.ReadAllText(runnerPath);
Check(
    runner.Contains("--configuration Release", StringComparison.Ordinal),
    "Wave 39 runner must execute validators in Release.");
Check(
    runner.Contains("-p:NuGetAudit=false", StringComparison.Ordinal),
    "Wave 39 runner must disable SDK 11 NuGet audit for deterministic offline checks.");
Check(
    runner.Contains("-p:TreatWarningsAsErrors=true", StringComparison.Ordinal),
    "Wave 39 runner must treat compiler warnings as errors.");

Console.WriteLine(
    $"Wave 39 / 040 build-integrity checks passed ({checks} assertions; 24 solution projects, 50 isolated validators).");

static string FindRepositoryRoot()
{
    DirectoryInfo? current = new(AppContext.BaseDirectory);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2.CSharpApps.sln")))
        {
            return current.FullName;
        }

        current = current.Parent;
    }

    throw new InvalidOperationException("Could not locate the repository root from the validator output directory.");
}

static string NormalizePath(string path) => path.Replace('\\', '/');

static string? SingleProperty(XDocument project, string propertyName)
{
    string[] values = project
        .Descendants()
        .Where(element => element.Name.LocalName == propertyName)
        .Select(element => element.Value.Trim())
        .ToArray();
    return values.Length == 1 ? values[0] : null;
}

static bool IsBuildOutputPath(string relativePath)
{
    string[] segments = relativePath.Split('/');
    return segments.Any(segment =>
        string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
        || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase));
}

internal sealed record SolutionProject(string Name, string Path, string Guid);
