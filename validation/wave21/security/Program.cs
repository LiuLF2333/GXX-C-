using System.Text.RegularExpressions;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var portRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
var readme = Path.Combine(portRoot, "README.md");
Check(File.Exists(readme), "CSharpPort README is missing");
var readmeText = File.ReadAllText(readme);
Check(readmeText.Contains("ClientBass.Port.csproj", StringComparison.Ordinal),
    "README must name the excluded ClientBass project");
Check(readmeText.Contains("ClientBass.ProjectAudit.Check.dll", StringComparison.Ordinal),
    "README must document the quarantined checker");
Check(readmeText.Contains("HEUR:VirTool/MSIL.Obfuscator.gen!BA", StringComparison.Ordinal),
    "README must preserve the Huorong detection name");

var excludedReadmes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    Path.GetFullPath(Path.Combine(portRoot, "validation/wave14/project_clientbass/README.md"))
};
var forbidden = new Regex(@"(?:dotnet\s+(?:build|run|test)[^\r\n]*|msbuild[^\r\n]*)\b(?:[^\r\n]*ClientBass(?:\.Port)?\.csproj|[^\r\n]*ClientBass\.ProjectAudit\.Check\.csproj)",
    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
var scriptExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    { ".ps1", ".cmd", ".bat", ".yml", ".yaml" };
var offenders = new List<string>();
foreach (var file in Directory.EnumerateFiles(portRoot, "*", SearchOption.AllDirectories))
{
    var full = Path.GetFullPath(file);
    if (full.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
        full.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
        excludedReadmes.Contains(full) ||
        !scriptExtensions.Contains(Path.GetExtension(full)))
        continue;
    var text = File.ReadAllText(full);
    if (forbidden.IsMatch(text)) offenders.Add(full);
}
Check(offenders.Count == 0,
    "Build automation must not invoke ClientBass/BASS projects: " + string.Join(", ", offenders));

var matrixStart = readmeText.IndexOf("Build the current integrated subset", StringComparison.Ordinal);
Check(matrixStart >= 0, "The integrated build matrix heading is missing");
var fenceStart = readmeText.IndexOf("```", matrixStart, StringComparison.Ordinal);
var fenceEnd = fenceStart < 0 ? -1 : readmeText.IndexOf("```", fenceStart + 3, StringComparison.Ordinal);
Check(fenceStart >= 0 && fenceEnd > fenceStart, "The integrated build matrix code block is missing");
var matrixBlock = readmeText[(fenceStart + 3)..fenceEnd];
Check(!Regex.IsMatch(matrixBlock, @"ClientBass|BASS", RegexOptions.IgnoreCase),
    "The documented integrated build matrix must exclude BASS projects");

Console.WriteLine("BASS/ClientBass build exclusion checks passed");
